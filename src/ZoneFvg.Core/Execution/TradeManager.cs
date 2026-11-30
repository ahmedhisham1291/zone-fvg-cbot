using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Risk;
using ZoneFvg.Core.Signals;
using static ZoneFvg.Core.Domain.Invariant;

namespace ZoneFvg.Core.Execution;

/// <summary>What happened to one bot position or order in a <see cref="TradeManager"/> action.</summary>
public enum TradeActionOutcome
{
    /// <summary>A missing stop loss was set from the comment (EXE-011).</summary>
    StopRestored,

    /// <summary>The position was closed (EXE-011, EXE-013).</summary>
    Closed,

    /// <summary>The close request did not succeed; an alert was raised.</summary>
    CloseFailed,

    /// <summary>The pending order was cancelled (EXE-013, RSK-006).</summary>
    Cancelled,

    /// <summary>The cancel request did not succeed; an alert was raised.</summary>
    CancelFailed,
}

/// <summary>One action of <see cref="TradeManager"/> on a position or order.</summary>
/// <param name="Id">Broker id of the position or order.</param>
/// <param name="Outcome">What happened.</param>
/// <param name="Detail">Short invariant text.</param>
public sealed record TradeAction(long Id, TradeActionOutcome Outcome, string Detail);

/// <summary>
/// Looks after the bot's open trades on one symbol (EXE-011 to EXE-013): restores missing stops,
/// closes and cancels on Friday evening, and cancels entry orders when risk or news rules ask.
/// Reads the broker at every call and keeps nothing between calls.
/// </summary>
/// <remarks>
/// A partial fill is a normal position: it is protected and closed like any other, and the
/// unfilled remainder stays a pending order that the broker expires (EXE-012). Every request is
/// recorded in the <see cref="RequestCounter"/> (RSK-010) and always sent, because these requests
/// protect the account.
/// </remarks>
public sealed class TradeManager
{
    /// <summary>Attempts to set a missing stop loss before the position is closed (EXE-011).</summary>
    public const int StopAttempts = 2;

    // EXE-035: the length of the M15 bar whose close time c bounds the one-bar window of the five-hour exit.
    private static readonly TimeSpan StaleBar = TimeSpan.FromMinutes(15.0);

    private readonly string _symbol;
    private readonly ExecutionParameters _parameters;
    private readonly IBroker _broker;
    private readonly RequestCounter _counter;
    private readonly IExecutionEvents _events;

    // EXE-034 (c), row BP: the family of the instance, which acts only on the trades of its own family (InstanceScope).
    private readonly TradeFamily _family;

    /// <summary>
    /// Creates the trade manager of one symbol (EXE-011, EXE-013) for an instance of the family
    /// <see cref="TradeFamily.Other"/>: ZoneFvg, Breakout or SessionRange mode (EXE-034 (c)).
    /// </summary>
    /// <param name="symbol">Symbol of this instance; only bot trades on it are managed.</param>
    /// <param name="parameters">Execution parameters; validated here.</param>
    /// <param name="broker">Broker port.</param>
    /// <param name="counter">Request counter of this instance (RSK-010), shared with <see cref="OrderManager"/>.</param>
    /// <param name="events">Hook for alerts.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The symbol is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range.</exception>
    public TradeManager(string symbol, ExecutionParameters parameters, IBroker broker, RequestCounter counter, IExecutionEvents events)
        : this(symbol, parameters, broker, counter, events, TradeFamily.Other)
    {
    }

    /// <summary>
    /// Creates the trade manager of one symbol (EXE-011, EXE-013, EXE-034 (c)). Every action and
    /// every read of the bot's trades is limited to the trades the instance owns
    /// (<see cref="InstanceScope.Owns"/>): the bot trades of the symbol whose label is of the
    /// instance's <paramref name="family"/>.
    /// </summary>
    /// <param name="symbol">Symbol of this instance; only bot trades on it are managed.</param>
    /// <param name="parameters">Execution parameters; validated here.</param>
    /// <param name="broker">Broker port.</param>
    /// <param name="counter">Request counter of this instance (RSK-010), shared with <see cref="OrderManager"/>.</param>
    /// <param name="events">Hook for alerts.</param>
    /// <param name="family">The family of the instance (EXE-034 (c)): LevelBreak, Overnight, or Other for every other mode.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The symbol is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range, or the family is not a defined one.</exception>
    public TradeManager(string symbol, ExecutionParameters parameters, IBroker broker, RequestCounter counter, IExecutionEvents events, TradeFamily family)
    {
        if (string.IsNullOrEmpty(symbol))
        {
            throw new ArgumentException("The symbol must not be empty.", nameof(symbol));
        }

        ArgumentNullException.ThrowIfNull(parameters);
        parameters.Validate();
        _symbol = symbol;
        _parameters = parameters;
        _broker = broker ?? throw new ArgumentNullException(nameof(broker));
        _counter = counter ?? throw new ArgumentNullException(nameof(counter));
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _family = InstanceScope.Defined(family, nameof(family));
    }

    /// <summary>
    /// Post-fill protection (EXE-011), called on every trade event and bar. For every bot position
    /// on the symbol without a stop loss: an alert is raised, the stop is set from the comment
    /// (the take profit is kept, or taken from the comment when the position has none), and the
    /// broker is read again to confirm it. After <see cref="StopAttempts"/> failed attempts in
    /// this call, or at once when the comment cannot be read, the position is closed and an alert
    /// raised.
    /// </summary>
    /// <returns>One action per position that had no stop loss, ordered by position id.</returns>
    public IReadOnlyList<TradeAction> EnsureProtection()
    {
        var actions = new List<TradeAction>();
        foreach (PositionInfo position in BotPositions().Where(p => !p.StopLoss.HasValue))
        {
            _events.Alert(new ExecutionAlert(AlertKind.StopLossMissing, _symbol, "position " + Text(position.Id) + " has no stop loss"));
            CommentPlan? plan = OrderComment.TryParse(position.Comment);
            if (plan != null && TrySetStop(position, plan))
            {
                _events.Alert(new ExecutionAlert(AlertKind.StopLossRestored, _symbol, "position " + Text(position.Id) + " stop loss set to " + Text(plan.Stop)));
                actions.Add(new TradeAction(position.Id, TradeActionOutcome.StopRestored, "stop " + Text(plan.Stop)));
                continue;
            }

            string why = plan == null ? "comment cannot be read" : "stop loss could not be set in " + Text(StopAttempts) + " attempts";
            actions.Add(Close(position, AlertKind.PositionClosedWithoutStop, why));
        }

        return actions.AsReadOnly();
    }

    /// <summary>
    /// Friday close (EXE-013): on a Friday at or after FridayCloseUtc every bot pending order on
    /// the symbol is cancelled and then every bot position on the symbol is closed. At any other
    /// time nothing is done. Safe to call repeatedly, also after a restart: it acts on whatever
    /// the broker still holds.
    /// </summary>
    /// <param name="serverTimeUtc">Server time, kind UTC.</param>
    /// <returns>One action per order and position, cancels first; empty when not due.</returns>
    /// <exception cref="ArgumentException">The time is not UTC.</exception>
    public IReadOnlyList<TradeAction> FridayClose(DateTime serverTimeUtc)
    {
        if (!FridayCloseDue(serverTimeUtc))
        {
            return Array.Empty<TradeAction>();
        }

        var actions = new List<TradeAction>(CancelEntryOrders("Friday close"));
        foreach (PositionInfo position in BotPositions())
        {
            actions.Add(Close(position, null, "Friday close"));
        }

        return actions.AsReadOnly();
    }

    /// <summary>
    /// True when the Friday close is due (EXE-013, EXE-016): a Friday at or after FridayCloseUtc.
    /// Sends nothing.
    /// </summary>
    /// <param name="serverTimeUtc">Server time, kind UTC.</param>
    /// <returns>True when <see cref="FridayClose"/> would act on the broker's bot trades.</returns>
    /// <exception cref="ArgumentException">The time is not UTC.</exception>
    public bool FridayCloseDue(DateTime serverTimeUtc)
    {
        if (serverTimeUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("The server time must be a UTC time (kind UTC).", nameof(serverTimeUtc));
        }

        return serverTimeUtc.DayOfWeek == DayOfWeek.Friday && serverTimeUtc.TimeOfDay >= _parameters.FridayCloseUtc;
    }

    /// <summary>Cancels every bot pending order on the symbol, for the risk and news rules and the Friday close (EXE-013, RSK-006).</summary>
    /// <param name="reason">Why, for the journal and alerts.</param>
    /// <returns>One action per order, ordered by order id.</returns>
    public IReadOnlyList<TradeAction> CancelEntryOrders(string reason)
    {
        var actions = new List<TradeAction>();
        IEnumerable<PendingOrderInfo> orders = _broker.GetPendingOrders()
            .Where(o => RiskEngine.IsBotLabel(o.Label) && string.Equals(o.Symbol, _symbol, StringComparison.Ordinal) && InstanceScope.Owns(_family, o.Label))
            .OrderBy(o => o.Id);
        foreach (PendingOrderInfo order in orders)
        {
            OrderResult result = _broker.CancelOrder(order.Id);
            _counter.Record(_broker.ServerTimeUtc);
            if (result.Outcome == OrderOutcome.Success)
            {
                actions.Add(new TradeAction(order.Id, TradeActionOutcome.Cancelled, reason));
            }
            else
            {
                _events.Alert(new ExecutionAlert(AlertKind.CancelFailed, _symbol, "order " + Text(order.Id) + " (" + reason + ") cancel " + result.Outcome + " " + (result.ErrorCode ?? string.Empty)));
                actions.Add(new TradeAction(order.Id, TradeActionOutcome.CancelFailed, reason));
            }
        }

        return actions.AsReadOnly();
    }

    /// <summary>
    /// EXE-025 (spec 3.8, 5.5): true when a bot position of the symbol whose signal id is a session
    /// range id (RH- or RL-, <see cref="SessionRangeId"/>) has reached its timed exit: the server
    /// time is at or after <paramref name="exitNy"/> New York on the date in the id, which is the
    /// close time of the first M15 bar at or after that time, since the exit lies on a 15-minute
    /// boundary. Positions of other kinds are not looked at. The positions are read from the broker.
    /// EXE-033: in an Overnight instance the same with the Overnight id (ON-, <see cref="OvernightId"/>)
    /// and NightExitNy, and only Overnight positions are looked at. EXE-034 (b): in a LevelBreak
    /// instance the same with the LevelBreak id (LH- or LL-, <see cref="LevelBreakId"/>) and
    /// LevelExitNy, and only LevelBreak positions are looked at.
    /// </summary>
    /// <param name="serverTimeUtc">Broker server time, kind UTC.</param>
    /// <param name="exitNy">RangeExitNy, NightExitNy in an Overnight instance or LevelExitNy in a LevelBreak instance, a New York time of day.</param>
    /// <returns>True when <see cref="RangeExit"/> would close a position.</returns>
    /// <exception cref="ArgumentException">The server time is not UTC.</exception>
    public bool RangeExitDue(DateTime serverTimeUtc, TimeSpan exitNy)
    {
        return RangeExitPositions(serverTimeUtc, exitNy).Count > 0;
    }

    /// <summary>
    /// EXE-025: closes at market, in id order, every position for which <see cref="RangeExitDue"/>
    /// holds, with the detail "range exit" (EXE-033: "night exit" in an Overnight instance;
    /// EXE-034 (b): "level exit" in a LevelBreak instance). A position that closed is gone from the
    /// broker, so it is closed once; a close that failed is alerted (CloseFailed) and tried again at
    /// the next call. Pending orders and positions of other kinds are not touched.
    /// </summary>
    /// <param name="serverTimeUtc">Broker server time, kind UTC.</param>
    /// <param name="exitNy">RangeExitNy, NightExitNy in an Overnight instance or LevelExitNy in a LevelBreak instance, a New York time of day.</param>
    /// <returns>One action per position, Closed or CloseFailed.</returns>
    /// <exception cref="ArgumentException">The server time is not UTC.</exception>
    public IReadOnlyList<TradeAction> RangeExit(DateTime serverTimeUtc, TimeSpan exitNy)
    {
        var actions = new List<TradeAction>();
        foreach (PositionInfo position in RangeExitPositions(serverTimeUtc, exitNy))
        {
            actions.Add(Close(position, null, TimedExitDetail()));
        }

        return actions.AsReadOnly();
    }

    /// <summary>
    /// EXE-035 (spec 3.11 "Five-hour exit", row BY): called at a closed M15 bar that is processed
    /// live, with its close time c. In a LevelBreak instance every open position of its own family
    /// whose broker entry time e satisfies c - 15 minutes &lt; e + <paramref name="staleHours"/> &lt;= c
    /// is examined, in id order: a buy is closed at market when the bid is below its entry price, a
    /// sell when the ask is above it (<see cref="PriceMath"/> comparison, equal is neither); the
    /// close goes through the path of the timed exit, so a failed close is alerted as CloseFailed.
    /// Every other position is left alone. The quote is read from the broker once, only when a
    /// position is due; a quote or entry price that is missing, not finite or not positive closes
    /// nothing. Nothing is remembered: a later bar no longer satisfies the condition, so a position
    /// is examined at one bar only. In the other families, and with <paramref name="staleHours"/>
    /// not above 0, nothing is examined.
    /// </summary>
    /// <param name="barCloseUtc">Close time of the live M15 bar, kind UTC.</param>
    /// <param name="staleHours">LevelStaleHours; 0 is off.</param>
    /// <returns>One check per examined position, ordered by position id.</returns>
    /// <exception cref="ArgumentException">The bar close time is not UTC.</exception>
    public IReadOnlyList<LevelStaleCheck> LevelStale(DateTime barCloseUtc, double staleHours)
    {
        if (barCloseUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("The bar close time must be a UTC time (kind UTC).", nameof(barCloseUtc));
        }

        if (_family != TradeFamily.LevelBreak || !(staleHours > 0.0))
        {
            return Array.Empty<LevelStaleCheck>();
        }

        // Ticks computed here rather than with TimeSpan.FromHours, whose rounding differs between .NET versions.
        TimeSpan after = TimeSpan.FromTicks((long)Math.Round(staleHours * TimeSpan.TicksPerHour, MidpointRounding.AwayFromZero));
        DateTime windowStart = barCloseUtc - StaleBar;
        List<PositionInfo> due = BotPositions()
            .Where(p => p.OpenTimeUtc + after > windowStart && p.OpenTimeUtc + after <= barCloseUtc)
            .ToList();
        if (due.Count == 0)
        {
            return Array.Empty<LevelStaleCheck>();
        }

        SymbolInfo info = _broker.GetSymbol(_symbol);
        var checks = new List<LevelStaleCheck>();
        foreach (PositionInfo position in due)
        {
            double quote = position.Side == Side.Buy ? info.Bid : info.Ask;
            checks.Add(new LevelStaleCheck(position.Id, position.Side, position.OpenTimeUtc, position.EntryPrice, quote, StaleOutcome(position, quote)));
        }

        return checks.AsReadOnly();
    }

    // EXE-035: one examined position; closed through the timed exit's path when it is on the losing side of its entry.
    private LevelStaleOutcome StaleOutcome(PositionInfo position, double quote)
    {
        if (!IsUsablePrice(quote) || !IsUsablePrice(position.EntryPrice))
        {
            return LevelStaleOutcome.PriceUnusable;
        }

        bool losing = position.Side == Side.Buy
            ? PriceMath.LessThan(quote, position.EntryPrice, PriceMath.DefaultTolerance)
            : PriceMath.GreaterThan(quote, position.EntryPrice, PriceMath.DefaultTolerance);
        if (!losing)
        {
            return LevelStaleOutcome.Kept;
        }

        TradeAction action = Close(position, null, "level stale");
        return action.Outcome == TradeActionOutcome.Closed ? LevelStaleOutcome.Closed : LevelStaleOutcome.CloseFailed;
    }

    private static bool IsUsablePrice(double price)
    {
        return double.IsFinite(price) && price > 0.0;
    }

    /// <summary>
    /// EXE-024: cancels, in id order, every pending bot order of the symbol whose label carries this
    /// signal id. When no such order is pending nothing is sent. The orders are read from the broker.
    /// </summary>
    /// <param name="signalId">The signal id (zone id) in the label.</param>
    /// <param name="reason">Why, for the actions and alerts.</param>
    /// <returns>One action per order, Cancelled or CancelFailed.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public IReadOnlyList<TradeAction> CancelOrdersOf(string signalId, string reason)
    {
        ArgumentNullException.ThrowIfNull(signalId);
        ArgumentNullException.ThrowIfNull(reason);
        var actions = new List<TradeAction>();
        foreach (PendingOrderInfo order in OrdersOf(signalId))
        {
            OrderResult result = _broker.CancelOrder(order.Id);
            _counter.Record(_broker.ServerTimeUtc);
            if (result.Outcome == OrderOutcome.Success)
            {
                actions.Add(new TradeAction(order.Id, TradeActionOutcome.Cancelled, reason));
            }
            else
            {
                _events.Alert(new ExecutionAlert(AlertKind.CancelFailed, _symbol, "order " + Text(order.Id) + " (" + reason + ") cancel " + result.Outcome + " " + (result.ErrorCode ?? string.Empty)));
                actions.Add(new TradeAction(order.Id, TradeActionOutcome.CancelFailed, reason));
            }
        }

        return actions.AsReadOnly();
    }

    /// <summary>
    /// SIG-033, EXE-024: true when a bot order of the symbol whose label carries this signal id is
    /// pending at the broker now.
    /// </summary>
    /// <param name="signalId">The signal id (zone id) in the label.</param>
    /// <returns>True when such an order is pending.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="signalId"/> is null.</exception>
    public bool HasPendingOrderOf(string signalId)
    {
        ArgumentNullException.ThrowIfNull(signalId);
        return OrdersOf(signalId).Count > 0;
    }

    private List<PendingOrderInfo> OrdersOf(string signalId)
    {
        return _broker.GetPendingOrders()
            .Where(o => RiskEngine.IsBotLabel(o.Label) && string.Equals(o.Symbol, _symbol, StringComparison.Ordinal) && InstanceScope.Owns(_family, o.Label) && string.Equals(IdOf(o.Label), signalId, StringComparison.Ordinal))
            .OrderBy(o => o.Id)
            .ToList();
    }

    private List<PositionInfo> RangeExitPositions(DateTime serverTimeUtc, TimeSpan exitNy)
    {
        if (serverTimeUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("The server time must be a UTC time (kind UTC).", nameof(serverTimeUtc));
        }

        return BotPositions()
            .Where(p => TimedTradingDate(IdOf(p.Label), out DateTime tradingDate) && serverTimeUtc >= NewYorkClock.UtcInTradingDay(tradingDate, exitNy))
            .ToList();
    }

    // EXE-025, EXE-033, EXE-034 (b): the trading day of a position of the instance's timed kind.
    private bool TimedTradingDate(string? id, out DateTime tradingDate)
    {
        return _family switch
        {
            TradeFamily.LevelBreak => LevelBreakId.TryTradingDate(id, out tradingDate),
            TradeFamily.Overnight => OvernightId.TryTradingDate(id, out tradingDate),
            _ => SessionRangeId.TryTradingDate(id, out tradingDate),
        };
    }

    // EXE-025, EXE-033, EXE-034 (b): the detail of a timed exit, by the instance's family.
    private string TimedExitDetail()
    {
        return _family switch
        {
            TradeFamily.LevelBreak => "level exit",
            TradeFamily.Overnight => "night exit",
            _ => "range exit",
        };
    }

    private static string? IdOf(string label)
    {
        return OrderLabel.TryParse(label, out string _, out string zoneId) ? zoneId : null;
    }

    private bool TrySetStop(PositionInfo position, CommentPlan plan)
    {
        double? takeProfit = position.TakeProfit ?? plan.Target;
        for (int attempt = 1; attempt <= StopAttempts; attempt++)
        {
            _broker.ModifyPositionProtection(position.Id, plan.Stop, takeProfit);
            _counter.Record(_broker.ServerTimeUtc);

            // Whatever the result said, the broker's position decides (Unclear may have worked, Success may not have).
            PositionInfo? now = _broker.GetPositions().FirstOrDefault(p => p.Id == position.Id);
            if (now == null || now.StopLoss.HasValue)
            {
                return true;
            }
        }

        return false;
    }

    private TradeAction Close(PositionInfo position, AlertKind? alert, string reason)
    {
        OrderResult result = _broker.ClosePosition(position.Id);
        _counter.Record(_broker.ServerTimeUtc);
        if (result.Outcome != OrderOutcome.Success)
        {
            _events.Alert(new ExecutionAlert(AlertKind.CloseFailed, _symbol, "position " + Text(position.Id) + " (" + reason + ") close " + result.Outcome + " " + (result.ErrorCode ?? string.Empty)));
            return new TradeAction(position.Id, TradeActionOutcome.CloseFailed, reason);
        }

        if (alert.HasValue)
        {
            _events.Alert(new ExecutionAlert(alert.Value, _symbol, "position " + Text(position.Id) + " closed: " + reason));
        }

        return new TradeAction(position.Id, TradeActionOutcome.Closed, reason);
    }

    private IEnumerable<PositionInfo> BotPositions()
    {
        return _broker.GetPositions()
            .Where(p => RiskEngine.IsBotLabel(p.Label) && string.Equals(p.Symbol, _symbol, StringComparison.Ordinal) && InstanceScope.Owns(_family, p.Label))
            .OrderBy(p => p.Id)
            .ToList();
    }
}

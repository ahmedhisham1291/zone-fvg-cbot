using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Risk;
using static ZoneFvg.Core.Domain.Invariant;

namespace ZoneFvg.Core.Recovery;

/// <summary>
/// The closing actions that WP06's <see cref="TradeManager"/> does not offer: the emergency close
/// of every bot trade of the account (RSK-009) and the weekend close of the symbol's bot trades
/// (REC-009, owner decision of 2026-11-16). Reads the broker at every call and keeps nothing.
/// </summary>
/// <remarks>
/// Orders are cancelled first, then positions closed, as in the Friday close (EXE-013). Every
/// request is recorded in the <see cref="RequestCounter"/> (RSK-010) and always sent, because these
/// requests protect the account (owner decision of 2026-11-16). A request that does not succeed
/// raises an alert.
/// </remarks>
public sealed class SafetyActions
{
    private readonly string _symbol;
    private readonly ExecutionParameters _parameters;
    private readonly IBroker _broker;
    private readonly RequestCounter _counter;
    private readonly IExecutionEvents _events;

    // EXE-034 (c), row BP: the family of the instance; the symbol's actions are limited to the trades of its own family.
    private readonly TradeFamily _family;

    /// <summary>
    /// Creates the actions of one instance (RSK-009, REC-009) of the family
    /// <see cref="TradeFamily.Other"/>: ZoneFvg, Breakout or SessionRange mode (EXE-034 (c)).
    /// </summary>
    /// <param name="symbol">Symbol of this instance.</param>
    /// <param name="parameters">Execution parameters (FridayCloseUtc); validated here.</param>
    /// <param name="broker">Broker port.</param>
    /// <param name="counter">Request counter of this instance (RSK-010).</param>
    /// <param name="events">Hook for alerts.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The symbol is empty.</exception>
    public SafetyActions(string symbol, ExecutionParameters parameters, IBroker broker, RequestCounter counter, IExecutionEvents events)
        : this(symbol, parameters, broker, counter, events, TradeFamily.Other)
    {
    }

    /// <summary>
    /// Creates the actions of one instance (RSK-009, REC-009, EXE-034 (c)). The weekend close and
    /// the exposure check look only at the trades of the symbol the instance owns
    /// (<see cref="InstanceScope.Owns"/>), those of its <paramref name="family"/>; the emergency
    /// close of the account is not limited.
    /// </summary>
    /// <param name="symbol">Symbol of this instance.</param>
    /// <param name="parameters">Execution parameters (FridayCloseUtc); validated here.</param>
    /// <param name="broker">Broker port.</param>
    /// <param name="counter">Request counter of this instance (RSK-010).</param>
    /// <param name="events">Hook for alerts.</param>
    /// <param name="family">The family of the instance (EXE-034 (c)): LevelBreak, Overnight, or Other for every other mode.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The symbol is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range, or the family is not a defined one.</exception>
    public SafetyActions(string symbol, ExecutionParameters parameters, IBroker broker, RequestCounter counter, IExecutionEvents events, TradeFamily family)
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
    /// True inside the weekend window of the owner decision of 2026-11-16 (REC-009): Friday at or
    /// after FridayCloseUtc, Saturday, or Sunday (UTC).
    /// </summary>
    /// <param name="nowUtc">Server time, kind UTC.</param>
    /// <returns>True inside the window.</returns>
    public bool InWeekendWindow(DateTime nowUtc)
    {
        return (nowUtc.DayOfWeek == DayOfWeek.Friday && nowUtc.TimeOfDay >= _parameters.FridayCloseUtc)
            || nowUtc.DayOfWeek == DayOfWeek.Saturday
            || nowUtc.DayOfWeek == DayOfWeek.Sunday;
    }

    /// <summary>
    /// True when a trade with this creation or open time belongs to the new week at the instant
    /// (REC-021, spec 8.3 step 9, row CI): the instant is on a Sunday (UTC) and the time is of kind
    /// UTC and at or after 00:00 UTC of that Sunday. A time of another kind, the default value
    /// included, counts as left over from before the weekend.
    /// </summary>
    /// <param name="tradeTimeUtc">The creation time of a pending order or the open time of a position, as the broker port reports it.</param>
    /// <param name="nowUtc">Server time.</param>
    /// <returns>True when the weekend close leaves the trade alone.</returns>
    public static bool IsNewWeekTrade(DateTime tradeTimeUtc, DateTime nowUtc)
    {
        return nowUtc.DayOfWeek == DayOfWeek.Sunday && tradeTimeUtc.Kind == DateTimeKind.Utc && tradeTimeUtc >= nowUtc.Date;
    }

    /// <summary>True when the broker holds a bot position or bot pending order on the symbol that the instance owns (REC-009, EXE-034 (c)).</summary>
    /// <returns>True when there is something to close or cancel.</returns>
    public bool HasSymbolExposure()
    {
        return HasSymbolExposure(_ => false);
    }

    /// <summary>
    /// True when the broker holds a bot position or bot pending order on the symbol that the
    /// instance owns and that the weekend close does not leave alone at the instant (REC-009,
    /// REC-021): on a Sunday the trades of the new week (<see cref="IsNewWeekTrade"/>) do not count.
    /// </summary>
    /// <param name="nowUtc">Server time.</param>
    /// <returns>True when there is something left over to close or cancel.</returns>
    public bool HasSymbolExposure(DateTime nowUtc)
    {
        return HasSymbolExposure(time => IsNewWeekTrade(time, nowUtc));
    }

    /// <summary>
    /// The bot trades of the symbol that the instance owns and that the weekend close leaves alone
    /// at the instant because they belong to the new week (REC-021): pending orders as
    /// <c>order id</c>, then positions as <c>position id</c>, each group ordered by id. Empty on
    /// every day but a Sunday (UTC).
    /// </summary>
    /// <param name="nowUtc">Server time.</param>
    /// <returns>The trades kept, for the journal and the recovery report.</returns>
    public IReadOnlyList<string> NewWeekSymbolTrades(DateTime nowUtc)
    {
        var kept = new List<string>();
        kept.AddRange(_broker.GetPendingOrders()
            .Where(o => IsBotOn(o.Label, o.Symbol, _symbol) && InstanceScope.Owns(_family, o.Label) && IsNewWeekTrade(o.CreatedTimeUtc, nowUtc))
            .OrderBy(o => o.Id)
            .Select(o => "order " + Text(o.Id)));
        kept.AddRange(_broker.GetPositions()
            .Where(p => IsBotOn(p.Label, p.Symbol, _symbol) && InstanceScope.Owns(_family, p.Label) && IsNewWeekTrade(p.OpenTimeUtc, nowUtc))
            .OrderBy(p => p.Id)
            .Select(p => "position " + Text(p.Id)));
        return kept.AsReadOnly();
    }

    /// <summary>True when the broker reports the symbol's market open, so requests are accepted again (owner decision of 2026-11-16).</summary>
    /// <returns>True when the market is open.</returns>
    public bool MarketOpen()
    {
        return _broker.GetSymbol(_symbol).IsMarketOpen;
    }

    /// <summary>
    /// Emergency close (RSK-009, spec 4.2 "close all positions, cancel orders"): cancels every bot
    /// pending order of the account, then closes every bot position of the account, whatever its
    /// symbol.
    /// </summary>
    /// <param name="reason">Why, for alerts.</param>
    /// <returns>One action per order and position, cancels first, each group ordered by id.</returns>
    public IReadOnlyList<TradeAction> CloseAllBotTrades(string reason)
    {
        return CloseWhere((symbol, label) => true, reason);
    }

    /// <summary>
    /// Weekend close (REC-009, owner decision of 2026-11-16): cancels the bot pending orders of the
    /// symbol, then closes its bot positions, of the trades the instance owns (EXE-034 (c)). The
    /// caller checks that the market is open.
    /// </summary>
    /// <param name="reason">Why, for alerts.</param>
    /// <returns>One action per order and position, cancels first, each group ordered by id.</returns>
    public IReadOnlyList<TradeAction> CloseSymbolTrades(string reason)
    {
        return CloseWhere((symbol, label) => string.Equals(symbol, _symbol, StringComparison.Ordinal) && InstanceScope.Owns(_family, label), reason);
    }

    /// <summary>
    /// Weekend close at the instant (REC-009, REC-021, spec 8.3 step 9, row CI): as
    /// <see cref="CloseSymbolTrades(string)"/>, but on a Sunday (UTC) a pending order created,
    /// and a position opened, at or after 00:00 UTC of that Sunday is left alone
    /// (<see cref="IsNewWeekTrade"/>). On every other day the same as
    /// <see cref="CloseSymbolTrades(string)"/>. The caller checks that the market is open.
    /// </summary>
    /// <param name="reason">Why, for alerts.</param>
    /// <param name="nowUtc">Server time.</param>
    /// <returns>One action per order and position, cancels first, each group ordered by id.</returns>
    public IReadOnlyList<TradeAction> CloseSymbolTrades(string reason, DateTime nowUtc)
    {
        return CloseWhere((symbol, label) => string.Equals(symbol, _symbol, StringComparison.Ordinal) && InstanceScope.Owns(_family, label), time => IsNewWeekTrade(time, nowUtc), reason);
    }

    private bool HasSymbolExposure(Func<DateTime, bool> leave)
    {
        return _broker.GetPositions().Any(p => IsBotOn(p.Label, p.Symbol, _symbol) && InstanceScope.Owns(_family, p.Label) && !leave(p.OpenTimeUtc))
            || _broker.GetPendingOrders().Any(o => IsBotOn(o.Label, o.Symbol, _symbol) && InstanceScope.Owns(_family, o.Label) && !leave(o.CreatedTimeUtc));
    }

    private IReadOnlyList<TradeAction> CloseWhere(Func<string, string, bool> filter, string reason)
    {
        return CloseWhere(filter, _ => false, reason);
    }

    // REC-021: leave is given the creation time of an order and the open time of a position; a trade it accepts is not touched.
    private IReadOnlyList<TradeAction> CloseWhere(Func<string, string, bool> filter, Func<DateTime, bool> leave, string reason)
    {
        var actions = new List<TradeAction>();
        List<PendingOrderInfo> orders = _broker.GetPendingOrders()
            .Where(o => RiskEngine.IsBotLabel(o.Label) && filter(o.Symbol, o.Label) && !leave(o.CreatedTimeUtc))
            .OrderBy(o => o.Id)
            .ToList();
        foreach (PendingOrderInfo order in orders)
        {
            OrderResult result = _broker.CancelOrder(order.Id);
            _counter.Record(_broker.ServerTimeUtc);
            if (result.Outcome == OrderOutcome.Success)
            {
                actions.Add(new TradeAction(order.Id, TradeActionOutcome.Cancelled, reason));
                continue;
            }

            _events.Alert(new ExecutionAlert(AlertKind.CancelFailed, order.Symbol, "order " + Text(order.Id) + " (" + reason + ") cancel " + result.Outcome + " " + (result.ErrorCode ?? string.Empty)));
            actions.Add(new TradeAction(order.Id, TradeActionOutcome.CancelFailed, reason));
        }

        List<PositionInfo> positions = _broker.GetPositions()
            .Where(p => RiskEngine.IsBotLabel(p.Label) && filter(p.Symbol, p.Label) && !leave(p.OpenTimeUtc))
            .OrderBy(p => p.Id)
            .ToList();
        foreach (PositionInfo position in positions)
        {
            OrderResult result = _broker.ClosePosition(position.Id);
            _counter.Record(_broker.ServerTimeUtc);
            if (result.Outcome == OrderOutcome.Success)
            {
                actions.Add(new TradeAction(position.Id, TradeActionOutcome.Closed, reason));
                continue;
            }

            _events.Alert(new ExecutionAlert(AlertKind.CloseFailed, position.Symbol, "position " + Text(position.Id) + " (" + reason + ") close " + result.Outcome + " " + (result.ErrorCode ?? string.Empty)));
            actions.Add(new TradeAction(position.Id, TradeActionOutcome.CloseFailed, reason));
        }

        return actions.AsReadOnly();
    }

    private static bool IsBotOn(string label, string symbol, string wanted)
    {
        return RiskEngine.IsBotLabel(label) && string.Equals(symbol, wanted, StringComparison.Ordinal);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.News;
using ZoneFvg.Core.Ops;
using ZoneFvg.Core.Recovery;
using ZoneFvg.Core.Risk;
using ZoneFvg.Core.Signals;
using static ZoneFvg.Core.Domain.Invariant;

namespace ZoneFvg.Core.App;

/// <summary>
/// The only class the cTrader adapter talks to (docs/architecture.md section 3). It wires the
/// signal engine, the news filter, the risk guards, the execution layer and recovery, and owns
/// the bot state (REC-001).
/// </summary>
/// <remarks>
/// <para>Every public method is wrapped: an exception is journaled, counted in the error counter
/// of RSK-010 and alerted, and the method returns normally; the sixth error in an hour halts the
/// bot (REC-011). The core never stops its process.</para>
/// <para>All time comes from <see cref="IBroker.ServerTimeUtc"/> or from bar times (REC-012).</para>
/// <para>States (spec 8.5): Recovering while recovery has not completed or the connection is
/// lost; Halted after the kill switch, the emergency guard, the request limit or an error storm;
/// Blocked while the calendar is unavailable, the daily budget is exhausted (until the next CE(S)T
/// day) or a bar series has a gap; otherwise Running. Only Running places entries.</para>
/// <para>In a backtest with <see cref="BotParameters.BacktestHaltsLogOnly"/> (REC-014) the halts and
/// the daily budget block are only journaled as would-halt or would-block; live this never applies.</para>
/// <para>With MonthlyLossLimitPercent above 0 (RSK-020) the pending entry orders are cancelled, at every M15
/// close and after a recovery, while the closed loss of the CE(S)T month is at the limit; the state is not
/// changed by it, and new entries are refused by the pre-trade check. With 0 nothing of it runs.</para>
/// <para>With <see cref="BotParameters.Breakout"/> set (REC-017) the instance runs in Breakout mode: the
/// signal engine, the replay of recovery, the pre-trade filters and the parameter hash use the breakout
/// parameters, and the start line ends with <c>mode=Breakout</c>. The engine then keeps no zones and no
/// gaps, so <see cref="ZoneSnapshot"/> and <see cref="FvgSnapshot"/> are empty. Everything else is the
/// same in both modes.</para>
/// <para>With <see cref="BotParameters.Choch"/> set (REC-020) the instance runs the Choch entry model of
/// ZoneFvg mode: the signal engine, the replay of recovery, the pre-trade filters and the parameter hash
/// use the Choch parameters, the start line ends with <c>mode=ZoneFvg model=Choch</c>, and the daily zone
/// counts name the window end <c>no-choch</c>.</para>
/// <para>With <see cref="BotParameters.LevelBreak"/> set (SIG-044, EXE-034) the instance runs in LevelBreak
/// mode: the signal engine, the replay of recovery, the pre-trade filters and the parameter hash use the
/// LevelBreak parameters, the start line ends with <c>mode=LevelBreak</c>, and an open position of the mode
/// is closed by the timed exit at LevelExitNy (duty <c>level-exit</c>).</para>
/// <para>One trade slot for each instance (EXE-034 (c) and (d), RSK-022): the trade manager, the safety
/// actions, recovery and the pre-trade filters are created with the trade family of the mode
/// (<see cref="InstanceScope"/>), so the instance acts on, and counts for its slot and its entries per
/// symbol and day, only the trades of its own family. The account limits count every bot trade.</para>
/// <para>With SizingPlan Recovery (RSK-018, PLT-017) the start line ends with <c>sizing=Recovery</c>,
/// after the mode and model fields; with Ladder it is unchanged.</para>
/// <para>With SizingPlan Ladder and LadderEnabled false (fixed sizing, PLT-020, RSK-019) the start line
/// ends, after every other field, with <c>brake=&lt;DrawdownBrakePercent&gt;/&lt;DrawdownBrakeFactor&gt;</c>,
/// or <c>brake=off</c> when DrawdownBrakePercent is 0.</para>
/// <para>With ConsistencyMaxPercent above 0 (OPS-012) the line <c>consistency since=... met=...</c> is
/// written at start and at the first event (timer, M15 bar or trade event) of each later CE(S)T day.
/// Information only: no trading decision reads it.</para>
/// </remarks>
public sealed class BotCore
{
    /// <summary>
    /// Key-value store key of the CE(S)T day on which the daily budget was found exhausted (RSK-006,
    /// owner decision of 2026-11-16). The value can only add a block until the next CE(S)T day; a
    /// missing, unreadable or other-day value is ignored and the budget is recomputed.
    /// </summary>
    internal const string BudgetExhaustedKey = "risk.budgetExhaustedDay";

    /// <summary>Key-value store key of the start times of the last eight days, for the daily summary (OPS-003).</summary>
    internal const string StartsKey = "app.starts";

    /// <summary>
    /// Key-value store key of the server time of the last inactivity alert (OPS-006, changed on
    /// 2026-11-17). After a restart no inactivity alert is raised within 3 days of it; a lost or
    /// unreadable value only removes this limit.
    /// </summary>
    internal const string InactivityAlertKey = "ops.lastInactivityAlertUtc";

    private const double InactivityHistoryDays = 30.0;

    // OPS-002: M15 bars read for the moves of one closed trade, at most 30 days. A longer trade gets NA.
    private const int MaxExcursionBars = 2880;

    // REC-014 journal values.
    private const string WouldHalt = "would-halt";
    private const string WouldBlock = "would-block";
    private const string DailyBudgetCause = "DailyBudget";

    private static readonly TimeSpan RecoveryRetryInterval = TimeSpan.FromMinutes(15.0);
    private static readonly IReadOnlyList<Zone> NoZones = Array.AsReadOnly(Array.Empty<Zone>());
    private static readonly IReadOnlyList<Fvg> NoFvgs = Array.AsReadOnly(Array.Empty<Fvg>());
    private static readonly IReadOnlyList<TradingSession> NoSessions = Array.AsReadOnly(Array.Empty<TradingSession>());
    private static readonly DateTime FallbackTimeUtc = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // The news filter is switched off by a calendar that covers 2000 to 2099 with low-impact events
    // only: no window, never Unavailable, no download (owner decision of 2026-11-16, NewsEnabled).
    private const string NoNewsHistory =
        "2000-01-03 00:00,USD,Low,News filter disabled\n2099-12-28 00:00,USD,Low,News filter disabled\n";

    private readonly IBroker _broker;
    private readonly IKeyValueStore _store;
    private readonly Operations _ops;
    private readonly DateTime _startedUtc;
    private readonly bool _isBacktest;
    private readonly string _symbol;
    private readonly bool _newsEnabled;
    private readonly TimeSpan _fridayCloseUtc;
    private readonly RiskParameters _risk;
    private readonly string _parameterHash;

    // EXE-032: the symbol profile of the instance, or null; written at the end of the start line.
    private readonly SymbolProfileResult? _symbolProfile;
    private readonly NewsService _news;
    private readonly RequestCounter _requests;
    private readonly ErrorCounter _errors;
    private readonly CoreEvents _events;
    private readonly PreTradeFilters _filters;
    private readonly OrderManager _orders;
    private readonly TradeManager _trades;
    private readonly AccountGuard _guard;

    // RSK-020: the monthly loss limit's month status, used only with MonthlyLossLimitPercent above 0.
    private readonly RiskEngine _riskEngine;
    private readonly SafetyActions _safety;
    private readonly TradeJournal _tradeJournal;
    private readonly RecoveryService _recovery;
    private readonly BotStateMachine _machine = new BotStateMachine();
    private readonly LogRepeatLimits _limits = new LogRepeatLimits();
    private readonly ZoneOutcomeCounts _zoneCounts;
    private readonly Bar?[] _lastBars = new Bar?[3];
    private readonly List<Bar> _recentM15 = new List<Bar>();
    private readonly SortedSet<string> _newsSourcesDown = new SortedSet<string>(StringComparer.Ordinal);
    private readonly IReadOnlyList<MonthDay> _marketHolidays;
    private readonly bool _writeTradeLog;
    private readonly bool _haltsLogOnly;
    private readonly EntryMode _mode;

    // SIG-034, EXE-025: the session range parameters in SessionRange mode, null in the other modes.
    private readonly SessionRangeParameters? _sessionRange;

    // SIG-043, EXE-033: the Overnight parameters in Overnight mode, null in the other modes.
    private readonly OvernightParameters? _overnight;

    // SIG-044, EXE-034: the LevelBreak parameters in LevelBreak mode, null in the other modes.
    private readonly LevelBreakParameters? _levelBreak;

    // REC-020: true in the Choch model of ZoneFvg mode (BotParameters.Choch set).
    private readonly bool _choch;

    // REC-014: per "event cause", the CE(S)T day of the last would-halt or would-block line.
    private readonly SortedDictionary<string, DateTime> _recordedDays = new SortedDictionary<string, DateTime>(StringComparer.Ordinal);

    private SignalEngine? _engine;
    private IBarHistory? _history;
    private bool _disconnected;
    private bool _recoveryPending = true;
    private bool _dataGap;
    private bool _dataAlertSent;
    private bool _riskDataAlertSent;
    private bool _inactivityAlertRestored;
    private bool _calendarUnavailable;
    private bool _weekendClosePending;
    private DateTime? _budgetBlockedDayUtc;
    private DateTime? _lastRecoveryAttemptUtc;
    private DateTime? _lastKnownServerTimeUtc;
    private bool _hasFed;
    private DateTime _lastFedCloseUtc;
    private int _lastFedRank;
    private int _tradeLogLines;
    private DateTime? _fridayCloseDeferredDay;

    // EXE-024: the id of the last setup the live engine reported void; its orders are cancelled at every M15 bar.
    private string? _voidRangeId;

    // EXE-025: the day of the last "deferred" line of the timed exit, one line per day.
    private DateTime? _rangeExitDeferredDay;

    // OPS-012: the start of the CE(S)T day of the last consistency readout; journal only, never read by a trading decision.
    private DateTime? _consistencyDayUtc;

    /// <summary>
    /// Creates the core of one instance (docs/architecture.md section 3). Validates every
    /// parameter and throws on the first invalid one, so the adapter can stop with a message.
    /// </summary>
    /// <param name="parameters">All parameters of the instance.</param>
    /// <param name="broker">Broker port.</param>
    /// <param name="store">Key-value store (news cache, journaled trades, last-seen time).</param>
    /// <param name="http">HTTP port for the news feed.</param>
    /// <param name="journal">Journal port.</param>
    /// <param name="isBacktest">True in a backtest: news comes from the embedded history (spec 6.4).</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">A parameter is invalid.</exception>
    public BotCore(BotParameters parameters, IBroker broker, IKeyValueStore store, IHttpTransport http, IJournalSink journal, bool isBacktest)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(http);
        parameters.Validate(isBacktest);
        _broker = broker ?? throw new ArgumentNullException(nameof(broker));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        ArgumentNullException.ThrowIfNull(journal);
        _startedUtc = broker.ServerTimeUtc;
        _lastKnownServerTimeUtc = _startedUtc;
        _ops = new Operations(parameters.Ops, parameters.Risk, parameters.Symbol, broker, http, journal, _startedUtc);
        _ops.Inactivity.CountNoEarlierThan(parameters.Risk.RiskEpochDate);
        _isBacktest = isBacktest;
        _symbol = parameters.Symbol;
        _newsEnabled = parameters.News.NewsEnabled;
        _fridayCloseUtc = parameters.Execution.FridayCloseUtc;
        _marketHolidays = MonthDay.ParseList(parameters.MarketHolidays);
        _writeTradeLog = parameters.WriteTradeLog;
        _haltsLogOnly = parameters.BacktestHaltsLogOnly;
        _risk = parameters.Risk;
        _mode = parameters.Mode;
        _sessionRange = parameters.SessionRange;
        _overnight = parameters.Overnight;
        _levelBreak = parameters.LevelBreak;

        // EXE-034 (c), row BP: the family of the instance's mode; every action and every count of its slot is limited to it.
        TradeFamily family = InstanceScope.FamilyOf(_overnight, _levelBreak);
        _choch = parameters.Choch is not null;
        _zoneCounts = new ZoneOutcomeCounts(_choch);
        _symbolProfile = parameters.SymbolProfile;
        _parameterHash = ParameterHash.Compute(parameters.Signal, parameters.Execution, parameters.Breakout, parameters.SessionRange, parameters.Choch, _symbolProfile, _overnight, _levelBreak);
        _news = CreateNews(parameters, store, http, isBacktest);
        _requests = new RequestCounter(parameters.Risk);
        _errors = new ErrorCounter(parameters.Risk);
        _events = new CoreEvents(this);
        _filters = new PreTradeFilters(parameters.Execution, parameters.Signal, parameters.Risk, broker, _news, _events, _haltsLogOnly, parameters.Breakout, parameters.SessionRange, parameters.Choch, _symbolProfile, _overnight, _levelBreak, family);
        _orders = new OrderManager(broker, _requests, _events, _haltsLogOnly);
        // EXE-034 (c), row BP (it replaces the two-way rule of EXE-033, row BA): an instance acts only on the trades of its own family.
        _trades = new TradeManager(_symbol, parameters.Execution, broker, _requests, _events, family);
        _guard = new AccountGuard(_symbol, parameters.Risk, broker);
        _riskEngine = new RiskEngine(parameters.Risk);
        _safety = new SafetyActions(_symbol, parameters.Execution, broker, _requests, _events, family);
        var tradeEvents = new CoreTradeEvents(this);
        _tradeJournal = new TradeJournal(_symbol, parameters.Risk, broker, store, tradeEvents);
        _recovery = new RecoveryService(_symbol, parameters.Signal, parameters.Execution, parameters.Risk, _newsEnabled, broker, store, tradeEvents, _requests, _events, EnterStateAfterRecovery, _marketHolidays, _haltsLogOnly, parameters.Breakout, parameters.SessionRange, parameters.Choch, _symbolProfile, _overnight, _levelBreak);
    }

    /// <summary>The current state (REC-001).</summary>
    internal BotState State => _machine.State;

    /// <summary>The causes of the current halt (REC-001).</summary>
    internal IReadOnlyList<HaltCause> HaltCauses => _machine.HaltCauses;

    /// <summary>The non-terminal zones of the live signal layer; empty before recovery completes (REC-004).</summary>
    internal IReadOnlyList<Zone> Zones => _engine == null ? Array.Empty<Zone>() : _engine.Zones;

    /// <summary>
    /// Read-only copy of the non-terminal zones of the live signal layer, ordered by id, for chart
    /// drawing (PLT-005). Empty before the first recovery completes. Reading it changes nothing;
    /// the copy does not change when later bars arrive.
    /// </summary>
    public IReadOnlyList<Zone> ZoneSnapshot => _engine == null ? NoZones : Array.AsReadOnly(_engine.Zones.ToArray());

    /// <summary>
    /// Read-only copy of the fair value gaps confirmed in the last 24 hours of bar time by the live
    /// signal layer, for chart drawing (PLT-005; see <see cref="SignalEngine.RecentFvgs"/>). Empty
    /// before the first recovery completes. Reading it changes nothing.
    /// </summary>
    public IReadOnlyList<Fvg> FvgSnapshot => _engine == null ? NoFvgs : _engine.RecentFvgs;

    /// <summary>The bias of the live signal layer (REC-004).</summary>
    internal Bias Bias => _engine == null ? Bias.Neutral : _engine.Bias;

    /// <summary>The report of the last recovery run (REC-010).</summary>
    internal RecoveryReport? LastReport { get; private set; }

    /// <summary>True when the weekend close waits for the market to reopen (REC-009).</summary>
    internal bool WeekendClosePending => _weekendClosePending;

    /// <summary>True while the daily budget blocks entries (RSK-006).</summary>
    internal bool BudgetBlocked => _budgetBlockedDayUtc.HasValue;

    /// <summary>True while a data gap blocks entries (REC-003).</summary>
    internal bool DataGap => _dataGap;

    /// <summary>Errors whose journal line could not be written (REC-011).</summary>
    internal int UnjournaledErrors => _ops.Journal.WriteFailures;

    /// <summary>
    /// Start (spec 9.3): journals the start-up summary, loads the news calendar when NewsEnabled is
    /// true, and runs recovery (REC-002).
    /// </summary>
    /// <param name="history">Closed-bar history port.</param>
    public void OnStart(IBarHistory history)
    {
        Guard(nameof(OnStart), () => Start(history, "start"));
    }

    /// <summary>Reconnect (spec 8.4): runs the same recovery as the start (REC-002).</summary>
    /// <param name="history">Closed-bar history port.</param>
    public void OnConnected(IBarHistory history)
    {
        Guard(nameof(OnConnected), () => Start(history, "reconnect"));
    }

    /// <summary>Disconnect (spec 8.4): marks the state Recovering and stops sending requests until the next recovery (REC-002).</summary>
    public void OnDisconnected()
    {
        Guard(nameof(OnDisconnected), Disconnect);
    }

    /// <summary>
    /// A closed bar (spec 9.3). Ignored in Recovering. Otherwise the bar is fed to the signal
    /// engine; at each M15 close the protection check (EXE-011), the risk guards (RSK-006, RSK-008,
    /// RSK-009), the weekend duty, the resolution of unclear placements (EXE-009) and the filters
    /// and placement of new signals follow.
    /// </summary>
    /// <param name="timeFrame">Timeframe of the bar.</param>
    /// <param name="bar">The bar that has just closed.</param>
    public void OnBarClosed(TimeFrame timeFrame, Bar bar)
    {
        Guard(nameof(OnBarClosed), () => BarClosed(timeFrame, bar));
    }

    /// <summary>
    /// Once a minute (spec 9.3): while connected, news refresh, recovery retry, and in every
    /// connected state, Recovering included (REC-015), the emergency guard (RSK-009), Friday close
    /// (EXE-013) and weekend close (REC-009); then the state update; then in every state the daily summary,
    /// the inactivity check, the heartbeat and alert sending (OPS-003 to OPS-006).
    /// </summary>
    public void OnTimer()
    {
        Guard(nameof(OnTimer), Timer);
    }

    /// <summary>Any position or order event (spec 9.3): protection check (EXE-011), weekend duty and the trade journal (REC-008).</summary>
    public void OnTradeEvent()
    {
        Guard(nameof(OnTradeEvent), TradeEvent);
    }

    /// <summary>An error reported by the platform: journaled, counted and alerted like a handler error (REC-011).</summary>
    /// <param name="exception">The exception.</param>
    public void OnException(Exception exception)
    {
        Guard(nameof(OnException), () => RecordError("platform", exception ?? new ArgumentNullException(nameof(exception))));
    }

    private static NewsService CreateNews(BotParameters parameters, IKeyValueStore store, IHttpTransport http, bool isBacktest)
    {
        if (!parameters.News.NewsEnabled)
        {
            NewsParameters off = parameters.News with { ExtraBlackouts = string.Empty };
            return new NewsService(off, Array.Empty<NewsFeed>(), store, http, true, NoNewsHistory);
        }

        if (isBacktest)
        {
            return new NewsService(parameters.News, Array.Empty<NewsFeed>(), store, http, true, parameters.EmbeddedNewsHistory);
        }

        var feed = new NewsFeed(parameters.NewsFeedUrl, new ForexFactoryParser());
        return new NewsService(parameters.News, new[] { feed }, store, http, false, string.Empty);
    }

    // ------------------------------------------------------------------ handlers

    private void Start(IBarHistory history, string reason)
    {
        ArgumentNullException.ThrowIfNull(history);
        _history = history;
        _disconnected = false;

        // OPS-008: the first failed recovery after a start or a reconnect is written again.
        _limits.ResetRecovery();
        DateTime now = Now();
        var start = new List<(string Key, string? Value)>
        {
            ("event", reason),
            ("symbol", _symbol),
            ("version", BuildInfo.Version),
            ("hash", _parameterHash),
            ("news", _newsEnabled ? "enabled" : "disabled"),
            ("backtest", _isBacktest ? "yes" : "no"),
            ("riskEpoch", _risk.RiskEpochDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("holidays", string.Join(",", _marketHolidays)),
            ("sessions", SessionsText()),
        };
        if (_mode == EntryMode.Breakout)
        {
            // REC-017: one more field at the end in Breakout mode; the ZoneFvg line is unchanged.
            start.Add(("mode", "Breakout"));
        }
        else if (_mode == EntryMode.SessionRange)
        {
            // SIG-034: the same field in SessionRange mode.
            start.Add(("mode", "SessionRange"));
        }
        else if (_mode == EntryMode.Overnight)
        {
            // SIG-043, PLT-021: the same field in Overnight mode.
            start.Add(("mode", "Overnight"));
        }
        else if (_mode == EntryMode.LevelBreak)
        {
            // SIG-044, PLT-023: the same field in LevelBreak mode.
            start.Add(("mode", "LevelBreak"));
        }
        else if (_choch)
        {
            // REC-020: two more fields in the Choch model; the line of the Fvg model is unchanged.
            start.Add(("mode", "ZoneFvg"));
            start.Add(("model", "Choch"));
        }

        if (_risk.SizingPlan == SizingPlan.Recovery)
        {
            // RSK-018, PLT-017: one more field at the very end in the Recovery plan; the Ladder line is unchanged.
            start.Add(("sizing", "Recovery"));
        }

        if (_symbolProfile is not null)
        {
            // EXE-032: the profile and the effective values at the very end; without a profile the line is unchanged.
            start.AddRange(ProfileFields(_symbolProfile));
        }

        if (_risk.SizingPlan == SizingPlan.Ladder && !_risk.LadderEnabled)
        {
            // PLT-020, RSK-019: fixed sizing names the drawdown brake at the very end; the ladder and Recovery lines are unchanged.
            start.Add(("brake", _risk.DrawdownBrakePercent > 0.0 ? Number(_risk.DrawdownBrakePercent) + "/" + Number(_risk.DrawdownBrakeFactor) : "off"));
        }

        Write("start", start.ToArray());
        if (reason == "start")
        {
            RecordStart(now);
        }

        ConsistencyDuty(now);
        if (_newsEnabled)
        {
            RefreshNews(now);
        }

        RunRecovery(now, reason);
        CheckRequestLimit(now);
    }

    private void Disconnect()
    {
        _disconnected = true;
        DateTime now = Now();
        Write("connection", ("event", "disconnected"));
        ApplyState("disconnected", now);
    }

    private void BarClosed(TimeFrame timeFrame, Bar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        if (_disconnected || _recoveryPending || _engine == null)
        {
            // Recovering: the bar is part of the history the next recovery replays (prompt WP07).
            return;
        }

        DateTime now = Now();
        int rank = BarIntakeOrder.Rank(timeFrame);
        DateTime close = BarIntakeOrder.CloseTimeUtc(timeFrame, bar);
        if (close > now)
        {
            throw new InvalidOperationException("The " + timeFrame + " bar opening " + Minute(bar.OpenTimeUtc) + " has not closed at server time " + Minute(now) + " (closed bars only).");
        }

        if (_hasFed && !(close > _lastFedCloseUtc || (close == _lastFedCloseUtc && rank > _lastFedRank)))
        {
            Write("bar", ("event", "ignored"), ("timeframe", timeFrame.ToString()), ("open", Minute(bar.OpenTimeUtc)), ("reason", "already processed"), ("same", SameBar(_lastBars[rank], bar)));
            return;
        }

        CheckLiveGap(timeFrame, bar, now);
        IReadOnlyList<Zone> zonesBefore = _engine.Zones;
        IReadOnlyList<Signal> signals = _engine.OnBarClosed(timeFrame, bar, false);
        SessionRangeSetup? voided = _engine.LastRangeVoid;
        LevelBreakD1Behind? behind = _engine.LastLevelBehind;
        if (behind != null)
        {
            // SIG-046 (orchestrating session's answer of 2026-11-30 on WP48): the trading day gives no setup; one line.
            Write("level", ("event", "d1-behind"), ("trading-day", behind.TradingDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("d1-close", Minute(behind.D1CloseUtc)), ("m15-open", Minute(behind.M15OpenUtc)));
        }

        _lastBars[rank] = bar;
        _hasFed = true;
        _lastFedCloseUtc = close;
        _lastFedRank = rank;
        if (timeFrame != TimeFrame.M15)
        {
            // D1 and H4 bars close together with an M15 bar, which comes last (SIG-004); the duties run once, there.
            CountZoneOutcomes(timeFrame, close, _engine.LastActivity);
            return;
        }

        AddRecent(bar);
        ClearExpiredCauses(now);
        JournalActions("protection", _trades.EnsureProtection());
        GuardStatus guard = _guard.Evaluate(now);
        ApplyGuard(guard, now, false);
        string? noResend = MonthlyLimitDuty(now);
        if (_machine.State == BotState.Halted)
        {
            _trades.CancelEntryOrders("halted");
        }

        WeekendDuty();
        RangeVoidDuty(voided);
        RangeExitDuty(now, close);
        LevelStaleDuty(close);
        UpdateCalendar(now);
        ApplyState("M15 bar closed at " + Minute(close), now);
        ResolvePending(guard, now, noResend);
        PlaceSignals(signals, zonesBefore, guard, now);
        ReleaseRangeSetup();

        // OPS-009 is journal only: counted after the bar state is updated and its signals are placed, so a failure here cannot lose a signal.
        CountZoneOutcomes(timeFrame, close, _engine.LastActivity);
        CheckRequestLimit(now);
        TouchLastSeen(now);
        ConsistencyDuty(now);
    }

    // OPS-009, journal only: at the first live M15 bar of a later CE(S)T day the earlier days are written,
    // before this bar's own counts are added. Bars replayed by recovery never come here.
    private void CountZoneOutcomes(TimeFrame timeFrame, DateTime close, ZoneActivity activity)
    {
        if (timeFrame == TimeFrame.M15)
        {
            foreach ((string Key, string? Value)[] fields in _zoneCounts.TakeDaysBefore(close))
            {
                Write("zones", fields);
            }
        }

        _zoneCounts.Add(close, activity);
    }

    private void Timer()
    {
        DateTime now = Now();
        try
        {
            if (!_disconnected)
            {
                ConnectedTimerDuties(now);
            }

            // In every state (WP09): the daily summary and the inactivity check, whose alerts go out in the pump below.
            _ops.Summary.Pump(now, () => SummaryInput(now));
            CheckInactivity(now);
            ConsistencyDuty(now);
        }
        finally
        {
            // Heartbeat and alert sending in every state, also after an exception above (OPS-004, OPS-005).
            _ops.OnTimer(now, _machine.State);
        }
    }

    private void ConnectedTimerDuties(DateTime now)
    {
        if (_newsEnabled)
        {
            RefreshNews(now);
        }

        if ((_recoveryPending || _dataGap) && _history != null && RecoveryDue(now))
        {
            RunRecovery(now, _dataGap ? "data gap" : "waiting for data");
        }

        ClearExpiredCauses(now);

        // In every connected state, Recovering included (REC-015, owner decision B of 2026-11-17): these duties
        // read only broker data. The emergency guard is checked every minute as well as at M15 closes (owner
        // decision of 2026-11-16). Friday close against a closed market is deferred to the reopen (EXE-016).
        CheckEmergencyGuard(now);
        FridayCloseDuty(now);
        RangeExitDuty(now, null);
        WeekendDuty();

        UpdateCalendar(now);
        ApplyState("timer", now);
        CheckRequestLimit(now);
        TouchLastSeen(now);
    }

    private DailySummaryInput SummaryInput(DateTime now)
    {
        NewsStatus? calendar = _newsEnabled ? _news.StatusAt(now) : null;
        return new DailySummaryInput(_guard.TrySnapshot(now), calendar, now - _startedUtc, StartsInPreviousDay(now));
    }

    private void CheckInactivity(DateTime now)
    {
        // At least 30 days of history, so the 21-day warning has data (OPS-006, WP09).
        DateTime since = now.AddDays(-InactivityHistoryDays);
        RestoreLastInactivityAlert(now);
        InactivityStatus status;
        try
        {
            status = _ops.Inactivity.Check(now, _broker.GetHistory(since), since, _broker.GetPositions());
        }
        catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
        {
            Write("ops", ("event", "inactivity-unavailable"), ("reason", exception.GetType().Name + ": " + OneLine(exception.Message)));
            return;
        }

        if (status.AlertRaised)
        {
            _store.Set(InactivityAlertKey, now.ToString("o", CultureInfo.InvariantCulture));
        }
    }

    private void RestoreLastInactivityAlert(DateTime now)
    {
        // OPS-006: read once after a start; a missing value means no limit, an unreadable one (or one later than the
        // server time) is journaled once and ignored.
        if (_inactivityAlertRestored)
        {
            return;
        }

        _inactivityAlertRestored = true;
        string? text = _store.Get(InactivityAlertKey);
        if (text == null)
        {
            return;
        }

        if (TryParseUtc(text, out DateTime lastAlert) && lastAlert <= now)
        {
            _ops.Inactivity.RestoreLastAlert(lastAlert);
            return;
        }

        Write("ops", ("event", "stored-inactivity-alert-ignored"), ("value", OneLine(text)), ("reason", "unreadable"));
    }

    private void RecordStart(DateTime now)
    {
        // Start times of the last eight days, for the restarts in the daily summary (OPS-003).
        var starts = new List<string>();
        string? stored = _store.Get(StartsKey);
        if (!string.IsNullOrEmpty(stored))
        {
            foreach (string token in stored.Split(','))
            {
                if (TryParseUtc(token, out DateTime time) && time > now.AddDays(-8.0) && time <= now)
                {
                    starts.Add(token);
                }
            }
        }

        starts.Add(now.ToString("o", CultureInfo.InvariantCulture));
        _store.Set(StartsKey, string.Join(",", starts));
    }

    private int? StartsInPreviousDay(DateTime now)
    {
        DateTime today = CestClock.StartOfCestDayUtc(now);
        DateTime previous = CestClock.StartOfCestDayUtc(today.AddTicks(-1));
        string? stored = _store.Get(StartsKey);
        if (stored == null)
        {
            return null;
        }

        int count = 0;
        foreach (string token in stored.Split(','))
        {
            if (TryParseUtc(token, out DateTime time) && time >= previous && time < today)
            {
                count++;
            }
        }

        return count;
    }

    private void TradeEvent()
    {
        if (_disconnected)
        {
            return;
        }

        DateTime now = Now();
        JournalActions("protection", _trades.EnsureProtection());

        // In every connected state, Recovering included (REC-015).
        WeekendDuty();
        RecordTrades(now);
        CheckRequestLimit(now);
        ConsistencyDuty(now);
    }

    // OPS-012 (row BK), information only: with ConsistencyMaxPercent above 0, at start and at the first event of
    // each later CE(S)T day, one line from the account's closed trades since 00:00 CE(S)T of RewardPeriodStartDate
    // (empty: RiskEpochDate). The history is read for it once per day, also when the read fails. Nothing here
    // can reach a trading decision: every failure of the read or of the data ends in the status=unavailable
    // line, which is the journal record of it, and is not counted as an error (an error count can halt, RSK-010).
    private void ConsistencyDuty(DateTime now)
    {
        if (!(_risk.ConsistencyMaxPercent > 0.0))
        {
            return;
        }

        DateTime day = CestClock.StartOfCestDayUtc(now);
        if (_consistencyDayUtc == day)
        {
            return;
        }

        _consistencyDayUtc = day;
        DateTime since = _risk.RewardPeriodStartDate ?? _risk.RiskEpochDate;
        IReadOnlyList<(string Key, string? Value)> fields;
        try
        {
            IReadOnlyList<ClosedTradeInfo> history = _broker.GetHistory(CestClock.StartOfCestDateUtc(since)) ?? throw new InvalidOperationException("The broker returned no history.");
            fields = ConsistencyReadout.Fields(ConsistencyReadout.Compute(history, since, _risk.ConsistencyMaxPercent));
        }
        catch (Exception)
        {
            fields = ConsistencyReadout.UnavailableFields();
        }

        Write(ConsistencyReadout.Category, fields.ToArray());
    }

    private void RecordTrades(DateTime now)
    {
        try
        {
            _tradeJournal.Record(now);
        }
        catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
        {
            // Broker history that cannot be read is a data problem, not a programming error: journaled, and the
            // trades are journaled at a later event (REC-008, architecture section 10 "Bad broker data").
            Write("trade", ("event", "journal-unavailable"), ("reason", exception.GetType().Name + ": " + OneLine(exception.Message)));
        }
    }

    // ------------------------------------------------------------------ recovery and state

    private void RunRecovery(DateTime now, string reason)
    {
        if (_machine.State == BotState.Running || _machine.State == BotState.Blocked)
        {
            Record(_machine.Transition(BotState.Recovering, reason, now));
        }

        _recoveryPending = true;
        _lastRecoveryAttemptUtc = now;
        RecoveryReport report = _recovery.Run(_history!, SessionsNow());
        LastReport = report;
        JournalRecovery(report, now, reason);
        AlertKind recovered = reason == "start" ? AlertKind.Started : AlertKind.Recovered;
        if (!report.DataComplete)
        {
            if (!_dataAlertSent)
            {
                _dataAlertSent = true;
                Alert(recovered, "recovery waits for data: " + string.Join("; ", report.DataProblems), now);
            }

            return;
        }

        _dataAlertSent = false;
        Alert(recovered, report.Text, now);
        if (report.Strangers.Count > 0)
        {
            Alert(AlertKind.Stranger, "kept with their stop and target: " + string.Join(", ", report.Strangers), now);
        }
    }

    // OPS-008 (1): a completed run is always written; a failed run only when the repeat limit lets it through.
    private void JournalRecovery(RecoveryReport report, DateTime now, string reason)
    {
        int? failedRuns = report.DataComplete ? null : _limits.FailedRecovery(now);
        if (report.DataComplete)
        {
            _limits.ResetRecovery();
        }
        else if (!failedRuns.HasValue)
        {
            return;
        }

        _ops.Journal.Recovery(new RecoveryJournalEntry(
            now,
            _symbol,
            reason,
            report.PositionsAdopted.Count,
            report.OrdersKept.Count,
            report.OrdersCancelled.Count,
            report.Strangers.Count,
            report.ActiveZones.Count,
            report.Downtime,
            report.State)
        {
            FailedRuns = failedRuns,
        });
        if (failedRuns.HasValue)
        {
            Write("report", ("trigger", reason), ("text", report.Text), ("failed-runs", Text(failedRuns.Value)));
        }
        else
        {
            Write("report", ("trigger", reason), ("text", report.Text));
        }

        foreach (AcceptedGapList gaps in report.AcceptedGaps)
        {
            // REC-003 (owner decision A of 2026-11-17): one line per timeframe with gaps kept after the reload.
            // Written with the run's report, so a failed run's gap lines follow the OPS-008 limit too.
            Write("recovery", ("event", "gaps-accepted"), ("timeframe", gaps.TimeFrame.ToString()), ("count", Text(gaps.Count)), ("newest", gaps.NewestText));
        }
    }

    private BotState EnterStateAfterRecovery(RecoveryFindings findings)
    {
        DateTime now = findings.AtUtc;
        if (!findings.DataComplete || findings.Engine == null)
        {
            _engine = null;
            _recoveryPending = true;
            _dataGap = false;
            ApplyState("recovery waits for data", now);
            return _machine.State;
        }

        _engine = findings.Engine;

        // EXE-024: the void of the current trading day found by the replay stays known after a restart.
        _voidRangeId = findings.RangeVoidId;
        _hasFed = false;
        foreach (TimeFrame timeFrame in BarIntakeOrder.SameInstant)
        {
            Bar? last = findings.LastBar(timeFrame);
            int rank = BarIntakeOrder.Rank(timeFrame);
            _lastBars[rank] = last;
            if (last != null)
            {
                DateTime close = BarIntakeOrder.CloseTimeUtc(timeFrame, last);
                if (!_hasFed || close > _lastFedCloseUtc || (close == _lastFedCloseUtc && rank > _lastFedRank))
                {
                    _hasFed = true;
                    _lastFedCloseUtc = close;
                    _lastFedRank = rank;
                }
            }
        }

        _recentM15.Clear();
        _recentM15.AddRange(findings.RecentM15);
        if (findings.Replayed.Count > 0)
        {
            SymbolInfo? info = SymbolOrNull();
            NewsStatus? news = NewsStatusFor(now);
            foreach (ReplayedSignal replayed in findings.Replayed)
            {
                _ops.Journal.Signal(SignalJournalEntry.Skipped(replayed.Signal, _symbol, replayed.Bias, null, replayed.Skip, info, news));
            }
        }

        _recoveryPending = false;
        _dataGap = false;
        _weekendClosePending = findings.WeekendClosePending;
        if (findings.Guard != null)
        {
            ApplyGuard(findings.Guard, now, true);
        }

        ApplyStoredBudgetBlock(now);

        // RSK-020: the cancellation only; a resend is decided at an M15 close alone (ResolvePending), which gets the status there.
        MonthlyLimitDuty(now);

        UpdateCalendar(now);
        ApplyState("recovery complete", now);
        return _machine.State;
    }

    private void ApplyGuard(GuardStatus guard, DateTime now, bool fromRecovery)
    {
        if (guard.EmergencyFires)
        {
            string detail = "emergency guard: " + guard.Text;
            if (!HaltRecordedOnly(HaltCause.EmergencyGuard, detail, now))
            {
                if (!fromRecovery)
                {
                    JournalActions("emergency", _safety.CloseAllBotTrades("emergency guard"));
                }

                EnterHalt(HaltCause.EmergencyGuard, detail, now);
            }
        }
        else if (guard.KillSwitchFires)
        {
            EnterHalt(HaltCause.KillSwitch, "kill switch: " + guard.Text, now);
        }

        if (guard.BudgetExhausted && !RecordedOnly(WouldBlock, DailyBudgetCause, "daily risk budget exhausted: " + guard.Text, now))
        {
            if (!fromRecovery)
            {
                JournalActions("daily-budget", _trades.CancelEntryOrders("daily budget exhausted"));
            }

            DateTime day = CestClock.StartOfCestDayUtc(now);
            if (_budgetBlockedDayUtc != day)
            {
                _budgetBlockedDayUtc = day;
                _store.Set(BudgetExhaustedKey, day.ToString("o", CultureInfo.InvariantCulture));
                Alert(AlertKind.DailyLimit, "daily risk budget exhausted, no entries until the next CE(S)T day: " + guard.Text, now);
            }
        }

        if (guard.EntriesAllowed)
        {
            _riskDataAlertSent = false;

            // OPS-008 (3), owner answer of 2026-11-17: a new outage is written again, whatever its text.
            _limits.RiskAvailable();
            return;
        }

        if (_limits.RiskUnavailable(guard.Text, now))
        {
            // OPS-008 (3): written when the text changes or 60 minutes after the last written line.
            Write("risk", ("event", "unavailable"), ("guards", guard.Text));
        }

        if (!_riskDataAlertSent)
        {
            _riskDataAlertSent = true;
            Alert(AlertKind.RiskDataUnavailable, "no new entries: " + guard.Text, now);
        }
    }

    // RSK-020 (spec 4.2, row BF): with the monthly loss limit on, once the month's closed loss reaches it the
    // pending entry orders are cancelled through the path of the exhausted daily budget (RSK-006). Open
    // positions are not touched; new entries are refused by the pre-trade check. Nothing is stored: the month
    // status is rebuilt from broker history each time. Broker data that cannot be used cancels nothing and is
    // journaled; the pre-trade check then refuses new entries (architecture section 10, "Bad broker data").
    // Returns why an unclear placement may not be resent (limit reached or status unknown), or null when
    // the limit is off or not reached.
    private string? MonthlyLimitDuty(DateTime now)
    {
        if (!(_risk.MonthlyLossLimitPercent > 0.0))
        {
            return null;
        }

        MonthlyLossStatus status;
        try
        {
            DateTime monthStart = CestClock.StartOfCestMonthUtc(now);
            IReadOnlyList<ClosedTradeInfo> history = _broker.GetHistory(monthStart) ?? throw new InvalidOperationException("The broker returned no history.");
            var snapshot = new RiskSnapshot(now, _broker.GetAccount(), Array.Empty<PositionInfo>(), Array.Empty<PendingOrderInfo>(), history, monthStart, Array.Empty<SymbolInfo>());
            status = _riskEngine.MonthlyLoss(snapshot);
        }
        catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
        {
            Write("risk", ("event", "monthly-limit-unavailable"), ("reason", exception.GetType().Name + ": " + OneLine(exception.Message)));
            return "monthly loss limit status unknown, not resent";
        }

        if (!status.Reached)
        {
            return null;
        }

        JournalActions("monthly-limit", _trades.CancelEntryOrders("monthly loss limit reached"));
        return "monthly loss limit reached, not resent";
    }

    private void CheckEmergencyGuard(DateTime now)
    {
        GuardStatus guard = _guard.Evaluate(now);
        if (guard.EmergencyFires)
        {
            string detail = "emergency guard: " + guard.Text;
            if (!HaltRecordedOnly(HaltCause.EmergencyGuard, detail, now))
            {
                JournalActions("emergency", _safety.CloseAllBotTrades("emergency guard"));
                EnterHalt(HaltCause.EmergencyGuard, detail, now);
            }
        }
    }

    // RSK-006 (owner decision of 2026-11-16): a day stored as exhausted blocks until the next CE(S)T day,
    // also when the recomputed budget would allow entries after a restart. It never allows anything.
    private void ApplyStoredBudgetBlock(DateTime now)
    {
        string? text = _store.Get(BudgetExhaustedKey);
        if (text == null)
        {
            return;
        }

        DateTime today = CestClock.StartOfCestDayUtc(now);
        bool readable = TryParseUtc(text, out DateTime stored);
        if (!readable || stored != today)
        {
            Write("risk", ("event", "stored-budget-day-ignored"), ("value", OneLine(text)), ("reason", readable ? "other day" : "unreadable"));
            return;
        }

        if (_budgetBlockedDayUtc == today || RecordedOnly(WouldBlock, DailyBudgetCause, "daily risk budget was exhausted earlier today", now))
        {
            return;
        }

        _budgetBlockedDayUtc = today;
        JournalActions("daily-budget", _trades.CancelEntryOrders("daily budget exhausted earlier today"));
        Alert(AlertKind.DailyLimit, "daily risk budget was exhausted earlier today; no entries until the next CE(S)T day", now);
    }

    private void EnterHalt(HaltCause cause, string detail, DateTime now)
    {
        if (HaltRecordedOnly(cause, detail, now))
        {
            return;
        }

        bool known = _machine.HaltCauses.Contains(cause);
        StateTransition? transition = _machine.Halt(cause, detail, now);
        if (transition != null)
        {
            Record(transition);
        }

        if (!known)
        {
            Alert(AlertFor(cause), detail, now);
        }

        // Spec 8.5: in Halted the pending orders are cancelled.
        JournalActions("halt", _trades.CancelEntryOrders("halted: " + cause));
    }

    // REC-014 (owner decision C of 2026-11-17): the one decision point for halts and the daily budget block.
    // Live, and in tests without the flag, it returns false and the caller applies the halt or block. With
    // BacktestHaltsLogOnly (backtests only, refused live by BotParameters.Validate) it writes
    // "risk event=<would-halt|would-block> cause=<cause> detail=<text>" the first time the cause fires in a
    // CE(S)T day and returns true: the caller then does nothing else.
    private bool RecordedOnly(string eventName, string cause, string detail, DateTime now)
    {
        if (!_haltsLogOnly)
        {
            return false;
        }

        string key = eventName + " " + cause;
        DateTime day = CestClock.StartOfCestDayUtc(now);
        if (!_recordedDays.TryGetValue(key, out DateTime last) || last != day)
        {
            _recordedDays[key] = day;
            Write("risk", ("event", eventName), ("cause", cause), ("detail", detail));
        }

        return true;
    }

    private bool HaltRecordedOnly(HaltCause cause, string detail, DateTime now)
    {
        return RecordedOnly(WouldHalt, cause.ToString(), detail, now);
    }

    private void ApplyState(string reason, DateTime now)
    {
        if (_machine.State == BotState.Halted)
        {
            if (_machine.CanReleaseHalt(now))
            {
                Record(_machine.ReleaseHalt(DesiredState(), "error storm ended: next CE(S)T day", now));
            }

            return;
        }

        BotState desired = DesiredState();
        if (desired != _machine.State)
        {
            Record(_machine.Transition(desired, reason + Causes(desired), now));
        }
    }

    private BotState DesiredState()
    {
        if (_disconnected || _recoveryPending || _engine == null)
        {
            return BotState.Recovering;
        }

        return _calendarUnavailable || _budgetBlockedDayUtc.HasValue || _dataGap ? BotState.Blocked : BotState.Running;
    }

    private string Causes(BotState state)
    {
        if (state != BotState.Blocked)
        {
            return string.Empty;
        }

        var causes = new List<string>();
        if (_calendarUnavailable)
        {
            causes.Add("calendar unavailable");
        }

        if (_budgetBlockedDayUtc.HasValue)
        {
            causes.Add("daily budget exhausted");
        }

        if (_dataGap)
        {
            causes.Add("data gap");
        }

        return " (" + string.Join(", ", causes) + ")";
    }

    private void ClearExpiredCauses(DateTime now)
    {
        if (_budgetBlockedDayUtc.HasValue && CestClock.StartOfCestDayUtc(now) > _budgetBlockedDayUtc.Value)
        {
            _budgetBlockedDayUtc = null;
            Write("risk", ("event", "daily-budget-reset"), ("day", Minute(CestClock.StartOfCestDayUtc(now))));
        }
    }

    private void UpdateCalendar(DateTime now)
    {
        _calendarUnavailable = _newsEnabled && _news.StatusAt(now) == NewsStatus.Unavailable;
    }

    private bool RecoveryDue(DateTime now)
    {
        return !_lastRecoveryAttemptUtc.HasValue || now - _lastRecoveryAttemptUtc.Value >= RecoveryRetryInterval || _dataGap;
    }

    private void CheckLiveGap(TimeFrame timeFrame, Bar bar, DateTime now)
    {
        Bar? previous = _lastBars[BarIntakeOrder.Rank(timeFrame)];
        if (previous == null || !BarSeriesCheck.IsGap(timeFrame, previous, bar, _fridayCloseUtc, _marketHolidays))
        {
            return;
        }

        // REC-016: sessions only add closed time, so they can only remove a gap; they are read only then.
        if (!BarSeriesCheck.IsGap(timeFrame, previous, bar, _fridayCloseUtc, _marketHolidays, SessionsNow()))
        {
            return;
        }

        // REC-022 (spec v0.25 row CL): the broker's series decides whether bars were missed.
        BrokerGapAnswer answer = BrokerGapCheck.Decide(BrokerNewestBars(timeFrame), previous.OpenTimeUtc, bar.OpenTimeUtc);
        if (answer == BrokerGapAnswer.Confirmed)
        {
            // No bar exists between the two at the broker: accepted at once, nothing changes and nothing is kept.
            Write("bar", ("event", "no-bars-at-broker"), ("timeframe", timeFrame.ToString()), ("from", Minute(previous.OpenTimeUtc)), ("to", Minute(bar.OpenTimeUtc)));
            return;
        }

        string detail = timeFrame + " bars missing between " + Minute(previous.OpenTimeUtc) + " and " + Minute(bar.OpenTimeUtc);
        Write("bar", ("event", "gap"), ("detail", detail), ("broker", BrokerGapCheck.Text(answer)));
        if (!_dataGap)
        {
            _dataGap = true;
            Alert(AlertKind.DataGap, detail + "; entries blocked until recovery reloads the history", now);
        }
    }

    // REC-022: one read of the newest closed bars of the series from the history port of the last start or
    // reconnect; never stored. Any failure gives "unreadable" (null): it is journaled, counted and alerted as an
    // error of source gap-check (REC-011) and never leaves the handler, so the bar is still fed.
    private IReadOnlyList<Bar?>? BrokerNewestBars(TimeFrame timeFrame)
    {
        try
        {
            IBarHistory history = _history ?? throw new InvalidOperationException("No " + timeFrame + " bar history port (REC-022).");
            IReadOnlyList<Bar?>? bars = history.ClosedBars(timeFrame, BrokerGapCheck.BarsRead);
            if (bars == null)
            {
                throw new InvalidOperationException("The " + timeFrame + " bar history gave no list (REC-022).");
            }

            if (bars.Any(bar => bar == null))
            {
                throw new InvalidOperationException("The " + timeFrame + " bar history gave a list with a missing entry (REC-022).");
            }

            return bars;
        }
        catch (Exception exception)
        {
            RecordError("gap-check", exception);
            return null;
        }
    }

    // REC-023 (spec v0.25 row CN): whether a repeated bar is the bar processed last in its series. The four prices
    // are compared as they are, without a tolerance: this is an identity test of two bars, not a comparison of
    // prices after arithmetic, so PriceMath does not apply.
    private static string SameBar(Bar? last, Bar bar)
    {
        if (last == null || last.OpenTimeUtc != bar.OpenTimeUtc)
        {
            return "unknown";
        }

        bool same = last.Open.Equals(bar.Open) && last.High.Equals(bar.High) && last.Low.Equals(bar.Low) && last.Close.Equals(bar.Close);
        return same ? "yes" : "no";
    }

    // ------------------------------------------------------------------ duties

    private void WeekendDuty()
    {
        // Set by recovery after a start or reconnect in the weekend window (owner decision of 2026-11-16);
        // the Friday close of a bot that keeps running is EXE-013.
        // REC-021 (row CI): on a Sunday (UTC) it leaves alone what was created or opened since 00:00 UTC, and says so once.
        if (!_weekendClosePending)
        {
            return;
        }

        DateTime now = Now();
        if (!_safety.HasSymbolExposure(now))
        {
            _weekendClosePending = false;
            JournalWeekendKept(now);
            return;
        }

        if (!_safety.MarketOpen())
        {
            return;
        }

        JournalActions("weekend-close", _safety.CloseSymbolTrades("weekend close", now));
        JournalWeekendKept(now);
        _weekendClosePending = _safety.HasSymbolExposure(now);
    }

    private void JournalWeekendKept(DateTime now)
    {
        foreach (string trade in _safety.NewWeekSymbolTrades(now))
        {
            Write("weekend-close", ("event", "kept"), ("trade", trade), ("reason", "new week"));
        }
    }

    // EXE-016: against a closed market no close or cancel request is sent; the weekend close does it at the reopen.
    private void FridayCloseDuty(DateTime now)
    {
        if (!_trades.FridayCloseDue(now) || _safety.MarketOpen())
        {
            JournalActions("friday-close", _trades.FridayClose(now));
            return;
        }

        if (!_safety.HasSymbolExposure())
        {
            return;
        }

        _weekendClosePending = true;
        if (_fridayCloseDeferredDay != now.Date)
        {
            // One line per Friday, not per minute.
            _fridayCloseDeferredDay = now.Date;
            Write("friday-close", ("event", "deferred"), ("reason", "market-closed"));
        }
    }

    // EXE-024 (SIG-033): a void setup's unresolved placement is never resent and its pending order is cancelled;
    // nothing is sent when no such order is pending. An order of that id that appears later (an unclear
    // placement) is cancelled at a later bar. Read from the broker each time; only the id is remembered.
    private void RangeVoidDuty(SessionRangeSetup? voided)
    {
        if (voided != null)
        {
            _voidRangeId = voided.Id;
            Write("range", ("event", "void"), ("id", voided.Id));
            foreach (PlaceResult result in _orders.AbandonUnresolved(voided.Id, "setup void"))
            {
                Write("order", ("event", "resolved"), ("label", result.Label), ("outcome", result.Outcome.ToString()), ("detail", result.Detail));
            }
        }

        if (_voidRangeId != null)
        {
            JournalActions("range-void", _trades.CancelOrdersOf(_voidRangeId, "range void"));
        }
    }

    // EXE-025: in SessionRange mode, (EXE-033) in Overnight mode with NightExitNy and the duty name night-exit, and
    // (EXE-034 (b)) in LevelBreak mode with LevelExitNy and the duty name level-exit; in the other modes nothing.
    // Against a closed market no request is sent and the exit, which stays due, is made at the first call after
    // the reopen (as EXE-016). Positions are read from the broker each time.
    // EXE-026: at a closed M15 bar whose close time is at or after the exit the close is sent without reading the
    // reported market state, since the bar is proof that the market trades; the timer (barClose null) and a bar
    // that closed before the exit keep the market check. One call per bar, so one close request per bar.
    private void RangeExitDuty(DateTime now, DateTime? barClose)
    {
        TimeSpan? exit = _sessionRange?.ExitNy ?? _overnight?.NightExitNy ?? _levelBreak?.LevelExitNy;
        if (exit == null || !_trades.RangeExitDue(now, exit.Value))
        {
            return;
        }

        string duty = _levelBreak is not null ? "level-exit" : _overnight is not null ? "night-exit" : "range-exit";
        bool barAtExit = barClose.HasValue && _trades.RangeExitDue(barClose.Value, exit.Value);
        if (barAtExit || _safety.MarketOpen())
        {
            JournalActions(duty, _trades.RangeExit(now, exit.Value));
            return;
        }

        if (_rangeExitDeferredDay != now.Date)
        {
            // One line per day, not per minute.
            _rangeExitDeferredDay = now.Date;
            Write(duty, ("event", "deferred"), ("reason", "market-closed"));
        }
    }

    // EXE-035 (spec 3.11 "Five-hour exit", row BY): in LevelBreak mode with LevelStaleHours above 0, at a live M15 bar only.
    // BarClosed is the live path: the bars that recovery replays go to the signal engine with replay true and never come
    // here, a bar that was already processed is ignored before the duties, and a bar fed while recovering or
    // disconnected returns early. No state is kept: the trade manager reads the positions and the quote from the broker.
    // One line per examined position, with the entry time, the entry price and the quote.
    private void LevelStaleDuty(DateTime barClose)
    {
        double hours = _levelBreak?.LevelStaleHours ?? 0.0;
        if (hours <= 0.0)
        {
            return;
        }

        foreach (LevelStaleCheck check in _trades.LevelStale(barClose, hours))
        {
            Write(
                "action",
                ("duty", "level-stale"),
                ("id", check.Id.ToString(CultureInfo.InvariantCulture)),
                ("outcome", check.Outcome.ToString()),
                ("side", check.Side.ToString()),
                ("entryTime", JournalFormat.Time(check.EntryTimeUtc)),
                ("entry", JournalFormat.Price(check.EntryPrice)),
                (check.Side == Side.Buy ? "bid" : "ask", JournalFormat.Price(check.Quote)));
        }
    }

    // SIG-033, EXE-024: once the day's order is not pending at the broker (never placed, filled, expired or
    // cancelled) and no placement of the symbol is unresolved, the tracker stops watching the setup for a void.
    private void ReleaseRangeSetup()
    {
        SignalEngine engine = _engine!;
        SessionRangeSetup? setup = engine.RangeSetup;
        if (setup == null || _orders.HasUnresolved(_symbol) || _trades.HasPendingOrderOf(setup.Id))
        {
            return;
        }

        engine.OrderNoLongerPending(setup.Id);
    }

    private void ResolvePending(GuardStatus guard, DateTime now, string? noResendReason)
    {
        if (_orders.UnresolvedCount == 0 || !_machine.AllowsNewOrders || !guard.EntriesAllowed)
        {
            // A resend is a new order: only in Running (REC-001). Until then the placement waits, and the
            // order manager abandons it once the signal is too old (EXE-009).
            return;
        }

        // RSK-020: with the monthly loss limit reached or its status unknown a resend is a new entry that may not
        // go out; the placement is abandoned with that reason. With the limit 0 the reason is null: as before.
        foreach (PlaceResult result in _orders.ResolvePending(_recentM15, noResendReason))
        {
            Write("order", ("event", "resolved"), ("label", result.Label), ("outcome", result.Outcome.ToString()), ("detail", result.Detail));
            if (result.Outcome == PlaceOutcome.RequestLimitReached)
            {
                EnterHalt(HaltCause.RequestLimit, "request limit: " + result.Detail, now);
            }
        }
    }

    private void PlaceSignals(IReadOnlyList<Signal> signals, IReadOnlyList<Zone> zonesBefore, GuardStatus guard, DateTime now)
    {
        foreach (Signal signal in SignalOrder.ForEvaluation(signals))
        {
            Zone? zone = zonesBefore.FirstOrDefault(z => string.Equals(z.Id, signal.ZoneId, StringComparison.Ordinal));
            SkipRecord? skip = PlaceSignal(signal, guard, now, out PlannedOrder? order);
            SymbolInfo? info = SymbolOrNull();
            NewsStatus? news = NewsStatusFor(now);
            // SIG-042: in SessionRange mode with RangeTrendFastEma above 0 the direction used, else the bias as before.
            Bias bias = _engine!.JournalBias;
            SignalJournalEntry entry = skip != null
                ? SignalJournalEntry.Skipped(signal, _symbol, bias, zone, skip, info, news)
                : SignalJournalEntry.Taken(order!, bias, zone, info, news);
            _ops.Journal.Signal(entry);
        }
    }

    // One signal (OPS-001): returns its skip record, or null when it became an order.
    private SkipRecord? PlaceSignal(Signal signal, GuardStatus guard, DateTime now, out PlannedOrder? order)
    {
        order = null;
        if (!guard.EntriesAllowed)
        {
            string why = "risk data unavailable: " + (guard.DataProblem ?? "a guard could not be computed");
            var skip = new SkipRecord(_symbol, signal.ZoneId, SkipReason.BrokerDataInvalid, 0.0, 0.0, why, now);
            _events.Skipped(skip);
            return skip;
        }

        var context = new PreTradeContext(_symbol, _machine.State, _engine!.Zones, _orders.HasUnresolved(_symbol));
        PreTradeResult result = _filters.EvaluateWithWaiver(signal, context, out string? waivedBudget);
        if (!result.IsAllowed)
        {
            return result.Skip;
        }

        if (waivedBudget != null)
        {
            // REC-014: only possible with BacktestHaltsLogOnly; the trade is placed and the block recorded.
            RecordedOnly(WouldBlock, DailyBudgetCause, "daily risk budget: " + waivedBudget, now);
        }

        CircuitBreakerDecision check = _requests.CheckBeforeRequest(now);
        if (check.Halt && !HaltRecordedOnly(HaltCause.RequestLimit, "request limit: " + check.Detail, now))
        {
            // RSK-010: the request that would exceed the limit is never sent; the instance halts.
            var skip = new SkipRecord(_symbol, signal.ZoneId, SkipReason.RequestLimitReached, check.LastHourCount, check.HourLimit, check.Detail, now);
            _events.Skipped(skip);
            EnterHalt(HaltCause.RequestLimit, "request limit: " + check.Detail, now);
            return skip;
        }

        order = result.Order!;
        PlaceResult placed = _orders.TryPlace(order);
        Write("order", ("event", "placement"), ("label", placed.Label), ("outcome", placed.Outcome.ToString()), ("detail", placed.Detail));
        if (placed.Outcome == PlaceOutcome.RequestLimitReached)
        {
            EnterHalt(HaltCause.RequestLimit, "request limit: " + placed.Detail, now);
        }

        return null;
    }

    // REC-016: the symbol's weekly trading sessions, read from the broker at the moment of the check and
    // never stored. When the symbol cannot be read the check runs without sessions: more gaps, never fewer.
    private IReadOnlyList<TradingSession> SessionsNow()
    {
        return SymbolForSessions()?.Sessions ?? NoSessions;
    }

    // REC-016: the start line's sessions field.
    private string SessionsText()
    {
        SymbolInfo? info = SymbolForSessions();
        return info == null ? "unavailable" : TradingSession.ListText(info.Sessions);
    }

    // REC-016 (owner answer of 2026-11-17 on #50): any failure of the symbol read gives "no sessions" and never
    // aborts the handler. A data problem is journaled by SymbolOrNull; any other exception is journaled, counted
    // and alerted as an error (REC-011), and the caller goes on.
    private SymbolInfo? SymbolForSessions()
    {
        try
        {
            return SymbolOrNull();
        }
        catch (Exception exception)
        {
            RecordError("symbol-sessions", exception);
            return null;
        }
    }

    private SymbolInfo? SymbolOrNull()
    {
        try
        {
            return _broker.GetSymbol(_symbol);
        }
        catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
        {
            Write("ops", ("event", "symbol-unavailable"), ("reason", exception.GetType().Name + ": " + OneLine(exception.Message)));
            return null;
        }
    }

    private NewsStatus? NewsStatusFor(DateTime now)
    {
        return _newsEnabled ? _news.StatusAt(now) : null;
    }

    private void CheckRequestLimit(DateTime now)
    {
        CircuitBreakerDecision decision = _requests.Evaluate(now);
        if (decision.Halt)
        {
            EnterHalt(HaltCause.RequestLimit, "request limit: " + decision.Detail, now);
        }
    }

    private void RefreshNews(DateTime now)
    {
        NewsUpdate update = _news.Refresh(now);
        foreach (NewsFeedReport report in update.Reports)
        {
            Write("news", ("source", report.Source), ("outcome", report.Outcome.ToString()), ("detail", report.Detail));
            if (report.Outcome == NewsFeedOutcome.DownloadAccepted)
            {
                _newsSourcesDown.Remove(report.Source);
            }
            else if (report.Outcome == NewsFeedOutcome.DownloadRejected && _newsSourcesDown.Add(report.Source))
            {
                // Once per outage of the source (owner decision on pull request #20).
                Alert(AlertKind.NewsFeedDown, "news source " + report.Source + " download failed: " + report.Detail, now);
            }
        }

        // Calendar unavailable and malformed downloads are raised by WP09 (OpsEvents.NewsUpdated).
        _ops.Events.NewsUpdated(update, now);
        if (update.Recovered)
        {
            Write("news", ("event", "calendar-available"));
        }
    }

    private void AddRecent(Bar bar)
    {
        _recentM15.Add(bar);
        if (_recentM15.Count > RecoveryService.RecentM15Count)
        {
            _recentM15.RemoveAt(0);
        }
    }

    // OPS-002: the largest adverse and favourable moves in R over the closed M15 bars of the trade's life
    // and its exit price. Journal only: reads bars, changes nothing. Null (NA) when the plan, its comment
    // or the bars are missing.
    private (double AdverseR, double FavourableR)? Excursion(ClosedTradeInfo trade, OpenedTradePlan? plan)
    {
        CommentPlan? levels = OrderComment.TryParse(plan?.Comment);
        DateTime now = _lastKnownServerTimeUtc ?? trade.CloseTimeUtc;
        double bars = Math.Ceiling((now - trade.EntryTimeUtc).TotalMinutes / 15.0) + 2.0;
        if (plan == null || levels == null || _history == null || !(bars >= 1.0))
        {
            return null;
        }

        try
        {
            IReadOnlyList<Bar> m15 = _history.ClosedBars(TimeFrame.M15, (int)Math.Min(bars, MaxExcursionBars));
            return TradeExcursion.ForTrade(plan.Side, plan.EntryPrice, levels.Stop, trade.EntryTimeUtc, trade.CloseTimeUtc, trade.ClosingPrice, m15);
        }
        catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
        {
            // Journal only: the trade line is still written, with mae and mfe NA.
            Write("trade", ("event", "excursion-unavailable"), ("reason", exception.GetType().Name + ": " + OneLine(exception.Message)));
            return null;
        }
    }

    // SIM-001: one machine-readable line per closed bot trade for the backtest trade log. Journal only.
    private void WriteTradeLogLine(ClosedTradeInfo trade, OpenedTradePlan? plan)
    {
        _tradeLogLines++;
        TradeLogRow row = TradeLogLine.Build(trade, plan?.Side, plan?.EntryPrice, plan?.Comment);
        _ops.Journal.Write(trade.CloseTimeUtc, TradeLogLine.Category, TradeLogLine.Fields(_tradeLogLines, row));
    }

    private void TouchLastSeen(DateTime now)
    {
        _store.Set(RecoveryService.LastSeenKey, now.ToString("o", CultureInfo.InvariantCulture));
    }

    // ------------------------------------------------------------------ errors, journal, alerts

    private void Guard(string handler, Action body)
    {
        try
        {
            body();
        }
        catch (Exception exception)
        {
            RecordError(handler, exception);
        }
    }

    private void RecordError(string handler, Exception exception)
    {
        // Never throws: this is the last line of defence of every handler (REC-011). WP09's journal never throws.
        DateTime now = SafeNow(out bool timeKnown);
        CircuitBreakerDecision decision = _errors.Record(now);
        JournalError(handler, exception, now, timeKnown, decision);
        if (!decision.Halt)
        {
            return;
        }

        try
        {
            EnterHalt(HaltCause.ErrorLimit, "error storm: " + decision.Detail, now);
        }
        catch (Exception haltException)
        {
            // The state is Halted already (the machine changes before the cancels); the failed cancels are journaled.
            _ops.Journal.Error(now, "halt", haltException);
        }
    }

    private DateTime Now()
    {
        DateTime now = _broker.ServerTimeUtc;
        if (now.Kind != DateTimeKind.Utc)
        {
            throw new InvalidOperationException("The broker's server time is not UTC (REC-012).");
        }

        _lastKnownServerTimeUtc = now;
        return now;
    }

    // OPS-008 (2): the error is counted for RSK-010 above in every case; a repeat of the group's last written
    // error within 60 minutes is neither journaled nor alerted. When the server time could not be read the
    // interval cannot be measured, so the error is always written.
    private void JournalError(string handler, Exception exception, DateTime now, bool timeKnown, CircuitBreakerDecision decision)
    {
        int? leftOut = timeKnown ? _limits.Error(handler, exception, now) : 0;
        if (!leftOut.HasValue)
        {
            return;
        }

        string text = "handler=" + handler + " type=" + exception.GetType().Name + " message=" + OneLine(exception.Message)
            + " errors-last-hour=" + decision.LastHourCount.ToString(CultureInfo.InvariantCulture);
        if (leftOut.Value > 0)
        {
            _ops.Journal.Error(now, handler, exception, leftOut.Value);
            text += " left-out=" + Text(leftOut.Value);
        }
        else
        {
            _ops.Journal.Error(now, handler, exception);
        }

        TryAlert(AlertKind.Error, text, now);
    }

    private DateTime SafeNow(out bool known)
    {
        known = true;
        try
        {
            return Now();
        }
        catch (Exception exception)
        {
            // Used only while recording another error: the time falls back to the last one known, and the
            // failure is journaled with it.
            DateTime fallback = _lastKnownServerTimeUtc ?? FallbackTimeUtc;
            _ops.Journal.Error(fallback, "time", exception);
            known = false;
            return fallback;
        }
    }

    private void Record(StateTransition transition)
    {
        _ops.Journal.State(transition.AtUtc, transition.From, transition.To, transition.Reason);
        Alert(AlertKind.StateChanged, transition.From + " -> " + transition.To + ": " + transition.Reason, transition.AtUtc);
    }

    private void JournalActions(string what, IReadOnlyList<TradeAction> actions)
    {
        foreach (TradeAction action in actions)
        {
            Write("action", ("duty", what), ("id", action.Id.ToString(CultureInfo.InvariantCulture)), ("outcome", action.Outcome.ToString()), ("detail", action.Detail));
        }
    }

    private void Alert(AlertKind kind, string message, DateTime now)
    {
        if (AlertKinds.Telegram(kind).HasValue)
        {
            _ops.Alerts.Raise(kind, message, now);
        }
        else
        {
            // Journal only by the Telegram table (spec 11); the notice is journaled.
            Write("notice", ("kind", kind.ToString()), ("message", message));
        }
    }

    private void TryAlert(AlertKind kind, string message, DateTime now)
    {
        try
        {
            Alert(kind, message, now);
        }
        catch (Exception exception)
        {
            _ops.Journal.Error(now, "alert", exception);
        }
    }

    private void Write(string category, params (string Key, string? Value)[] fields)
    {
        _ops.Journal.Write(_lastKnownServerTimeUtc ?? FallbackTimeUtc, category, fields);
    }

    private static AlertKind AlertFor(HaltCause cause)
    {
        switch (cause)
        {
            case HaltCause.KillSwitch:
                return AlertKind.KillSwitch;
            case HaltCause.EmergencyGuard:
                return AlertKind.EmergencyGuard;
            case HaltCause.RequestLimit:
                return AlertKind.CircuitBreaker;
            default:
                return AlertKind.ErrorStorm;
        }
    }

    private static string OneLine(string? text)
    {
        return (text ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
    }

    /// <summary>
    /// The execution hook: forwards skip records and alerts to WP09's <see cref="OpsEvents"/>
    /// (journal and Telegram, OPS-001, OPS-004).
    /// </summary>
    private sealed class CoreEvents : IExecutionEvents
    {
        private readonly BotCore _core;

        internal CoreEvents(BotCore core)
        {
            _core = core;
        }

        public void Skipped(SkipRecord skip)
        {
            _core._ops.Events.Skipped(skip);
        }

        public void Alert(ExecutionAlert alert)
        {
            _core._ops.Events.Alert(alert);
        }
    }

    /// <summary>
    /// Trade events found by the trade journal (REC-008), each exactly once: an opening is journaled and
    /// alerted as TradeOpened; a closing goes to WP09's trade journal (OPS-002) and is alerted as TradeClosed.
    /// </summary>
    private sealed class CoreTradeEvents : ITradeEvents
    {
        private readonly BotCore _core;

        internal CoreTradeEvents(BotCore core)
        {
            _core = core;
        }

        public void Opened(PositionInfo position, DateTime atUtc)
        {
            _core.Write(
                "position",
                ("event", "opened"),
                ("symbol", position.Symbol),
                ("position", Text(position.Id)),
                ("label", position.Label),
                ("side", position.Side.ToString()),
                ("volume", Text(position.VolumeUnits)),
                ("entry", Text(position.EntryPrice)),
                ("stop", position.StopLoss.HasValue ? Text(position.StopLoss.Value) : null),
                ("target", position.TakeProfit.HasValue ? Text(position.TakeProfit.Value) : null),
                ("opened", position.OpenTimeUtc.ToString("o", CultureInfo.InvariantCulture)));
            string text = "position " + Text(position.Id) + " " + position.Side + " " + Text(position.VolumeUnits) + " at " + Text(position.EntryPrice);
            _core.Alert(AlertKind.TradeOpened, text, atUtc);
        }

        public void Closed(ClosedTradeInfo trade, OpenedTradePlan? plan, DateTime atUtc)
        {
            double? pipSize = _core.SymbolOrNull()?.PipSize;
            (double AdverseR, double FavourableR)? moves = _core.Excursion(trade, plan);
            _core._ops.Journal.Trade(new TradeJournalEntry(trade, plan?.Comment, plan?.Side, plan?.EntryPrice, pipSize, trade.ExitReason, moves?.AdverseR, moves?.FavourableR));
            if (_core._writeTradeLog)
            {
                _core.WriteTradeLogLine(trade, plan);
            }

            string text = "position " + Text(trade.PositionId) + " closed, net " + trade.NetProfit.ToString("0.00", CultureInfo.InvariantCulture);
            _core.Alert(AlertKind.TradeClosed, text, atUtc);
        }
    }

    // EXE-032: profile, pip size, the four effective values and the automatic ones by their cTrader names.
    private static IEnumerable<(string Key, string? Value)> ProfileFields(SymbolProfileResult profile)
    {
        var automatic = new List<string>();
        if (profile.MaxSpreadPipsAuto)
        {
            automatic.Add(SymbolProfileValues.MaxSpreadPips);
        }

        if (profile.MinStopPipsAuto)
        {
            automatic.Add(SymbolProfileValues.MinStopPips);
        }

        if (profile.ChochMinStopPipsAuto)
        {
            automatic.Add(SymbolProfileValues.ChochMinStopPips);
        }

        if (profile.MaxVolumeUnitsAuto)
        {
            automatic.Add(SymbolProfileValues.MaxVolumeUnits);
        }

        return new (string Key, string? Value)[]
        {
            ("profile", profile.Profile.ToString()),
            ("pipSize", Number(profile.PipSize)),
            ("maxSpreadPips", Number(profile.MaxSpreadPips)),
            ("minStopPips", Number(profile.MinStopPips)),
            ("chochMinStopPips", Number(profile.ChochMinStopPips)),
            ("maxVolumeUnits", Number(profile.MaxVolumeUnits)),
            ("auto", automatic.Count == 0 ? "none" : string.Join(",", automatic)),
        };
    }

    private static string Number(double value)
    {
        return value.ToString("R", CultureInfo.InvariantCulture);
    }
}

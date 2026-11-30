using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;
using Night = ZoneFvg.Core.Tests.OvernightBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-034 (a), (b) and (d), and the start line of PLT-023, through <see cref="BotCore"/> and a
/// <see cref="FakeBroker"/> on the example XAUUSD of <see cref="LevelBreakBotData"/>. Trading day
/// Wednesday 2026-03-11 (it starts on Tuesday evening, summer time in New York): the evaluation
/// bar closes at 22:15 UTC on 2026-03-10; the level high is 2669.55, so the order is a buy stop at
/// 2669.85 (stop 2621.55, target 2765.55; 0.6% of 100,000 at 48.30 USD per ounce = 12 ounces,
/// 579.60 at risk); it lives until 12:00 New York, 16:00 UTC on 2026-03-11, and the timed exit is
/// due at 16:30 New York, 20:30 UTC. With the falling bars the order is a sell stop at 2630.45
/// (stop 2678.45 + 0.30 = 2678.75, target 2534.45).
/// </summary>
public class Exe034LevelBreakScenarios
{
    private static readonly DateTime Wednesday = new(2026, 3, 11);
    private static readonly DateTime Start = Data.Utc(2026, 3, 10, 12, 0);
    private static readonly DateTime Placement = Data.Utc(2026, 3, 10, 22, 15);
    private static readonly DateTime ExpiryUtc = Data.Utc(2026, 3, 11, 16, 0);
    private static readonly DateTime ExitUtc = Data.Utc(2026, 3, 11, 20, 30);
    private static readonly string Label = Data.Label(Data.BuyId(Wednesday));

    private static BotHarness Placed(BotParameters? parameters = null)
    {
        BotHarness h = Data.Started(Start, Data.Bars(), parameters);
        h.FeedTo(Placement);
        return h;
    }

    // The ask reaches the buy stop 2669.85 at 22:30 UTC.
    private static (BotHarness Harness, long Position) Filled()
    {
        BotHarness h = Placed();
        Assert.Equal(Label, Assert.Single(h.Broker.GetPendingOrders()).Label);
        h.Broker.ReportExitReasons = true;
        h.Broker.AdvanceTo(Data.Utc(2026, 3, 10, 22, 30));
        h.Broker.Tick(Data.Symbol, 2669.7, 2670.0);
        h.Core.OnTradeEvent();
        PositionInfo position = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(Label, position.Label);
        return (h, position.Id);
    }

    // The journal also holds the replayed signals of the earlier trading days (skip=SignalFromReplay); a trading day has one line.
    private static string SignalLine(BotHarness h, string id)
    {
        return Assert.Single(h.Journal.Lines("signal"), line => line.Contains(" zone=" + id + " ", StringComparison.Ordinal));
    }

    private static int LiveSignalLines(BotHarness h)
    {
        return h.Journal.Lines("signal").Count(line => !line.Contains(" skip=SignalFromReplay", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ placement

    [Fact]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "PLT-023")]
    public void Placement_AtThe1815Bar_ABuyStopAtTheLevelHighWithTheLabelTheExpiryAndTheJournalLines()
    {
        BotHarness h = Placed();

        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal("ZFVG|v1|XAUUSD|LH-20260311", order.Label);
        Assert.Equal(Side.Buy, order.Side);
        Assert.Equal(2669.85, order.EntryPrice, 9);
        Assert.Equal(2621.55, order.StopLoss!.Value, 9);
        Assert.Equal(2765.55, order.TakeProfit!.Value, 9);
        Assert.Equal(ExpiryUtc, order.ExpiryUtc);
        Assert.Equal(12.0, order.VolumeUnits);
        BrokerRequest request = Assert.Single(h.Broker.Requests);
        Assert.NotNull(request.StopOrder);
        Assert.Null(request.Order);
        Assert.Equal(Placement, request.AtUtc);
        Assert.Equal("e=2669.85;s=2621.55;t=2765.55;r=579.60;h=" + Data.Hash, order.Comment);

        string line = SignalLine(h, "LH-20260311");
        Assert.Contains(" signal symbol=XAUUSD result=taken bias=Long zone=LH-20260311 zoneProximal=NA zoneDistal=NA fvgUpper=NA fvgLower=NA entry=2669.85 stop=2621.55 target=2765.55 stopPips=4830.0 volume=12 spreadPips=30.0 costToRisk=0.006 ", line, StringComparison.Ordinal);
        Assert.EndsWith(" skip=none kind=levelbreak level=2669.55", line, StringComparison.Ordinal);
        string start = Assert.Single(h.Journal.Lines("start"));
        Assert.Contains(" hash=" + Data.Hash + " ", start, StringComparison.Ordinal);
        Assert.EndsWith(" mode=LevelBreak brake=off", start, StringComparison.Ordinal);
        ScenarioAssert.Global(h.Broker);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Placement_FallingD1_ASellStopAtTheLevelLowWithTheSpreadOnTheStop()
    {
        BotHarness h = Data.Started(Start, Data.Bars(falling: true));

        h.FeedTo(Placement);

        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal("ZFVG|v1|XAUUSD|LL-20260311", order.Label);
        Assert.Equal(Side.Sell, order.Side);
        Assert.Equal(2630.45, order.EntryPrice, 9);
        Assert.Equal(2678.75, order.StopLoss!.Value, 9);
        Assert.Equal(2534.45, order.TakeProfit!.Value, 9);
        Assert.Equal(ExpiryUtc, order.ExpiryUtc);
        Assert.Equal(12.0, order.VolumeUnits);
        Assert.NotNull(Assert.Single(h.Broker.Requests).StopOrder);

        string line = SignalLine(h, "LL-20260311");
        Assert.Contains(" result=taken bias=Short zone=LL-20260311 zoneProximal=NA zoneDistal=NA fvgUpper=NA fvgLower=NA entry=2630.45 stop=2678.75 target=2534.45 stopPips=4830.0 volume=12 ", line, StringComparison.Ordinal);
        Assert.EndsWith(" skip=none kind=levelbreak level=2630.45", line, StringComparison.Ordinal);
        ScenarioAssert.Global(h.Broker);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Placement_OneOrderPerTradingDay_ItExpiresAt1200NewYorkAndNothingMoreUntilTheNextEvening()
    {
        BotHarness h = Placed();

        h.FeedTo(ExpiryUtc.AddMinutes(-15.0));
        Assert.Equal(Label, Assert.Single(h.Broker.GetPendingOrders()).Label);
        h.FeedTo(ExpiryUtc);
        Assert.Empty(h.Broker.GetPendingOrders());

        // No order is placed again that trading day, and nothing is cancelled or closed: the broker ended the order.
        h.FeedTo(Data.Utc(2026, 3, 11, 22, 0));
        h.Timer(Data.Utc(2026, 3, 11, 22, 1));
        Assert.Single(h.Broker.Requests);
        Assert.Equal(0, h.Journal.Count("action", "duty=level-exit "));

        h.FeedTo(Data.Utc(2026, 3, 11, 22, 15));
        Assert.Equal(2, h.Count(BrokerCall.Place));
        PendingOrderInfo next = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Data.Label(Data.BuyId(new DateTime(2026, 3, 12))), next.Label);
        Assert.Equal(2669.90, next.EntryPrice, 9);
        Assert.Equal(Data.Utc(2026, 3, 12, 16, 0), next.ExpiryUtc);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(2669.55, 2669.85)]
    [InlineData(2669.90, 2670.20)]
    public void Placement_AskAlreadyAtOrAboveTheEntry_SkippedAsEntryAlreadyReached(double bid, double ask)
    {
        BotHarness h = Data.Started(Start, Data.Bars());
        h.Broker.SetSymbol(Night.Gold() with { Bid = bid, Ask = ask });

        h.FeedTo(Placement);

        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Equal(0, h.Count(BrokerCall.Place));
        string line = SignalLine(h, "LH-20260311");
        Assert.Contains(" result=skipped bias=Long ", line, StringComparison.Ordinal);
        Assert.EndsWith(" skip=EntryAlreadyReached kind=levelbreak level=2669.55", line, StringComparison.Ordinal);

        // The trading day gives no second signal, also when price falls back below the level.
        h.Broker.SetSymbol(Night.Gold());
        h.FeedTo(Data.Utc(2026, 3, 11, 20, 0));
        Assert.Equal(0, h.Count(BrokerCall.Place));
        Assert.Equal(1, LiveSignalLines(h));
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(0.41, false, "41.0")]
    [InlineData(0.40, true, "40.0")]
    public void Placement_SpreadAboveMaxSpreadPips_SkippedAsSpreadTooWide(double spread, bool taken, string spreadPips)
    {
        BotHarness h = Data.Started(Start, Data.Bars(), spread: spread);

        h.FeedTo(Placement);

        string line = SignalLine(h, "LH-20260311");
        Assert.Contains(" spreadPips=" + spreadPips + " ", line, StringComparison.Ordinal);
        Assert.Contains(taken ? " result=taken " : " result=skipped ", line, StringComparison.Ordinal);
        if (taken)
        {
            // The spread at placement is added to the entry only: 2669.55 + 0.40.
            PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
            Assert.Equal(2669.95, order.EntryPrice, 9);
            Assert.Equal(2621.55, order.StopLoss!.Value, 9);
            Assert.Equal(2765.55, order.TakeProfit!.Value, 9);
        }
        else
        {
            Assert.EndsWith(" skip=SpreadTooWide kind=levelbreak level=2669.55", line, StringComparison.Ordinal);
            Assert.Empty(h.Broker.GetPendingOrders());
        }
    }

    // ------------------------------------------------------------------ news and Friday

    [Fact]
    [Trait("Req", "EXE-034")]
    public void News_AWindowBeforeTheEndOfTheOrder_TheOrderEndsAtTheWindowStartAndIsNotPlacedAgain()
    {
        // The USD event at 13:30 UTC on 2026-03-11 makes a window from 13:00 to 14:00 UTC; 12:00 New York is 16:00 UTC.
        BotHarness h = Placed(Data.Parameters(news: RecoveryData.News));

        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Label, order.Label);
        Assert.Equal(Data.Utc(2026, 3, 11, 13, 0), order.ExpiryUtc);

        h.FeedTo(Data.Utc(2026, 3, 11, 12, 45));
        Assert.Single(h.Broker.GetPendingOrders());
        h.FeedTo(Data.Utc(2026, 3, 11, 13, 0));
        Assert.Empty(h.Broker.GetPendingOrders());

        // Row BV: the order that a news window ended is not placed again that day.
        h.FeedTo(Data.Utc(2026, 3, 11, 20, 45));
        Assert.Equal(1, h.Count(BrokerCall.Place));
        Assert.Equal(0, h.Count(BrokerCall.Cancel));
        Assert.Empty(h.Broker.GetPendingOrders());
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void News_InsideAWindowAtTheEvaluationBar_SkippedAsNewsWindowAndNotPlacedAfterIt()
    {
        // A USD event at 22:30 UTC on 2026-03-10: the window runs from 22:00 to 23:00 UTC and holds the 22:15 bar.
        BotHarness h = Placed(Data.Parameters(news: "2026-03-10 22:30,USD,High,Event\n"));

        Assert.Empty(h.Broker.GetPendingOrders());
        string line = SignalLine(h, "LH-20260311");
        Assert.Contains(" result=skipped ", line, StringComparison.Ordinal);
        Assert.EndsWith(" skip=NewsWindow kind=levelbreak level=2669.55", line, StringComparison.Ordinal);

        h.FeedTo(Data.Utc(2026, 3, 11, 20, 0));
        Assert.Equal(0, h.Count(BrokerCall.Place));
        Assert.Equal(1, LiveSignalLines(h));
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData("22:59", false)] // the window starts at 22:29: 14 minutes of order life
    [InlineData("23:00", true)]  // 22:30: exactly 15 minutes
    public void News_LessThan15MinutesToTheNextWindow_SkippedAsExpiryTooShort(string eventTime, bool placed)
    {
        BotHarness h = Placed(Data.Parameters(news: "2026-03-10 " + eventTime + ",USD,High,Event\n"));

        string line = SignalLine(h, "LH-20260311");
        if (placed)
        {
            Assert.Equal(Data.Utc(2026, 3, 10, 22, 30), Assert.Single(h.Broker.GetPendingOrders()).ExpiryUtc);
            Assert.Contains(" result=taken ", line, StringComparison.Ordinal);
        }
        else
        {
            Assert.Empty(h.Broker.GetPendingOrders());
            Assert.EndsWith(" skip=ExpiryTooShort kind=levelbreak level=2669.55", line, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Friday_TheOrderEndsAtFridayNoEntryUtc_AndTheFridayCloseComesBeforeTheTimedExit()
    {
        // Trading day Friday 2026-03-13: evaluated on Thursday at 22:15 UTC; level high 2669.65, buy stop 2669.95.
        var friday = new DateTime(2026, 3, 13);
        string label = Data.Label(Data.BuyId(friday));
        BotHarness h = Data.Started(Data.Utc(2026, 3, 12, 12, 0), Data.Bars());
        h.FeedTo(Data.Utc(2026, 3, 12, 22, 15));

        // 12:00 New York is 16:00 UTC; FridayNoEntryUtc 12:00 UTC comes first.
        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(label, order.Label);
        Assert.Equal(2669.95, order.EntryPrice, 9);
        Assert.Equal(Data.Utc(2026, 3, 13, 12, 0), order.ExpiryUtc);

        h.Broker.AdvanceTo(Data.Utc(2026, 3, 12, 22, 30));
        h.Broker.Tick(Data.Symbol, 2669.8, 2670.1);
        h.Core.OnTradeEvent();
        long position = Assert.Single(h.Broker.GetPositions()).Id;

        h.FeedTo(Data.Utc(2026, 3, 13, 19, 45));
        h.Timer(Data.Utc(2026, 3, 13, 19, 59));
        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Close));

        // FridayCloseUtc 20:00 UTC, half an hour before 16:30 New York (20:30 UTC).
        h.FeedTo(Data.Utc(2026, 3, 13, 20, 0));
        h.Timer(Data.Utc(2026, 3, 13, 20, 0));

        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(position, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close).TargetId);
        Assert.Equal(1, h.Journal.Count("action", "duty=friday-close id=" + position + " outcome=Closed "));

        h.FeedTo(Data.Utc(2026, 3, 13, 20, 30));
        h.Timer(Data.Utc(2026, 3, 13, 20, 31));
        Assert.Equal(1, h.Count(BrokerCall.Close));
        Assert.Equal(0, h.Journal.Count("action", "duty=level-exit "));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Friday_AnOrderThatDidNotFill_ExpiresAtFridayNoEntryUtc()
    {
        BotHarness h = Data.Started(Data.Utc(2026, 3, 12, 12, 0), Data.Bars());
        h.FeedTo(Data.Utc(2026, 3, 13, 11, 45));
        Assert.Single(h.Broker.GetPendingOrders());

        h.FeedTo(Data.Utc(2026, 3, 13, 12, 0));

        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Single(h.Broker.Requests);
    }

    // ------------------------------------------------------------------ the timed exit

    [Fact]
    [Trait("Req", "EXE-034")]
    public void TimedExit_At1630NewYork_ClosedOnceAtMarketByTheBot()
    {
        (BotHarness h, long position) = Filled();

        h.FeedTo(ExitUtc.AddMinutes(-15.0));
        h.Timer(ExitUtc.AddMinutes(-1.0));
        PositionInfo open = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(position, open.Id);
        Assert.Equal(2621.55, open.StopLoss!.Value, 9);
        Assert.Equal(2765.55, open.TakeProfit!.Value, 9);
        Assert.Equal(0, h.Count(BrokerCall.Close));

        h.FeedTo(ExitUtc);
        h.Core.OnTradeEvent();

        Assert.Empty(h.Broker.GetPositions());
        BrokerRequest close = Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close);
        Assert.Equal(position, close.TargetId);
        Assert.Equal(ExitUtc, close.AtUtc);
        Assert.Equal(TradeExitReason.ClosedByBot, Assert.Single(h.Broker.History).ExitReason);
        Assert.Equal(1, h.Journal.Count("action", "duty=level-exit id=" + position + " outcome=Closed "));
        Assert.Equal(0, h.Journal.Count("action", "duty=range-exit "));
        Assert.Equal(0, h.Journal.Count("action", "duty=night-exit "));

        h.FeedTo(ExitUtc.AddHours(1.0));
        h.Timer(ExitUtc.AddHours(1.0).AddMinutes(1.0));
        Assert.Equal(1, h.Count(BrokerCall.Close));
        ScenarioAssert.Global(h.Broker);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void TimedExit_MarketReportedClosedAtTheExitBar_TheCloseIsStillSent()
    {
        (BotHarness h, long position) = Filled();
        h.FeedTo(ExitUtc.AddMinutes(-15.0));
        h.Broker.SetSymbol(Night.Gold(marketOpen: false));

        h.FeedTo(ExitUtc);

        Assert.Equal(position, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close).TargetId);
        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(0, h.Journal.Count("level-exit", "level-exit event=deferred"));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void TimedExit_ByTheTimerWithTheMarketClosed_DeferredOnceAndClosedAtTheReopen()
    {
        (BotHarness h, long position) = Filled();
        h.FeedTo(ExitUtc.AddMinutes(-15.0));
        h.Broker.SetSymbol(Night.Gold(marketOpen: false));

        h.Timer(ExitUtc);
        h.Timer(ExitUtc.AddMinutes(1.0));
        h.Timer(ExitUtc.AddMinutes(10.0));

        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(1, h.Journal.Count("level-exit", "level-exit event=deferred reason=market-closed"));

        h.Broker.SetSymbol(Night.Gold());
        h.Timer(ExitUtc.AddMinutes(11.0));

        Assert.Equal(position, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close).TargetId);
        Assert.Empty(h.Broker.GetPositions());
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void TimedExit_CloseRefused_AlertedAndRetriedAtTheNextBar()
    {
        (BotHarness h, long position) = Filled();
        h.FeedTo(ExitUtc.AddMinutes(-15.0));
        h.Broker.Script(BrokerCall.Close, BrokerFault.Rejected, "MarketClosed");

        h.FeedTo(ExitUtc);

        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(1, h.Journal.Count("action", "duty=level-exit id=" + position + " outcome=CloseFailed "));

        h.FeedTo(ExitUtc.AddMinutes(15.0));

        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(2, h.Count(BrokerCall.Close));
        Assert.Equal(1, h.Journal.Count("action", "duty=level-exit id=" + position + " outcome=Closed "));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void TimedExit_ASessionRangeAndAnOvernightPositionAreNotClosedByTheLevelBreakInstance()
    {
        BotHarness h = Data.Started(Start, Data.Bars(), Data.Instance(EntryMode.LevelBreak, 0.6));
        string rangeLabel = Night.Label(Night.RangeId(Wednesday));
        string nightLabel = Night.Label(Night.Id(Wednesday));
        long range = h.Broker.AddPosition(Data.Symbol, Side.Buy, 10.0, 2662.3, 2638.0, 2710.0, rangeLabel, "comment");
        long night = h.Broker.AddPosition(Data.Symbol, Side.Buy, 12.0, Night.OrderEntry, Night.OrderStop, Night.OrderTarget, nightLabel, "comment");

        // Through the Overnight exit (06:45 UTC) and the SessionRange and LevelBreak exits (20:30 UTC) of 2026-03-11.
        h.FeedTo(Data.Utc(2026, 3, 11, 21, 0));
        h.Timer(Data.Utc(2026, 3, 11, 21, 1));

        Assert.Equal(new[] { range, night }, h.Broker.GetPositions().Select(p => p.Id).OrderBy(id => id).ToArray());
        Assert.DoesNotContain(h.Broker.Requests, request => request.TargetId == range || request.TargetId == night);
        Assert.Equal(0, h.Journal.Count("action", "duty=level-exit "));

        // Its own order was placed beside them (one slot for each family) and ended at 12:00 New York.
        Assert.Equal(Label, Assert.Single(h.Broker.Requests).StopOrder!.Label);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(EntryMode.SessionRange)]
    [InlineData(EntryMode.Overnight)]
    public void TimedExit_ALevelBreakPositionIsNotClosedByTheSessionRangeOrTheOvernightInstance(EntryMode mode)
    {
        BotHarness h = Night.Harness(Start, Night.Bars(Wednesday));
        h.Start(Start, Data.Instance(mode, mode == EntryMode.Overnight ? 0.5 : 0.6));
        long level = h.Broker.AddPosition(Data.Symbol, Side.Buy, 12.0, 2669.85, 2621.55, 2765.55, Label, "comment");

        // Through the Overnight exit (06:45 UTC) and the SessionRange exit (20:30 UTC) of 2026-03-11.
        h.FeedTo(Data.Utc(2026, 3, 11, 21, 0));
        h.Timer(Data.Utc(2026, 3, 11, 21, 1));

        Assert.Equal(level, Assert.Single(h.Broker.GetPositions(), p => p.Label == Label).Id);
        Assert.DoesNotContain(h.Broker.Requests, request => request.TargetId == level);
        Assert.Equal(0, h.Journal.Count("action", "duty=level-exit "));
        Assert.Equal(0, h.Journal.Count("action", "id=" + level + " "));
    }

    // ------------------------------------------------------------------ one trade slot for each instance

    [Fact]
    [Trait("Req", "EXE-034")]
    public void OneSlotEach_AnOpenOvernightPosition_DoesNotBlockTheLevelBreakOrder()
    {
        BotHarness h = Data.Started(Start, Data.Bars(), Data.Instance(EntryMode.LevelBreak, 0.6));
        long night = h.Broker.AddPosition(Data.Symbol, Side.Buy, 12.0, Night.OrderEntry, Night.OrderStop, Night.OrderTarget, Night.Label(Night.Id(Wednesday)), "comment");

        h.FeedTo(Placement);

        Assert.Equal(Label, Assert.Single(h.Broker.GetPendingOrders()).Label);
        Assert.Equal(night, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Contains(" result=taken ", SignalLine(h, "LH-20260311"), StringComparison.Ordinal);
        Assert.DoesNotContain(h.Journal.Lines("signal"), line => line.Contains("SymbolBusy", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void OneSlotEach_ASessionRangeInstancePlacesItsOrderBesideALevelBreakOrderAndAnOvernightPosition()
    {
        BotHarness h = Night.Harness(Start, Night.Bars(Wednesday));
        h.Start(Start, Data.Instance(EntryMode.SessionRange, 0.6));
        long night = h.Broker.AddPosition(Data.Symbol, Side.Buy, 12.0, Night.OrderEntry, Night.OrderStop, Night.OrderTarget, Night.Label(Night.Id(Wednesday)), "comment");
        long level = h.Broker.AddOrder(Data.Symbol, Side.Buy, 12.0, 2669.85, 2621.55, 2765.55, ExpiryUtc, Label, "comment");

        // The SessionRange evaluation of 2026-03-11 is at 03:00 New York, 07:00 UTC.
        h.FeedTo(Data.Utc(2026, 3, 11, 7, 0));

        string rangeLabel = Night.Label(Night.RangeId(Wednesday));
        Assert.Equal(new[] { Label, rangeLabel }, h.Broker.GetPendingOrders().OrderBy(o => o.Id).Select(o => o.Label).ToArray());
        Assert.Equal(night, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.DoesNotContain(h.Broker.Requests, request => request.TargetId == night || request.TargetId == level);
        Assert.DoesNotContain(h.Journal.Lines("signal"), line => line.Contains("SymbolBusy", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void OneSlotEach_ASecondLevelBreakInstanceOnTheSymbol_IsSkippedAsSymbolBusy()
    {
        BotHarness h = Data.Started(Start, Data.Bars());
        var secondJournal = new RecordingJournal();
        BotCore second = Night.Instance(h, Data.Parameters(), new MemoryStore(), secondJournal);

        h.FeedTo(Placement, h.Core, second);

        // The first instance placed the day's order; the second finds the slot of its family taken.
        Assert.Equal(Label, Assert.Single(h.Broker.GetPendingOrders()).Label);
        Assert.Equal(1, h.Count(BrokerCall.Place));
        Assert.Contains(" result=taken ", SignalLine(h, "LH-20260311"), StringComparison.Ordinal);
        string skipped = Assert.Single(secondJournal.Lines("signal"), line => line.Contains(" zone=LH-20260311 ", StringComparison.Ordinal));
        Assert.Contains(" result=skipped ", skipped, StringComparison.Ordinal);
        Assert.EndsWith(" skip=SymbolBusy kind=levelbreak level=2669.55", skipped, StringComparison.Ordinal);
        Assert.Contains(secondJournal.Lines("skip"), line => line.Contains(" zone=LH-20260311 reason=SymbolBusy measured=1.0000 limit=0.0000 ", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ recovery

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Recovery_RestartBetweenTheEntryAnd1630_PositionKeptWithItsLevelsAndClosedAtTheExit()
    {
        (BotHarness h, long position) = Filled();
        h.FeedTo(Data.Utc(2026, 3, 11, 10, 0));

        BotCore restarted = h.Start(Data.Utc(2026, 3, 11, 10, 5), Data.Parameters());

        Assert.Equal(new[] { position }, restarted.LastReport!.PositionsAdopted);
        Assert.Empty(restarted.LastReport.Strangers);
        PositionInfo kept = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(2621.55, kept.StopLoss!.Value, 9);
        Assert.Equal(2765.55, kept.TakeProfit!.Value, 9);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(0, h.Count(BrokerCall.Modify));

        h.FeedTo(ExitUtc);

        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(position, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close).TargetId);
        Assert.Equal(1, h.Journal.Count("action", "duty=level-exit "));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Recovery_RestartWhileTheOrderIsPending_OrderKeptWithStopTargetAndExpiry()
    {
        BotHarness h = Placed();
        long order = Assert.Single(h.Broker.GetPendingOrders()).Id;

        BotCore restarted = h.Start(Data.Utc(2026, 3, 10, 22, 40), Data.Parameters());

        Assert.Equal(new[] { order }, restarted.LastReport!.OrdersKept);
        Assert.Empty(restarted.LastReport.OrdersCancelled);
        PendingOrderInfo kept = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(order, kept.Id);
        Assert.Equal(2621.55, kept.StopLoss!.Value, 9);
        Assert.Equal(2765.55, kept.TakeProfit!.Value, 9);
        Assert.Equal(ExpiryUtc, kept.ExpiryUtc);
        Assert.Equal(0, h.Count(BrokerCall.Cancel));

        // The replayed signal of the day is not placed a second time.
        h.FeedTo(Data.Utc(2026, 3, 11, 12, 0));
        Assert.Equal(1, h.Count(BrokerCall.Place));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Recovery_ALevelBreakInstance_LeavesTheOtherFamiliesTradesAlone()
    {
        BotHarness h = Placed(Data.Instance(EntryMode.LevelBreak, 0.6));
        long own = Assert.Single(h.Broker.GetPendingOrders()).Id;
        long night = h.Broker.AddPosition(Data.Symbol, Side.Buy, 12.0, Night.OrderEntry, Night.OrderStop, Night.OrderTarget, Night.Label(Night.Id(Wednesday)), "comment");
        long range = h.Broker.AddOrder(Data.Symbol, Side.Buy, 24.0, 2662.3, 2638.0, 2710.0, ExpiryUtc, Night.Label(Night.RangeId(Wednesday)), "comment");

        BotCore restarted = h.Start(Data.Utc(2026, 3, 10, 22, 40), Data.Instance(EntryMode.LevelBreak, 0.6));

        // The position and the order of the other families have comments this instance cannot read: it would call them
        // strangers and cancel the order if it looked at them. It does not.
        Assert.Equal(new[] { own }, restarted.LastReport!.OrdersKept);
        Assert.Empty(restarted.LastReport.OrdersCancelled);
        Assert.Empty(restarted.LastReport.PositionsAdopted);
        Assert.Empty(restarted.LastReport.Strangers);
        Assert.Equal(new[] { own, range }, h.Broker.GetPendingOrders().Select(o => o.Id).OrderBy(id => id).ToArray());
        Assert.Equal(night, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Cancel));
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(0, h.Count(BrokerCall.Modify));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "REC-021")]
    public void Recovery_RestartOnSundayEveningAfterThePlacement_TheWeekendRuleKeepsTheMondayOrderAndTheDayHasNoSecondOne()
    {
        // The order of the Monday trading day is placed on Sunday evening: 18:15 New York, 22:15 UTC in summer time.
        // The weekend window of recovery (REC-009, owner decision of 2026-11-16) lasts until 24:00 UTC on Sunday; from
        // spec v0.24 (row CI, REC-021) the weekend close leaves alone an order created at or after 00:00 UTC of that
        // Sunday, so a start at 22:40 keeps the order. The trading day has had its one evaluation (SIG-044), so nothing
        // is placed again. Until WP48 this test pinned the cancel of the order (architecture section 10, 2026-11-30, item 8).
        var monday = new DateTime(2026, 3, 16);
        BotHarness h = Data.Started(Data.Utc(2026, 3, 15, 12, 0), Data.Bars());
        h.FeedTo(Data.Utc(2026, 3, 15, 22, 15));
        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Data.Label(Data.BuyId(monday)), order.Label);
        Assert.Equal(Data.Utc(2026, 3, 16, 16, 0), order.ExpiryUtc);

        BotCore sunday = h.Start(Data.Utc(2026, 3, 15, 22, 40), Data.Parameters());

        Assert.Equal(order.Id, Assert.Single(h.Broker.GetPendingOrders()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Cancel));
        Assert.Empty(sunday.LastReport!.CatchUp);
        Assert.Equal(new[] { order.Id }, sunday.LastReport.OrdersKept);
        Assert.Equal(new[] { "order " + order.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) }, sunday.LastReport.WeekendKept);

        h.FeedTo(Data.Utc(2026, 3, 16, 16, 0));
        Assert.Equal(1, h.Count(BrokerCall.Place));
        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(0, h.Count(BrokerCall.Cancel));

        // The same restart one bar after midnight UTC, on Monday, keeps the order.
        BotHarness other = Data.Started(Data.Utc(2026, 3, 15, 12, 0), Data.Bars());
        other.FeedTo(Data.Utc(2026, 3, 16, 0, 0));
        long kept = Assert.Single(other.Broker.GetPendingOrders()).Id;
        BotCore restarted = other.Start(Data.Utc(2026, 3, 16, 0, 5), Data.Parameters());
        Assert.Equal(new[] { kept }, restarted.LastReport!.OrdersKept);
        Assert.Equal(kept, Assert.Single(other.Broker.GetPendingOrders()).Id);
        Assert.Equal(0, other.Count(BrokerCall.Cancel));
    }
}

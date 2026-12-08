using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Signals;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;
using Night = ZoneFvg.Core.Tests.OvernightBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-035 (spec 3.11 "Five-hour exit", row BY) through <see cref="BotCore"/> and a
/// <see cref="FakeBroker"/> on the example XAUUSD of <see cref="LevelBreakBotData"/>, with the news
/// filter off and LevelStaleHours 5. Trading day Wednesday 2026-03-11 (not the Monday trading day):
/// the buy stop at 2669.85 (stop 2621.55, target 2765.55) is placed at 22:15 UTC on 2026-03-10 and
/// filled at 01:10 UTC on 2026-03-11, so the five hours end at 06:10 and the bar that closes at
/// 06:15 UTC examines it. With the falling bars the order is a sell stop at 2630.45 (stop 2678.75,
/// target 2534.45). The core reads the quote from the broker's symbol record, set per test.
/// </summary>
public class Exe035LevelStaleScenarios
{
    private static readonly DateTime Wednesday = new(2026, 3, 11);
    private static readonly DateTime Start = Data.Utc(2026, 3, 10, 12, 0);
    private static readonly DateTime Placement = Data.Utc(2026, 3, 10, 22, 15);
    private static readonly DateTime Fill = Data.Utc(2026, 3, 11, 1, 10);
    private static readonly DateTime Check = Data.Utc(2026, 3, 11, 6, 15);
    private static readonly DateTime ExitUtc = Data.Utc(2026, 3, 11, 20, 30);
    private static readonly string BuyLabel = Data.Label(Data.BuyId(Wednesday));
    private static readonly string SellLabel = Data.Label(Data.SellId(Wednesday));

    private static BotParameters Parameters(double hours = 5.0)
    {
        BotParameters parameters = Data.Parameters();
        return parameters with { LevelBreak = parameters.LevelBreak! with { LevelStaleHours = hours } };
    }

    /// <summary>The day's order placed and filled at <paramref name="fillUtc"/>; returns the harness and the position id.</summary>
    private static (BotHarness Harness, long Position) Filled(bool sell = false, DateTime? fillUtc = null, double hours = 5.0, BarSet? bars = null)
    {
        DateTime at = fillUtc ?? Fill;
        BotHarness h = Data.Started(Start, bars ?? Data.Bars(falling: sell), Parameters(hours));
        h.FeedTo(Placement);
        Assert.Equal(sell ? SellLabel : BuyLabel, Assert.Single(h.Broker.GetPendingOrders()).Label);
        h.Broker.ReportExitReasons = true;
        h.FeedTo(new DateTime(at.Year, at.Month, at.Day, at.Hour, at.Minute / 15 * 15, 0, DateTimeKind.Utc));
        h.Broker.AdvanceTo(at);
        if (sell)
        {
            h.Broker.Tick(Data.Symbol, 2630.40, 2630.70);
        }
        else
        {
            h.Broker.Tick(Data.Symbol, 2669.70, 2670.00);
        }

        h.Core.OnTradeEvent();
        PositionInfo position = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(at, position.OpenTimeUtc);
        Assert.Equal(sell ? 2630.45 : 2669.85, position.EntryPrice, 9);
        return (h, position.Id);
    }

    private static void Quote(BotHarness h, double bid, double ask)
    {
        h.Broker.SetSymbol(Night.Gold() with { Bid = bid, Ask = ask });
    }

    private static int StaleLines(BotHarness h)
    {
        return h.Journal.Count("action", "duty=level-stale ");
    }

    // ------------------------------------------------------------------ the buy

    [Fact]
    [Trait("Req", "EXE-035")]
    public void Buy_BidBelowTheEntryAtTheBarClosing0615_ClosedAtMarketWithTheJournalLine()
    {
        (BotHarness h, long position) = Filled();
        Quote(h, 2669.50, 2669.80);

        h.FeedTo(Check.AddMinutes(-15.0));
        Assert.Single(h.Broker.GetPositions());
        Assert.Equal(0, StaleLines(h));

        h.FeedTo(Check);

        Assert.Empty(h.Broker.GetPositions());
        BrokerRequest close = Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close);
        Assert.Equal(position, close.TargetId);
        Assert.Equal(Check, close.AtUtc);
        Assert.Equal(TradeExitReason.ClosedByBot, Assert.Single(h.Broker.History).ExitReason);
        string line = Assert.Single(h.Journal.Lines("action"), l => l.Contains("duty=level-stale ", StringComparison.Ordinal));
        Assert.EndsWith(" action duty=level-stale id=" + position + " outcome=Closed side=Buy entryTime=2026-03-11T01:10:00Z entry=2669.85 bid=2669.5", line, StringComparison.Ordinal);

        // Nothing more: no second close, no timed exit.
        h.FeedTo(ExitUtc.AddHours(1.0));
        Assert.Equal(1, h.Count(BrokerCall.Close));
        Assert.Equal(1, StaleLines(h));
        Assert.Equal(0, h.Journal.Count("action", "duty=level-exit "));
        ScenarioAssert.Global(h.Broker);
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(2669.85, "2669.85")]
    [InlineData(2675.00, "2675")]
    public void Buy_BidAtOrAboveTheEntry_Stays_ALaterBarBelowTheEntryDoesNotCloseIt_TheTimedExitDoes(double bid, string shown)
    {
        (BotHarness h, long position) = Filled();
        Quote(h, bid, bid + 0.30);

        h.FeedTo(Check);

        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        string line = Assert.Single(h.Journal.Lines("action"), l => l.Contains("duty=level-stale ", StringComparison.Ordinal));
        Assert.EndsWith(" outcome=Kept side=Buy entryTime=2026-03-11T01:10:00Z entry=2669.85 bid=" + shown, line, StringComparison.Ordinal);

        Quote(h, 2660.00, 2660.30);
        h.FeedTo(ExitUtc.AddMinutes(-15.0));
        PositionInfo kept = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(2621.55, kept.StopLoss!.Value, 9);
        Assert.Equal(2765.55, kept.TakeProfit!.Value, 9);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(1, StaleLines(h));

        h.FeedTo(ExitUtc);
        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(1, h.Journal.Count("action", "duty=level-exit id=" + position + " outcome=Closed "));
    }

    // ------------------------------------------------------------------ the sell

    [Fact]
    [Trait("Req", "EXE-035")]
    public void Sell_AskAboveTheEntry_ClosedAtTheBarClosing0615()
    {
        (BotHarness h, long position) = Filled(sell: true);
        Quote(h, 2630.70, 2631.00);

        h.FeedTo(Check);

        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(Check, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close && request.TargetId == position).AtUtc);
        string line = Assert.Single(h.Journal.Lines("action"), l => l.Contains("duty=level-stale ", StringComparison.Ordinal));
        Assert.EndsWith(" outcome=Closed side=Sell entryTime=2026-03-11T01:10:00Z entry=2630.45 ask=2631", line, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(2630.45)]
    [InlineData(2620.00)]
    public void Sell_AskAtOrBelowTheEntry_Stays(double ask)
    {
        (BotHarness h, long position) = Filled(sell: true);
        Quote(h, ask - 0.30, ask);

        h.FeedTo(Check);
        Quote(h, 2639.70, 2640.00);
        h.FeedTo(Check.AddHours(1.0));

        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(1, h.Journal.Count("action", "duty=level-stale id=" + position + " outcome=Kept side=Sell "));
    }

    // ------------------------------------------------------------------ the window and a gap

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(0, 6, 15)] // entry 01:15:00: examined at the bar closing 06:15
    [InlineData(1, 6, 30)] // entry 01:15:01: at the bar closing 06:30
    public void Window_EntryAt0115_ExaminedAtTheFirstBarAtOrAfterFiveHours(int second, int hour, int minute)
    {
        DateTime fill = Data.Utc(2026, 3, 11, 1, 15).AddSeconds(second);
        DateTime examined = Data.Utc(2026, 3, 11, hour, minute);
        (BotHarness h, long position) = Filled(fillUtc: fill);
        Quote(h, 2669.00, 2669.30);

        h.FeedTo(examined.AddMinutes(-15.0));
        Assert.Single(h.Broker.GetPositions());

        h.FeedTo(examined);

        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(examined, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close && request.TargetId == position).AtUtc);
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    [Trait("Req", "REC-022")]
    public void Gap_TheBarsClosing0615And0630Missing_TheBarClosing0645ExaminesNothing()
    {
        // The bars opening 06:00 and 06:15 do not exist at the broker. Entry 01:10 + 5 hours = 06:10. The bar closing
        // 06:45 is processed live and the gap is accepted (REC-022), but its window (06:30, 06:45] does not hold 06:10:
        // EXE-035 as built examines nothing (orchestrating session's answer of 2026-12-08, option (a)).
        BarSet all = Data.Bars();
        DateTime missingA = Data.Utc(2026, 3, 11, 6, 0);
        DateTime missingB = Data.Utc(2026, 3, 11, 6, 15);
        var bars = new BarSet(all.D1, all.H4, all.M15.Where(bar => bar.OpenTimeUtc != missingA && bar.OpenTimeUtc != missingB).ToList());
        (BotHarness h, long position) = Filled(bars: bars);
        Quote(h, 2669.00, 2669.30);

        h.FeedTo(Data.Utc(2026, 3, 11, 8, 0));

        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(0, StaleLines(h));
        Assert.DoesNotContain(h.Journal.Lines("bar"), line => line.Contains("event=gap", StringComparison.Ordinal));
        Assert.Equal(1, h.Journal.Count("bar", "bar event=no-bars-at-broker timeframe=M15 from=2026-03-11\\s05:45 to=2026-03-11\\s06:30"));
        Assert.Equal(BotState.Running, h.Core.State);
        Assert.False(h.Core.DataGap);
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    [Trait("Req", "REC-022")]
    public void Gap_TheBarsClosing0615And0630AtTheBrokerButNotDelivered_BlockedAndTheBarClosing0645ExaminesNothing()
    {
        // Twin of the test above with the old expectation: the broker has both bars and they never reach the bot.
        (BotHarness h, long position) = Filled();
        Quote(h, 2669.00, 2669.30);
        h.FeedTo(Data.Utc(2026, 3, 11, 6, 0));
        h.SkipTo(Data.Utc(2026, 3, 11, 6, 30));

        h.FeedTo(Data.Utc(2026, 3, 11, 8, 0));

        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(0, StaleLines(h));
        Assert.Equal(BotState.Blocked, h.Core.State);
        Assert.True(h.Core.DataGap);
        string line = Assert.Single(h.Journal.Lines("bar"), l => l.Contains("event=gap", StringComparison.Ordinal));
        Assert.EndsWith("event=gap detail=M15\\sbars\\smissing\\sbetween\\s2026-03-11\\s05:45\\sand\\s2026-03-11\\s06:30 broker=has-bars", line, StringComparison.Ordinal);
        Assert.Equal(0, h.Journal.Count("bar", "event=no-bars-at-broker"));
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    [Trait("Req", "REC-022")]
    public void Gap_TheBarsClosing0545And0600Missing_TheBarClosing0615IsExaminedAfterTheAcceptedGap()
    {
        // The bars opening 05:30 and 05:45 do not exist at the broker. Entry 01:10 + 5 hours = 06:10. The bar opening
        // 06:00 closes 06:15: the gap from 05:15 is accepted (REC-022), and its window (06:00, 06:15] holds 06:10, so the
        // position is examined at that bar exactly as without a gap; the bid 2669.00 is below the entry 2669.85: closed.
        BarSet all = Data.Bars();
        DateTime missingA = Data.Utc(2026, 3, 11, 5, 30);
        DateTime missingB = Data.Utc(2026, 3, 11, 5, 45);
        var bars = new BarSet(all.D1, all.H4, all.M15.Where(bar => bar.OpenTimeUtc != missingA && bar.OpenTimeUtc != missingB).ToList());
        (BotHarness h, long position) = Filled(bars: bars);
        Quote(h, 2669.00, 2669.30);

        h.FeedTo(Check);

        Assert.Equal(1, h.Journal.Count("bar", "bar event=no-bars-at-broker timeframe=M15 from=2026-03-11\\s05:15 to=2026-03-11\\s06:00"));
        Assert.Equal(BotState.Running, h.Core.State);
        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(Check, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close && request.TargetId == position).AtUtc);
        Assert.Equal(1, h.Journal.Count("action", "duty=level-stale id=" + position + " outcome=Closed side=Buy "));
    }

    // ------------------------------------------------------------------ replay and restart

    [Fact]
    [Trait("Req", "EXE-035")]
    public void Restart_TheBarClosing0615IsReplayed_ExaminesNothing_StopTargetAndTimedExitKept()
    {
        (BotHarness h, long position) = Filled();
        Quote(h, 2669.00, 2669.30);
        h.FeedTo(Check.AddMinutes(-15.0));

        // The bot was not running when the bar closing 06:15 closed; at the restart recovery replays it.
        h.SkipTo(Check);
        BotCore restarted = h.Start(Check.AddMinutes(5.0), Parameters());

        Assert.Equal(new[] { position }, restarted.LastReport!.PositionsAdopted);
        h.FeedTo(ExitUtc.AddMinutes(-15.0));
        PositionInfo kept = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(2621.55, kept.StopLoss!.Value, 9);
        Assert.Equal(2765.55, kept.TakeProfit!.Value, 9);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(0, h.Count(BrokerCall.Modify));
        Assert.Equal(0, StaleLines(h));

        h.FeedTo(ExitUtc);
        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(1, h.Journal.Count("action", "duty=level-exit id=" + position + " outcome=Closed "));
    }

    // ------------------------------------------------------------------ the quote and a failed close

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(0.0, "0")]
    [InlineData(-1.0, "-1")]
    [InlineData(double.NaN, "NA")]
    public void Quote_NotUsable_NothingClosed_JournalLine(double bid, string shown)
    {
        (BotHarness h, long position) = Filled();
        Quote(h, bid, 2669.30);

        h.FeedTo(Check.AddHours(1.0));

        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        string line = Assert.Single(h.Journal.Lines("action"), l => l.Contains("duty=level-stale ", StringComparison.Ordinal));
        Assert.EndsWith(" outcome=PriceUnusable side=Buy entryTime=2026-03-11T01:10:00Z entry=2669.85 bid=" + shown, line, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    public void CloseRefused_JournalledAndAlertedAsAFailedClose_NotTriedAgain_TheTimedExitStillCloses()
    {
        (BotHarness h, long position) = Filled();
        Quote(h, 2669.00, 2669.30);
        h.FeedTo(Check.AddMinutes(-15.0));
        h.Broker.Script(BrokerCall.Close, BrokerFault.Rejected, "MarketClosed");

        h.FeedTo(Check);

        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(1, h.Journal.Count("action", "duty=level-stale id=" + position + " outcome=CloseFailed side=Buy "));
        Assert.Contains(h.Journal.Lines("alert"), line => line.Contains("CloseFailed:\\sposition\\s" + position + "\\s(level\\sstale)\\sclose\\sRejected\\sMarketClosed", StringComparison.Ordinal));

        h.FeedTo(ExitUtc.AddMinutes(-15.0));
        Assert.Equal(1, h.Count(BrokerCall.Close));
        Assert.Equal(1, StaleLines(h));
        PositionInfo kept = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(2621.55, kept.StopLoss!.Value, 9);
        Assert.Equal(2765.55, kept.TakeProfit!.Value, 9);

        h.FeedTo(ExitUtc);
        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(1, h.Journal.Count("action", "duty=level-exit id=" + position + " outcome=Closed "));
    }

    // ------------------------------------------------------------------ off, and the other families

    [Fact]
    [Trait("Req", "EXE-035")]
    public void Off_LevelStaleHoursZero_NothingExamined()
    {
        (BotHarness h, long position) = Filled(hours: 0.0);
        Quote(h, 2669.00, 2669.30);

        h.FeedTo(ExitUtc.AddMinutes(-15.0));

        Assert.Equal(position, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(0, StaleLines(h));
        Assert.Contains(" hash=" + Data.Hash + " ", Assert.Single(h.Journal.Lines("start")), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    public void OtherFamilies_ASessionRangeAndAnOvernightPositionAreNeverClosedByTheRule()
    {
        (BotHarness h, long position) = Filled();
        h.Broker.AdvanceTo(Fill.AddMinutes(1.0));
        long range = h.Broker.AddPosition(Data.Symbol, Side.Buy, 10.0, 2669.85, 2638.0, 2710.0, Night.Label(Night.RangeId(Wednesday)), "comment");
        long night = h.Broker.AddPosition(Data.Symbol, Side.Buy, 12.0, 2669.85, 2610.39, 2850.39, Night.Label(Night.Id(Wednesday)), "comment");
        h.Broker.AdvanceTo(Fill.AddMinutes(5.0));
        long range2 = h.Broker.AddPosition(Data.Symbol, Side.Sell, 10.0, 2600.0, 2700.0, 2500.0, Night.Label("RL-20260311"), "comment");
        Quote(h, 2669.00, 2669.30);

        h.FeedTo(Check.AddHours(1.0));

        Assert.Equal(new[] { range, night, range2 }, h.Broker.GetPositions().Select(p => p.Id).OrderBy(id => id).ToArray());
        Assert.Equal(position, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close).TargetId);
        Assert.Equal(1, StaleLines(h));
        Assert.Equal(0, h.Journal.Count("action", "id=" + range + " "));
        Assert.Equal(0, h.Journal.Count("action", "id=" + night + " "));
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(EntryMode.SessionRange)]
    [InlineData(EntryMode.Overnight)]
    public void OtherInstances_DoNotRunTheRule_ALevelBreakPositionIsLeftAlone(EntryMode mode)
    {
        BotHarness h = Night.Harness(Start, Night.Bars(Wednesday));
        h.Start(Start, Data.Instance(mode, mode == EntryMode.Overnight ? 0.5 : 0.6));
        h.FeedTo(Data.Utc(2026, 3, 11, 1, 0));
        h.Broker.AdvanceTo(Fill);
        long level = h.Broker.AddPosition(Data.Symbol, Side.Buy, 12.0, 2669.85, 2621.55, 2765.55, BuyLabel, "comment");
        Quote(h, 2660.00, 2660.30);

        h.FeedTo(Data.Utc(2026, 3, 11, 6, 30));

        Assert.Equal(level, Assert.Single(h.Broker.GetPositions(), p => p.Label == BuyLabel).Id);
        Assert.DoesNotContain(h.Broker.Requests, request => request.TargetId == level);
        Assert.Equal(0, StaleLines(h));
    }
}

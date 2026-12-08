using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Recovery;
using Level = ZoneFvg.Core.Tests.LevelBreakBotData;
using Night = ZoneFvg.Core.Tests.OvernightBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// REC-022 (spec v0.25 row CL) through <see cref="BotCore"/>, <see cref="BotHarness"/> and
/// <see cref="FakeBroker"/>: a live gap that the broker's series confirms is accepted at once.
/// </summary>
/// <remarks>
/// <para><b>Gold (the owner's case).</b> Bars of <see cref="GoldBreakData"/>. US winter time
/// (New York = UTC - 5): gold has no bar from 17:00 to 18:00 New York, so no M15 bar opens from
/// 22:00 to 22:45 UTC; the bar processed last opens 21:45, the arriving bar opens 23:00 and closes
/// 23:15 UTC = 18:15 New York, the evaluation bar of Overnight (NightEntryNy) and of LevelBreak
/// (LevelStartNy). US summer time (UTC - 4): no bar from 21:00 to 21:45 UTC; from 20:45 to 22:00,
/// placement at 22:15 UTC. The early close of Thanksgiving, Thursday 2026-11-26 (winter time): no
/// bar from 19:30 to 22:45 UTC; from 19:15 to 23:00, placement at 23:15 UTC for trading day
/// Friday 2026-11-27.</para>
/// <para><b>USDJPY (the boundaries).</b> Bars of <see cref="RecoveryData"/>: continuous M15 bars,
/// zone activation Wednesday 2026-03-04 08:00. The core starts at 05:00 and is fed up to 06:00,
/// so the bar processed last opens 05:45. The arriving bar opens 06:15 (closes 06:30); the bar
/// opening 06:00 is the one missing between them (exactly one bar length: a gap).</para>
/// </remarks>
public class Rec022LiveGapScenarios
{
    private static readonly DateTime A = RecoveryData.Activation;
    private static readonly DateTime Five = A.AddHours(-3.0);
    private static readonly DateTime Six = A.AddHours(-2.0);

    private static DateTime Utc(int year, int month, int day, int hour, int minute)
    {
        return GoldBreakData.Utc(year, month, day, hour, minute);
    }

    private static string Accepted(string timeFrame, string from, string to)
    {
        return "bar event=no-bars-at-broker timeframe=" + timeFrame + " from=" + from.Replace(" ", "\\s", StringComparison.Ordinal) + " to=" + to.Replace(" ", "\\s", StringComparison.Ordinal);
    }

    private const string GapDetail0615 = "event=gap detail=M15\\sbars\\smissing\\sbetween\\s2026-03-04\\s05:45\\sand\\s2026-03-04\\s06:15";

    // ------------------------------------------------------------------ gold: Overnight and LevelBreak at the daily break

    public static TheoryData<EntryMode, DateTime, DateTime, DateTime, DateTime, string, string> GoldEvenings => new()
    {
        // Winter: Monday 2026-12-07, no bar 22:00-22:45 UTC; trading day 2026-12-08; placement 23:15 UTC.
        { EntryMode.Overnight, new DateTime(2026, 12, 8), Utc(2026, 12, 7, 22, 0), Utc(2026, 12, 7, 22, 45), Utc(2026, 12, 7, 23, 15), "2026-12-07 21:45", "2026-12-07 23:00" },
        { EntryMode.LevelBreak, new DateTime(2026, 12, 8), Utc(2026, 12, 7, 22, 0), Utc(2026, 12, 7, 22, 45), Utc(2026, 12, 7, 23, 15), "2026-12-07 21:45", "2026-12-07 23:00" },

        // Summer: Monday 2026-07-06, no bar 21:00-21:45 UTC; trading day 2026-07-07; placement 22:15 UTC.
        { EntryMode.Overnight, new DateTime(2026, 7, 7), Utc(2026, 7, 6, 21, 0), Utc(2026, 7, 6, 21, 45), Utc(2026, 7, 6, 22, 15), "2026-07-06 20:45", "2026-07-06 22:00" },
        { EntryMode.LevelBreak, new DateTime(2026, 7, 7), Utc(2026, 7, 6, 21, 0), Utc(2026, 7, 6, 21, 45), Utc(2026, 7, 6, 22, 15), "2026-07-06 20:45", "2026-07-06 22:00" },

        // Early close: Thursday 2026-11-26, no bar 19:30-22:45 UTC; trading day Friday 2026-11-27; placement 23:15 UTC.
        { EntryMode.Overnight, new DateTime(2026, 11, 27), Utc(2026, 11, 26, 19, 30), Utc(2026, 11, 26, 22, 45), Utc(2026, 11, 26, 23, 15), "2026-11-26 19:15", "2026-11-26 23:00" },
    };

    [Theory]
    [Trait("Req", "REC-022")]
    [MemberData(nameof(GoldEvenings))]
    public void Gold_FirstBarAfterTheDailyBreak_AcceptedRunningAndTheOrderIsPlaced(
        EntryMode mode, DateTime tradingDate, DateTime firstMissing, DateTime lastMissing, DateTime placement, string from, string to)
    {
        // Started at 12:00 UTC on the evening's day; every bar up to the placement is fed bar by bar.
        DateTime start = new DateTime(firstMissing.Year, firstMissing.Month, firstMissing.Day, 12, 0, 0, DateTimeKind.Utc);
        BotHarness h = Night.Harness(start, GoldBreakData.Bars(tradingDate, (firstMissing, lastMissing)));
        var history = new CountingBarHistory(h.History);
        BotParameters parameters = mode == EntryMode.Overnight ? Night.Parameters() : Level.Parameters();
        BotCore core = h.Start(start, parameters, history);
        RecoveryReport startReport = core.LastReport!;
        Assert.Equal(BotState.Running, core.State);

        h.FeedTo(placement);

        Assert.Equal(BotState.Running, core.State);
        Assert.False(core.DataGap);
        Assert.Equal(0, h.Alerts(AlertKind.DataGap));
        Assert.Same(startReport, core.LastReport);
        Assert.Equal(0, h.Journal.Count("bar", "event=gap"));
        Assert.Equal(1, h.Journal.Count("bar", Accepted("M15", from, to)));
        Assert.Equal(1, history.GapReads);
        Assert.Contains((TimeFrame.M15, BrokerGapCheck.BarsRead), history.Reads);
        Assert.Empty(history.MoreRequests);

        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Side.Buy, order.Side);
        BrokerRequest request = Assert.Single(h.Broker.Requests);
        Assert.Equal(placement, request.AtUtc);
        if (mode == EntryMode.Overnight)
        {
            Assert.Equal(Night.Label(Night.Id(tradingDate)), order.Label);
            Assert.Equal(Night.OrderEntry, order.EntryPrice, 9);
            Assert.Equal(Night.OrderStop, order.StopLoss!.Value, 9);
            Assert.Equal(Night.OrderTarget, order.TakeProfit!.Value, 9);
            Assert.Equal(placement.AddHours(1.0), order.ExpiryUtc);
        }
        else
        {
            Assert.Equal(Level.Label(Level.BuyId(tradingDate)), order.Label);
            Assert.Equal(2669.85, order.EntryPrice, 9);
            Assert.Equal(2621.55, order.StopLoss!.Value, 9);
            Assert.Equal(2765.55, order.TakeProfit!.Value, 9);
        }

        ScenarioAssert.Global(h.Broker);
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void Gold_TheBreakBarsExistAtTheBrokerButDidNotArrive_BlockedHasBarsAndTheOvernightOrderIsNotPlaced()
    {
        // The broker has every bar of the evening; the bars opening 22:00 to 22:45 UTC never reach the bot.
        DateTime start = Utc(2026, 12, 7, 12, 0);
        BotHarness h = Night.Harness(start, GoldBreakData.Bars(new DateTime(2026, 12, 8)));
        BotCore core = h.Start(start, Night.Parameters());
        h.FeedTo(Utc(2026, 12, 7, 22, 0));
        h.SkipTo(Utc(2026, 12, 7, 23, 0));

        h.FeedTo(Utc(2026, 12, 7, 23, 15));

        Assert.Equal(BotState.Blocked, core.State);
        Assert.True(core.DataGap);
        Assert.Equal(1, h.Alerts(AlertKind.DataGap));
        string line = Assert.Single(h.Journal.Lines("bar"), l => l.Contains("event=gap", StringComparison.Ordinal));
        Assert.EndsWith("event=gap detail=M15\\sbars\\smissing\\sbetween\\s2026-12-07\\s21:45\\sand\\s2026-12-07\\s23:00 broker=has-bars", line, StringComparison.Ordinal);
        Assert.Equal(0, h.Journal.Count("bar", "event=no-bars-at-broker"));
        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Equal(0, h.Count(BrokerCall.Place));
        Assert.Equal(1, h.Journal.Count("skip", "zone=" + Night.Id(new DateTime(2026, 12, 8)) + " reason=BotNotRunning"));
    }

    // ------------------------------------------------------------------ USDJPY: the boundaries and every value of broker=

    [Theory]
    [Trait("Req", "REC-022")]
    [InlineData(0)] // now 06:30: list 05:00..05:45, 06:15 (exactly one bar missing between the two): accepted
    [InlineData(90)] // now 08:00: list 05:45 (8th newest), 06:15 (7th), 06:30..07:45: accepted
    public void Boundary_BrokerHasNoBarBetween_AcceptedRunningAndTheBarIsProcessed(int laterMinutes)
    {
        var h = new BotHarness(broker: BotHarness.NewBroker(Five));
        h.History.Missing.Add(Six);
        BotCore core = h.Start(Five);
        h.FeedTo(Six);
        Bar arriving = h.Bars.M15.Single(bar => bar.OpenTimeUtc == Six.AddMinutes(15.0));
        h.Broker.AdvanceTo(Six.AddMinutes(30.0 + laterMinutes));

        core.OnBarClosed(TimeFrame.M15, arriving);

        Assert.Equal(BotState.Running, core.State);
        Assert.False(core.DataGap);
        Assert.Equal(0, h.Alerts(AlertKind.DataGap));
        Assert.Equal(1, h.Journal.Count("bar", Accepted("M15", "2026-03-04 05:45", "2026-03-04 06:15")));
        Assert.Equal(0, h.Journal.Count("bar", "event=gap"));

        // The arriving bar was processed: fed again, it is ignored as the same bar (REC-023).
        core.OnBarClosed(TimeFrame.M15, arriving);
        Assert.Equal(1, h.Journal.Count("bar", "event=ignored timeframe=M15 open=2026-03-04\\s06:15 reason=already\\sprocessed same=yes"));
    }

    [Theory]
    [Trait("Req", "REC-022")]
    [InlineData(105, "earlier-bar-missing")] // now 08:15: list 06:15 (8th newest)..08:00; 05:45 is older than the list
    [InlineData(120, "bar-not-found")] // now 08:30: list 06:30..08:15; the arriving bar is older than the list
    public void Boundary_ListEndsBeforeOneOfTheTwoBars_BlockedWithTheReason(int laterMinutes, string reason)
    {
        var h = new BotHarness(broker: BotHarness.NewBroker(Five));
        h.History.Missing.Add(Six);
        BotCore core = h.Start(Five);
        h.FeedTo(Six);
        Bar arriving = h.Bars.M15.Single(bar => bar.OpenTimeUtc == Six.AddMinutes(15.0));
        h.Broker.AdvanceTo(Six.AddMinutes(30.0 + laterMinutes));

        core.OnBarClosed(TimeFrame.M15, arriving);

        AssertBlocked(h, core, reason);
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void HasBars_TheMissedBarIsAtTheBroker_BlockedOneAlertAndRecoveryReplaysAsBefore()
    {
        // The bar opening 06:00 is in the broker's history and never reaches the bot.
        var h = new BotHarness(broker: BotHarness.NewBroker(Five));
        BotCore core = h.Start(Five);
        h.FeedTo(Six);
        h.SkipTo(Six.AddMinutes(15.0));

        h.FeedTo(Six.AddMinutes(30.0));

        AssertBlocked(h, core, "has-bars");
        h.Timer(Six.AddMinutes(31.0));
        Assert.Equal(BotState.Running, core.State);
        Assert.False(core.DataGap);
        Assert.Empty(core.LastReport!.AcceptedGaps);
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void EarlierBarMissing_TheBarProcessedLastIsNotInTheBrokersSeries_Blocked()
    {
        // The bot processed the bar opening 05:45; the broker's series holds neither it nor the bar opening 06:00.
        var h = new BotHarness(broker: BotHarness.NewBroker(Five));
        BotCore core = h.Start(Five);
        h.FeedTo(Six);
        h.History.Missing.Add(Six.AddMinutes(-15.0));
        h.History.Missing.Add(Six);
        h.SkipTo(Six.AddMinutes(15.0));

        h.FeedTo(Six.AddMinutes(30.0));

        AssertBlocked(h, core, "earlier-bar-missing");
    }

    public static TheoryData<int, string> UnreadableCases => new()
    {
        { 0, "error source=gap-check error=InvalidOperationException:\\shistory\\sunavailable" },
        { 1, "error source=gap-check error=NullReferenceException:\\sadapter\\sfailed" },
        { 2, "error source=gap-check error=InvalidOperationException:\\sThe\\sM15\\sbar\\shistory\\sgave\\sno\\slist" },
        { 3, "error source=gap-check error=InvalidOperationException:\\sThe\\sM15\\sbar\\shistory\\sgave\\sa\\slist\\swith\\sa\\smissing\\sentry" },
    };

    [Theory]
    [Trait("Req", "REC-022")]
    [MemberData(nameof(UnreadableCases))]
    public void Unreadable_ReadThrowsOrGivesABrokenList_BlockedOneErrorLineAndTheBarIsStillFed(int fault, string errorLine)
    {
        // The broker has no bar opening 06:00, but its answer cannot be read: not confirmed.
        var h = new BotHarness(broker: BotHarness.NewBroker(Five));
        h.History.Missing.Add(Six);
        var history = new CountingBarHistory(h.History);
        BotCore core = h.Start(Five, null, history);
        h.FeedTo(Six);
        h.SkipTo(Six.AddMinutes(15.0));
        switch (fault)
        {
            case 0:
                history.GapReadFault = new InvalidOperationException("history unavailable");
                break;
            case 1:
                history.GapReadFault = new NullReferenceException("adapter failed");
                break;
            case 2:
                history.GapReadAnswer = _ => null;
                break;
            default:
                history.GapReadAnswer = bars => bars.Concat(new Bar[] { null! }).ToList();
                break;
        }

        h.FeedTo(Six.AddMinutes(30.0));

        AssertBlocked(h, core, "unreadable");
        Assert.Equal(1, history.GapReads);
        Assert.Equal(1, h.Journal.Count("error", "source=gap-check "));
        Assert.Equal(1, h.Journal.Count("error", errorLine));
        Assert.Equal(0, h.Journal.Count("error", "source=OnBarClosed"));

        // The error line comes before the gap line.
        int error = h.Journal.Entries.FindIndex(entry => entry.Category == "error");
        int gap = h.Journal.Entries.FindIndex(entry => entry.Line.Contains(" bar event=gap ", StringComparison.Ordinal));
        Assert.True(error >= 0 && error < gap);

        // The bar was still fed: fed again, it is ignored as the same bar (REC-023).
        Bar arriving = h.Bars.M15.Single(bar => bar.OpenTimeUtc == Six.AddMinutes(15.0));
        core.OnBarClosed(TimeFrame.M15, arriving);
        Assert.Equal(1, h.Journal.Count("bar", "event=ignored timeframe=M15 open=2026-03-04\\s06:15 reason=already\\sprocessed same=yes"));
    }

    // ------------------------------------------------------------------ H4 and D1

    [Fact]
    [Trait("Req", "REC-022")]
    public void H4_GapConfirmedByTheBroker_Accepted()
    {
        // No H4 bar opens 12:00 (none at the broker either). The H4 bar opening 08:00 closes 12:00, the next one opens 16:00 and closes 20:00.
        BarSet all = RecoveryData.Bars();
        var bars = new BarSet(all.D1, all.H4.Where(bar => bar.OpenTimeUtc != A.AddHours(4.0)).ToList(), all.M15);
        var h = new BotHarness(bars);
        BotCore core = h.Start(A);

        h.FeedTo(A.AddHours(12.0));

        Assert.False(core.DataGap);
        Assert.Equal(0, h.Alerts(AlertKind.DataGap));
        Assert.Equal(0, h.Journal.Count("bar", "event=gap"));
        Assert.Equal(1, h.Journal.Count("bar", Accepted("H4", "2026-03-04 08:00", "2026-03-04 16:00")));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void D1_GapConfirmedByTheBroker_Accepted()
    {
        // D1 bars open at 08:00 UTC. No D1 bar opens Thursday 2026-03-05 08:00; the bar opening Friday 08:00 closes Saturday 08:00.
        BarSet all = RecoveryData.Bars();
        var bars = new BarSet(all.D1.Where(bar => bar.OpenTimeUtc != A.AddDays(1.0)).ToList(), all.H4, all.M15);
        var h = new BotHarness(bars);
        BotCore core = h.Start(A);

        h.FeedTo(A.AddDays(3.0));

        Assert.False(core.DataGap);
        Assert.Equal(0, h.Alerts(AlertKind.DataGap));
        Assert.Equal(0, h.Journal.Count("bar", "event=gap"));
        Assert.Equal(1, h.Journal.Count("bar", Accepted("D1", "2026-03-04 08:00", "2026-03-06 08:00")));
    }

    // ------------------------------------------------------------------ closed time: no line, no read

    [Fact]
    [Trait("Req", "REC-022")]
    public void ClosedTime_TheWeekendExplainsTheGap_NoLineAndNoHistoryRead()
    {
        // No M15 bar from Friday 2026-03-06 20:00 (FridayCloseUtc) to Sunday 23:45; the next opens Monday 00:00.
        DateTime friday = new(2026, 3, 6, 20, 0, 0, DateTimeKind.Utc);
        BarSet all = RecoveryData.Bars();
        var bars = new BarSet(all.D1, all.H4, all.M15.Where(bar => bar.OpenTimeUtc < friday || bar.OpenTimeUtc >= friday.AddHours(52.0)).ToList());
        DateTime start = friday.AddHours(-8.0);
        var h = new BotHarness(bars, BotHarness.NewBroker(start));
        var history = new CountingBarHistory(h.History);
        BotCore core = h.Start(start, RecoveryData.Parameters(newsEnabled: false), history);
        int reads = history.Reads.Count;

        h.FeedTo(friday.AddHours(52.5));

        Assert.Equal(reads, history.Reads.Count);
        Assert.False(core.DataGap);
        Assert.Empty(h.Journal.Lines("bar"));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void ClosedTime_AHolidayExplainsTheGap_NoLineAndNoHistoryRead()
    {
        // 4 March is declared a holiday: m1 and m2 are missing live (the broker has them) without a gap.
        var h = new BotHarness();
        var history = new CountingBarHistory(h.History);
        BotCore core = h.Start(A, RecoveryData.Parameters() with { MarketHolidays = "03-04" }, history);
        h.FeedTo(A.AddMinutes(15.0));
        int reads = history.Reads.Count;
        Bar m3 = h.Bars.M15.Single(bar => bar.OpenTimeUtc == A.AddMinutes(45.0));
        h.Broker.AdvanceTo(A.AddMinutes(60.0));

        core.OnBarClosed(TimeFrame.M15, m3);

        Assert.Equal(reads, history.Reads.Count);
        Assert.False(core.DataGap);
        Assert.Empty(h.Journal.Lines("bar"));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void ClosedTime_AReportedSessionExplainsTheBreak_NoLineAndNoHistoryRead()
    {
        // The gold symbol of GoldData reports its sessions (daily break 21:00 to 22:00 UTC); its bars have no bar in the break.
        var h = new BotHarness(GoldData.Bars(), GoldData.Broker(GoldData.Start));
        var history = new CountingBarHistory(h.History);
        BotCore core = h.Start(GoldData.Start, GoldData.Parameters(), history);
        int reads = history.Reads.Count;

        h.FeedTo(GoldData.Start.AddDays(2.0));

        Assert.Equal(reads, history.Reads.Count);
        Assert.False(core.DataGap);
        Assert.Equal(0, h.Journal.Count("bar", "event="));
    }

    // ------------------------------------------------------------------ nothing left behind

    [Fact]
    [Trait("Req", "REC-022")]
    public void AfterAnAcceptedGap_AMissedBarTheBrokerHas_StillBlocks()
    {
        // 06:00 is not at the broker (accepted at 06:15); 06:30 is at the broker and never reaches the bot.
        var h = new BotHarness(broker: BotHarness.NewBroker(Five));
        h.History.Missing.Add(Six);
        BotCore core = h.Start(Five);
        h.FeedTo(Six);
        h.SkipTo(Six.AddMinutes(15.0));
        h.FeedTo(Six.AddMinutes(30.0));
        Assert.Equal(BotState.Running, core.State);
        Assert.Equal(1, h.Journal.Count("bar", Accepted("M15", "2026-03-04 05:45", "2026-03-04 06:15")));

        h.SkipTo(Six.AddMinutes(45.0));
        h.FeedTo(Six.AddMinutes(60.0));

        Assert.Equal(BotState.Blocked, core.State);
        Assert.True(core.DataGap);
        Assert.Equal(1, h.Alerts(AlertKind.DataGap));
        string line = Assert.Single(h.Journal.Lines("bar"), l => l.Contains("event=gap", StringComparison.Ordinal));
        Assert.EndsWith("event=gap detail=M15\\sbars\\smissing\\sbetween\\s2026-03-04\\s06:15\\sand\\s2026-03-04\\s06:45 broker=has-bars", line, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void WhileADataGapBlocks_AnAcceptedGap_DoesNotLiftTheBlock()
    {
        // 06:00 is at the broker and never arrives (Blocked at 06:15); 06:45 is not at the broker (accepted at 07:00).
        var h = new BotHarness(broker: BotHarness.NewBroker(Five));
        BotCore core = h.Start(Five);
        h.FeedTo(Six);
        h.SkipTo(Six.AddMinutes(15.0));
        h.FeedTo(Six.AddMinutes(45.0));
        Assert.Equal(BotState.Blocked, core.State);
        h.History.Missing.Add(Six.AddMinutes(45.0));
        h.SkipTo(Six.AddMinutes(60.0));

        h.FeedTo(Six.AddMinutes(75.0));

        Assert.Equal(1, h.Journal.Count("bar", Accepted("M15", "2026-03-04 06:30", "2026-03-04 07:00")));
        Assert.Equal(BotState.Blocked, core.State);
        Assert.True(core.DataGap);
        Assert.Equal(1, h.Alerts(AlertKind.DataGap));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void LiveAndRestarted_TheGapAcceptedLiveAndByRecovery_SameZonesBiasAndBrokerRequests()
    {
        // The M15 bar opening 06:00 does not exist at all. The live bot runs from 00:00 and accepts the gap at 06:15;
        // the restarted bot starts at 08:00 and its recovery accepts the same gap. Both then place the reference order at 08:45.
        BarSet all = RecoveryData.Bars();
        var bars = new BarSet(all.D1, all.H4, all.M15.Where(bar => bar.OpenTimeUtc != Six).ToList());
        var live = new BotHarness(bars, BotHarness.NewBroker(A.AddHours(-8.0)));
        live.Start(A.AddHours(-8.0));
        live.FeedTo(A);
        var restarted = new BotHarness(bars);
        restarted.Start(A);

        Assert.Equal(1, live.Journal.Count("bar", Accepted("M15", "2026-03-04 05:45", "2026-03-04 06:15")));
        Assert.Equal(BotState.Running, live.Core.State);
        Assert.Equal(live.Core.Zones, restarted.Core.Zones);
        Assert.Equal(live.Core.Bias, restarted.Core.Bias);
        Assert.NotEmpty(restarted.Core.Zones);

        live.FeedTo(A.AddHours(2.0));
        restarted.FeedTo(A.AddHours(2.0));

        BrokerRequest expected = Assert.Single(live.Broker.Requests);
        BrokerRequest actual = Assert.Single(restarted.Broker.Requests);
        Assert.Equal(expected, actual);
        Assert.Equal(live.Core.Zones, restarted.Core.Zones);
        Assert.Equal(live.Core.Bias, restarted.Core.Bias);
    }

    private static void AssertBlocked(BotHarness h, BotCore core, string reason)
    {
        Assert.Equal(BotState.Blocked, core.State);
        Assert.True(core.DataGap);
        Assert.Equal(1, h.Alerts(AlertKind.DataGap));
        string line = Assert.Single(h.Journal.Lines("bar"), l => l.Contains("event=gap", StringComparison.Ordinal));
        Assert.EndsWith(GapDetail0615 + " broker=" + reason, line, StringComparison.Ordinal);
        Assert.Equal(0, h.Journal.Count("bar", "event=no-bars-at-broker"));
    }
}

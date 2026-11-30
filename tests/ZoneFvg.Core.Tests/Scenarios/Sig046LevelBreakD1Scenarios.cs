using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;
using Night = ZoneFvg.Core.Tests.OvernightBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-046 through <see cref="BotCore"/> and a <see cref="FakeBroker"/> on the example XAUUSD of
/// <see cref="LevelBreakBotData"/> (D1 bars at 00:00 UTC every day; New York summer time from
/// 8 March 2026, so the evaluation bar of a trading day closes at 22:15 UTC on the evening before).
/// (a) The live journal line of a D1 series that is behind at the evaluation, written once for the
/// trading day (orchestrating session's answer of 2026-11-30 on WP48), and no line when the series
/// is fresh. (b) In LevelBreak mode recovery treats the D1 series as stale after one bar length of
/// open-market time since the close of its last bar, as in Breakout mode (REC-003, REC-018).
/// </summary>
public class Sig046LevelBreakD1Scenarios
{
    private static readonly DateTime Start = Data.Utc(2026, 3, 9, 12, 0);

    // The bars of LevelBreakBotData without the D1 bar that opens on 9 March 2026: the broker never delivers it.
    private static BarSet WithoutTheBarOf9March()
    {
        BarSet bars = Data.Bars();
        return new BarSet(bars.D1.Where(bar => bar.OpenTimeUtc != Data.Utc(2026, 3, 9, 0, 0)).ToList(), bars.H4, bars.M15);
    }

    [Fact]
    [Trait("Req", "SIG-046")]
    public void Live_TheD1BarOf9MarchNeverArrives_NoOrderFor11March_OneJournalLine()
    {
        // Started on 9 March at 12:00: the last closed D1 bar opened on 8 March and closed 12 hours earlier, so recovery
        // passes. The trading day of 10 March is evaluated on 9 March at 22:15 (c = 9 March 00:00 = q): its order is placed
        // and ends at 12:00 New York, 16:00 UTC on 10 March. The trading day of 11 March is evaluated on 10 March at 22:15:
        // the bar of 9 March should have closed at 10 March 00:00 but is missing, c = 9 March 00:00, q = 10 March 00:00,
        // and the M15 bar of 9 March 00:00 opens in between.
        BotHarness h = Data.Started(Start, WithoutTheBarOf9March());

        h.FeedTo(Data.Utc(2026, 3, 9, 22, 15));
        Assert.Equal(Data.Label(Data.BuyId(new DateTime(2026, 3, 10))), Assert.Single(h.Broker.GetPendingOrders()).Label);
        Assert.Empty(h.Journal.Lines("level"));

        h.FeedTo(Data.Utc(2026, 3, 10, 23, 45));

        Assert.Equal(1, h.Count(BrokerCall.Place));
        Assert.Empty(h.Broker.GetPendingOrders());
        string line = Assert.Single(h.Journal.Lines("level"));
        Assert.Contains("event=d1-behind trading-day=2026-03-11 d1-close=2026-03-09\\s00:00 m15-open=2026-03-09\\s00:00", line, StringComparison.Ordinal);
        Assert.DoesNotContain(h.Journal.Lines("signal"), text => text.Contains(" zone=" + Data.BuyId(new DateTime(2026, 3, 11)) + " ", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Req", "SIG-046")]
    public void Live_CompleteSeries_BothOrdersPlaced_NoJournalLine()
    {
        BotHarness h = Data.Started(Start, Data.Bars());

        h.FeedTo(Data.Utc(2026, 3, 10, 22, 15));

        Assert.Equal(2, h.Count(BrokerCall.Place));
        Assert.Equal(Data.Label(Data.BuyId(new DateTime(2026, 3, 11))), Assert.Single(h.Broker.GetPendingOrders()).Label);
        Assert.Empty(h.Journal.Lines("level"));
    }

    [Fact]
    [Trait("Req", "SIG-046")]
    public void Recovery_LevelBreakMode_D1LacksTheBarThatClosedLast_StaysRecovering_OvernightModePasses()
    {
        // On 10 March at 06:00 the last closed D1 bar is the one of 9 March (closed at 10 March 00:00). Without it the last
        // bar closed at 9 March 00:00, 30 hours of open-market time earlier: more than one bar length (24 hours), less
        // than two.
        DateTime start = Data.Utc(2026, 3, 10, 6, 0);
        BotHarness level = Night.Harness(start, Data.Bars());
        level.History.Missing.Add(Data.Utc(2026, 3, 9, 0, 0));

        BotCore core = level.Start(start, Data.Parameters());

        Assert.Equal(BotState.Recovering, core.State);
        Assert.False(core.LastReport!.DataComplete);
        Assert.Equal(new[] { "D1: last bar closed 2026-03-09 00:00, not recent at 2026-03-10 06:00" }, core.LastReport.DataProblems);
        Assert.Empty(level.Broker.Requests);

        BotHarness night = Night.Harness(start, Data.Bars());
        night.History.Missing.Add(Data.Utc(2026, 3, 9, 0, 0));

        BotCore other = night.Start(start, Night.Parameters(EntryMode.Overnight, 0.6));

        Assert.True(other.LastReport!.DataComplete);
        Assert.Empty(other.LastReport.DataProblems);
    }
}

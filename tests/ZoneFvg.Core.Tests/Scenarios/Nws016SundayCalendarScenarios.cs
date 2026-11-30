using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Execution.Ports;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;
using Doc = ZoneFvg.Core.Tests.ForexFactoryDocument;
using Night = ZoneFvg.Core.Tests.OvernightBotData;
using Week = ZoneFvg.Core.Tests.LevelBreakWeekData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// NWS-016 with EXE-036 (spec 6.2 and 3.11, rows CG and CH of v0.24): the LevelBreak order of the
/// Monday trading day through <see cref="BotCore"/> and a <see cref="FakeBroker"/>, news filter
/// on, live (not a backtest), on the example XAUUSD and the bars of <see cref="LevelBreakWeekData"/>.
/// The calendar is the live Forex Factory feed of the harness, answered by a
/// <see cref="FakeTransport"/> with the export of the new week. Every instant was worked out by hand.
/// </summary>
/// <remarks>
/// <para>Winter (New York UTC-5): the instance starts on Sunday 2026-11-15 at 12:00 UTC and
/// downloads the export of the new week. It holds a red USD event on Wednesday 2026-11-18 14:00
/// New York = 19:00 UTC, an event of the next news week (2026-11-16 00:00 to 2026-11-23 00:00
/// UTC), so it is accepted on the Sunday and covers from 2026-11-15 00:00 to 2026-11-23 00:00 UTC.
/// The Monday trading day 2026-11-16 is evaluated at 18:15 New York = 23:15 UTC on Sunday; its
/// order's own expiry is 12:00 New York on Monday = 17:00 UTC. With a red USD event on Monday at
/// 13:30 UTC (08:30 New York) the window starts at 13:00 UTC and ends the order there.</para>
/// <para>Summer (New York UTC-4): start Sunday 2026-06-14 12:00 UTC; the Wednesday event
/// 2026-06-17 14:00 New York = 18:00 UTC; evaluation 22:15 UTC on Sunday; own expiry 12:00 New
/// York = 16:00 UTC on Monday 2026-06-15; the Monday event at 13:30 UTC (09:30 New York), window
/// from 13:00 UTC.</para>
/// <para>The order: a buy stop 2670.30 (stop 2622.00, target 2766.00), 12 ounces
/// (<see cref="LevelBreakWeekData"/>).</para>
/// </remarks>
public class Nws016SundayCalendarScenarios
{
    private sealed record Season(DateTime Saturday, DateTime Monday, DateTime Start, DateTime Placement, DateTime OwnExpiry, DateTime WindowStart, string Wednesday, string MondayEvent);

    private static Season Of(string season)
    {
        return season == "winter"
            ? new Season(
                Data.Utc(2026, 11, 14, 0, 0),
                new DateTime(2026, 11, 16),
                Data.Utc(2026, 11, 15, 12, 0),
                Data.Utc(2026, 11, 15, 23, 15),
                Data.Utc(2026, 11, 16, 17, 0),
                Data.Utc(2026, 11, 16, 13, 0),
                "2026-11-18T14:00:00-05:00",
                "2026-11-16T08:30:00-05:00")
            : new Season(
                Data.Utc(2026, 6, 13, 0, 0),
                new DateTime(2026, 6, 15),
                Data.Utc(2026, 6, 14, 12, 0),
                Data.Utc(2026, 6, 14, 22, 15),
                Data.Utc(2026, 6, 15, 16, 0),
                Data.Utc(2026, 6, 15, 13, 0),
                "2026-06-17T14:00:00-04:00",
                "2026-06-15T09:30:00-04:00");
    }

    private static BotHarness Live(Season s, bool mondayEvent)
    {
        string document = mondayEvent
            ? Doc.Of(Doc.High("Empire State Manufacturing Index", "USD", s.MondayEvent), Doc.High("FOMC Statement", "USD", s.Wednesday))
            : Doc.Of(Doc.High("FOMC Statement", "USD", s.Wednesday));
        var http = new FakeTransport(NewsTestData.Ok(document));
        var broker = new FakeBroker(s.Start, ExecutionData.Account(), Night.Gold());
        broker.MarginPerUnit = 10.0;
        var h = new BotHarness(Week.Bars(s.Saturday), broker, isBacktest: false, http: http);
        h.Start(s.Start, Data.Parameters(news: string.Empty));
        Assert.Equal(1, http.Calls);
        return h;
    }

    [Theory]
    [Trait("Req", "NWS-016")]
    [Trait("Req", "EXE-036")]
    [InlineData("winter", false)]
    [InlineData("winter", true)]
    [InlineData("summer", false)]
    [InlineData("summer", true)]
    public void SundayEvening_TheNewWeeksCalendarAcceptedOnSunday_TheMondayOrderKeepsItsOwnExpiryOrEndsAtMondaysWindow(string season, bool mondayEvent)
    {
        Season s = Of(season);
        BotHarness h = Live(s, mondayEvent);
        Assert.Equal(1, h.Journal.Count("news", "outcome=DownloadAccepted"));

        h.FeedTo(s.Placement);

        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Data.Label(Data.BuyId(s.Monday)), order.Label);
        Assert.Equal(2670.30, order.EntryPrice, 9);
        Assert.Equal(2622.00, order.StopLoss!.Value, 9);
        Assert.Equal(2766.00, order.TakeProfit!.Value, 9);
        Assert.Equal(12.0, order.VolumeUnits);
        DateTime expiry = mondayEvent ? s.WindowStart : s.OwnExpiry;
        Assert.Equal(expiry, order.ExpiryUtc);

        // Monday 00:00 UTC passes; the broker ends the order at its expiry, the bot cancels nothing.
        h.FeedTo(expiry.AddMinutes(-15.0));
        Assert.Equal(order.Id, Assert.Single(h.Broker.GetPendingOrders()).Id);
        h.FeedTo(expiry);
        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(0, h.Count(BrokerCall.Cancel));
        Assert.Equal(1, h.Count(BrokerCall.Place));
        ScenarioAssert.Global(h.Broker);
    }
}

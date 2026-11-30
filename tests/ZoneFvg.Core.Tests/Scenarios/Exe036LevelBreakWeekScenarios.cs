using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution.Ports;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;
using Doc = ZoneFvg.Core.Tests.ForexFactoryDocument;
using Night = ZoneFvg.Core.Tests.OvernightBotData;
using Week = ZoneFvg.Core.Tests.LevelBreakWeekData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-036 (e), spec 6.1 and 6.2 (rows CD and CE of v0.23): the LevelBreak order of the Monday
/// trading day through <see cref="BotCore"/> and a <see cref="FakeBroker"/> with the news filter
/// on, on the example XAUUSD and the bars of <see cref="LevelBreakWeekData"/>. The calendar is the
/// live Forex Factory feed of the harness, answered by a <see cref="FakeTransport"/> with
/// hand-written weekly exports (<see cref="ForexFactoryDocument"/>); the bot runs as live, not as
/// a backtest. Every instant below was worked out by hand; none is read from the code under test.
/// </summary>
/// <remarks>
/// <para>Two weekends. Winter (New York UTC-5): Saturday 2026-11-14; the Monday trading day is
/// 2026-11-16, evaluated on Sunday 2026-11-15 at 18:15 New York = 23:15 UTC; 12:00 New York on
/// Monday is 17:00 UTC and 16:30 New York is 21:30 UTC; the Tuesday trading day 2026-11-17 is
/// evaluated on Monday at 23:15 UTC and its order ends at 12:00 New York, 17:00 UTC on Tuesday.
/// Summer (New York UTC-4): Saturday 2026-06-13; Monday 2026-06-15, evaluated on Sunday
/// 2026-06-14 at 22:15 UTC; 12:00 New York is 16:00 UTC and 16:30 New York 20:30 UTC; the Tuesday
/// 2026-06-16 is evaluated on Monday at 22:15 UTC and ends at 16:00 UTC.</para>
/// <para>The news week runs from Monday 00:00 UTC to the next Monday 00:00 UTC (spec 6.2). The
/// export of the ending week has one red USD event on its Thursday (2026-11-12 08:30 New York =
/// 13:30 UTC; 2026-06-11 08:30 New York = 12:30 UTC) and nothing on Sunday or Monday. Downloaded
/// at the start on Sunday 12:00 UTC it is accepted with the coverage of the ending week, which
/// ends on Monday 00:00 UTC; it is 11 h 15 min (winter) or 10 h 15 min (summer) old at the
/// evaluation, so it is trusted (NewsMaxCacheHours 48). The export of the new week has a red USD
/// event on its Wednesday (2026-11-18 14:00 New York = 19:00 UTC; 2026-06-17 14:00 New York =
/// 18:00 UTC) and, in the cases that say so, one on Tuesday at 13:30 UTC (08:30 New York in
/// winter, 09:30 New York in summer), whose window starts at 13:00 UTC. From spec v0.24 (row CG,
/// NWS-016) it is accepted when downloaded on Sunday, because it holds events of the next news
/// week, and it covers from that Sunday 00:00 UTC up to the following Monday; downloaded on
/// Monday at 00:01 UTC it is accepted and covers up to the following Monday.</para>
/// <para>The orders (<see cref="LevelBreakWeekData"/>): the Monday buy stop 2670.30 (stop 2622.00,
/// target 2766.00) or sell stop 2630.00 (stop 2678.30, target 2534.00), 12 ounces; the Tuesday
/// buy stop 2670.35 (stop 2622.05, target 2766.05). The Monday order's expiry is the earliest of
/// the signal's own expiry (12:00 New York on Monday), the next window's start (none on Sunday
/// evening: the calendar knows no Monday event) and the coverage end, Monday 00:00 UTC: 45 minutes
/// after the placement in winter, 1 hour 45 minutes in summer. The Tuesday order is decided under
/// the calendar of the new week, whose coverage ends on the following Monday, so the signal's own
/// expiry stays, unless the Tuesday window starts before it.</para>
/// </remarks>
public class Exe036LevelBreakWeekScenarios
{
    /// <summary>The hand-worked instants of one weekend (see the remarks).</summary>
    private sealed record Season(
        DateTime Saturday,
        DateTime Monday,
        DateTime Tuesday,
        DateTime Start,
        DateTime SundayRefresh,
        DateTime Placement,
        DateTime CoverageEnd,
        DateTime MondayOwnExpiry,
        DateTime MondayExit,
        DateTime TuesdayPlacement,
        DateTime TuesdayOwnExpiry,
        DateTime TuesdayWindowStart,
        string EndingWeekEvent,
        string NewWeekEvent,
        string TuesdayEvent);

    private static Season Of(string season)
    {
        return season == "winter"
            ? new Season(
                Data.Utc(2026, 11, 14, 0, 0),
                new DateTime(2026, 11, 16),
                new DateTime(2026, 11, 17),
                Data.Utc(2026, 11, 15, 12, 0),
                Data.Utc(2026, 11, 15, 20, 0),
                Data.Utc(2026, 11, 15, 23, 15),
                Data.Utc(2026, 11, 16, 0, 0),
                Data.Utc(2026, 11, 16, 17, 0),
                Data.Utc(2026, 11, 16, 21, 30),
                Data.Utc(2026, 11, 16, 23, 15),
                Data.Utc(2026, 11, 17, 17, 0),
                Data.Utc(2026, 11, 17, 13, 0),
                "2026-11-12T08:30:00-05:00",
                "2026-11-18T14:00:00-05:00",
                "2026-11-17T08:30:00-05:00")
            : new Season(
                Data.Utc(2026, 6, 13, 0, 0),
                new DateTime(2026, 6, 15),
                new DateTime(2026, 6, 16),
                Data.Utc(2026, 6, 14, 12, 0),
                Data.Utc(2026, 6, 14, 20, 0),
                Data.Utc(2026, 6, 14, 22, 15),
                Data.Utc(2026, 6, 15, 0, 0),
                Data.Utc(2026, 6, 15, 16, 0),
                Data.Utc(2026, 6, 15, 20, 30),
                Data.Utc(2026, 6, 15, 22, 15),
                Data.Utc(2026, 6, 16, 16, 0),
                Data.Utc(2026, 6, 16, 13, 0),
                "2026-06-11T08:30:00-04:00",
                "2026-06-17T14:00:00-04:00",
                "2026-06-16T09:30:00-04:00");
    }

    private static string EndingWeek(Season s)
    {
        return Doc.Of(Doc.High("CPI m/m", "USD", s.EndingWeekEvent));
    }

    private static string NewWeek(Season s, bool tuesdayEvent)
    {
        return tuesdayEvent
            ? Doc.Of(Doc.High("Retail Sales m/m", "USD", s.TuesdayEvent), Doc.High("FOMC Statement", "USD", s.NewWeekEvent))
            : Doc.Of(Doc.High("FOMC Statement", "USD", s.NewWeekEvent));
    }

    // A live instance (not a backtest) on the bars of the weekend, started on Sunday at 12:00 UTC; the feed answers with the document.
    private static (BotHarness Harness, FakeTransport Http) Live(Season s, string document, bool falling = false, BotParameters? parameters = null)
    {
        var http = new FakeTransport(NewsTestData.Ok(document));
        var broker = new FakeBroker(s.Start, ExecutionData.Account(), Night.Gold());
        broker.MarginPerUnit = 10.0;
        var h = new BotHarness(Week.Bars(s.Saturday, falling), broker, isBacktest: false, http: http);
        h.Start(s.Start, parameters ?? Data.Parameters(news: string.Empty));
        return (h, http);
    }

    private static string Label(DateTime tradingDate, bool falling = false)
    {
        return Data.Label(falling ? Data.SellId(tradingDate) : Data.BuyId(tradingDate));
    }

    // The journal also holds the replayed signals of the earlier trading days (skip=SignalFromReplay).
    private static IReadOnlyList<string> LiveSignalLines(BotHarness h, string id)
    {
        return h.Journal.Lines("signal")
            .Where(line => line.Contains(" zone=" + id + " ", StringComparison.Ordinal) && !line.Contains(" skip=SignalFromReplay", StringComparison.Ordinal))
            .ToList();
    }

    // ------------------------------------------------------------------ the Monday order ends at Monday 00:00 UTC

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("winter", false)]
    [InlineData("winter", true)]
    [InlineData("summer", false)]
    [InlineData("summer", true)]
    public void SundayEvening_CalendarOfTheEndingWeek_TheMondayOrderEndsAtMondayMidnightUtc_AndTheBrokerEndsIt(string season, bool falling)
    {
        Season s = Of(season);
        (BotHarness h, FakeTransport http) = Live(s, EndingWeek(s), falling);
        Assert.Equal(1, http.Calls);
        Assert.Equal(1, h.Journal.Count("news", "outcome=DownloadAccepted"));

        h.FeedTo(s.Placement);

        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Label(s.Monday, falling), order.Label);
        Assert.Equal(falling ? Side.Sell : Side.Buy, order.Side);
        Assert.Equal(falling ? 2630.00 : 2670.30, order.EntryPrice, 9);
        Assert.Equal(falling ? 2678.30 : 2622.00, order.StopLoss!.Value, 9);
        Assert.Equal(falling ? 2534.00 : 2766.00, order.TakeProfit!.Value, 9);
        Assert.Equal(12.0, order.VolumeUnits);
        Assert.Equal(s.CoverageEnd, order.ExpiryUtc);
        Assert.Equal(s.Placement, Assert.Single(h.Broker.Requests).AtUtc);
        string id = falling ? Data.SellId(s.Monday) : Data.BuyId(s.Monday);
        Assert.Contains(" result=taken ", Assert.Single(LiveSignalLines(h, id)), StringComparison.Ordinal);

        // The broker ends the order at Monday 00:00 UTC; price never reached the level. The bot cancels nothing.
        h.FeedTo(s.CoverageEnd.AddMinutes(-15.0));
        Assert.Equal(order.Id, Assert.Single(h.Broker.GetPendingOrders()).Id);
        h.FeedTo(s.CoverageEnd);
        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(0, h.Count(BrokerCall.Cancel));
        Assert.Single(h.Broker.Requests);
        ScenarioAssert.Global(h.Broker);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("winter", false)]
    [InlineData("winter", true)]
    [InlineData("summer", false)]
    [InlineData("summer", true)]
    public void MondayTradingDay_NotPlacedAgainOnceTheNewWeekIsTrusted_TheTuesdayOrderHasItsOwnExpiryOrEndsAtTheTuesdayWindow(string season, bool tuesdayEvent)
    {
        Season s = Of(season);
        (BotHarness h, FakeTransport http) = Live(s, EndingWeek(s));

        // Sunday 20:00 UTC, eight hours after the start (NewsRefreshHours 4): the export of the new week holds events of
        // the next news week, so it is accepted on the Sunday (NWS-016) and covers to the following Monday.
        http.Respond = _ => NewsTestData.Ok(NewWeek(s, tuesdayEvent));
        h.FeedTo(s.SundayRefresh);
        h.Timer(s.SundayRefresh);
        Assert.Equal(2, http.Calls);
        Assert.Equal(0, h.Journal.Count("news", "outcome=DownloadRejected"));
        Assert.Equal(2, h.Journal.Count("news", "outcome=DownloadAccepted"));

        // The Monday order keeps its own expiry, 12:00 New York on Monday: the new calendar has no Monday window.
        h.FeedTo(s.Placement);
        PendingOrderInfo monday = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Label(s.Monday), monday.Label);
        Assert.Equal(s.MondayOwnExpiry, monday.ExpiryUtc);
        h.FeedTo(s.CoverageEnd);
        Assert.Equal(monday.Id, Assert.Single(h.Broker.GetPendingOrders()).Id);

        // Monday 00:01 UTC: four hours and one minute after the last attempt (NewsRefreshHours 4), the feed is asked
        // again and the export of the new week is accepted again.
        h.Timer(s.CoverageEnd.AddMinutes(1.0));
        Assert.Equal(3, http.Calls);
        Assert.Equal(3, h.Journal.Count("news", "outcome=DownloadAccepted"));

        // No order for the Monday trading day at any later bar (row BV): one evaluation per trading day.
        h.FeedTo(s.MondayOwnExpiry);
        h.Timer(s.MondayOwnExpiry.AddMinutes(1.0));
        h.FeedTo(s.TuesdayPlacement.AddMinutes(-15.0));
        Assert.Equal(1, h.Count(BrokerCall.Place));
        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Single(LiveSignalLines(h, Data.BuyId(s.Monday)));

        // The Tuesday order, decided on Monday evening under the calendar of the new week: level high 2670.05.
        h.FeedTo(s.TuesdayPlacement);
        Assert.Equal(2, h.Count(BrokerCall.Place));
        PendingOrderInfo tuesday = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Label(s.Tuesday), tuesday.Label);
        Assert.Equal(2670.35, tuesday.EntryPrice, 9);
        Assert.Equal(2622.05, tuesday.StopLoss!.Value, 9);
        Assert.Equal(2766.05, tuesday.TakeProfit!.Value, 9);
        Assert.Equal(12.0, tuesday.VolumeUnits);
        DateTime expiry = tuesdayEvent ? s.TuesdayWindowStart : s.TuesdayOwnExpiry;
        Assert.Equal(expiry, tuesday.ExpiryUtc);

        h.FeedTo(expiry.AddMinutes(-15.0));
        Assert.Equal(tuesday.Id, Assert.Single(h.Broker.GetPendingOrders()).Id);
        h.FeedTo(expiry);
        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Equal(2, h.Count(BrokerCall.Place));
        Assert.Equal(0, h.Count(BrokerCall.Cancel));
        ScenarioAssert.Global(h.Broker);
    }

    // ------------------------------------------------------------------ a fill before Monday 00:00 UTC

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("winter")]
    [InlineData("summer")]
    public void SundayEvening_AFillBeforeMondayMidnightUtc_OpensThePositionAsUsual_ClosedAtTheTimedExitOnMonday(string season)
    {
        Season s = Of(season);
        (BotHarness h, FakeTransport http) = Live(s, EndingWeek(s));
        h.FeedTo(s.Placement);
        Assert.Equal(s.CoverageEnd, Assert.Single(h.Broker.GetPendingOrders()).ExpiryUtc);

        // 15 minutes after the placement the ask reaches the buy stop 2670.30.
        h.Broker.ReportExitReasons = true;
        h.Broker.AdvanceTo(s.Placement.AddMinutes(15.0));
        h.Broker.Tick(Data.Symbol, 2670.10, 2670.40);
        h.Core.OnTradeEvent();
        PositionInfo position = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(Label(s.Monday), position.Label);
        Assert.Equal(12.0, position.VolumeUnits);
        Assert.Equal(2622.00, position.StopLoss!.Value, 9);
        Assert.Equal(2766.00, position.TakeProfit!.Value, 9);
        Assert.Empty(h.Broker.GetPendingOrders());

        // The end of the calendar's coverage bounds the order, not the position: it stays open through Monday 00:00.
        http.Respond = _ => NewsTestData.Ok(NewWeek(s, false));
        h.FeedTo(s.CoverageEnd);
        h.Timer(s.CoverageEnd.AddMinutes(1.0));
        h.FeedTo(s.MondayExit.AddMinutes(-15.0));
        h.Timer(s.MondayExit.AddMinutes(-1.0));
        PositionInfo open = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(position.Id, open.Id);
        Assert.Equal(2622.00, open.StopLoss!.Value, 9);
        Assert.Equal(2766.00, open.TakeProfit!.Value, 9);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(0, h.Count(BrokerCall.Modify));

        // The timed exit at 16:30 New York on Monday.
        h.FeedTo(s.MondayExit);

        Assert.Empty(h.Broker.GetPositions());
        BrokerRequest close = Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close);
        Assert.Equal(position.Id, close.TargetId);
        Assert.Equal(s.MondayExit, close.AtUtc);
        Assert.Equal(TradeExitReason.ClosedByBot, Assert.Single(h.Broker.History).ExitReason);
        Assert.Equal(1, h.Journal.Count("action", "duty=level-exit id=" + position.Id + " outcome=Closed "));
        Assert.Equal(1, h.Count(BrokerCall.Place));
        ScenarioAssert.Global(h.Broker);
    }

    // ------------------------------------------------------------------ NewsEnabled false

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("winter", false)]
    [InlineData("winter", true)]
    [InlineData("summer", false)]
    [InlineData("summer", true)]
    public void NewsDisabled_TheSundayOrderKeepsTheSignalsOwnExpiry_TheStandInCalendarShortensNothing(string season, bool live)
    {
        // With NewsEnabled false the stand-in calendar covers 2000 to 2099: the coverage end lies far after 12:00 New York.
        Season s = Of(season);
        BotHarness h;
        FakeTransport? http = null;
        if (live)
        {
            (h, http) = Live(s, EndingWeek(s), parameters: Data.Parameters());
        }
        else
        {
            h = Data.Started(s.Start, Week.Bars(s.Saturday));
        }

        h.FeedTo(s.Placement);

        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Label(s.Monday), order.Label);
        Assert.Equal(2670.30, order.EntryPrice, 9);
        Assert.Equal(s.MondayOwnExpiry, order.ExpiryUtc);

        h.FeedTo(s.MondayOwnExpiry.AddMinutes(-15.0));
        Assert.Equal(order.Id, Assert.Single(h.Broker.GetPendingOrders()).Id);
        h.FeedTo(s.MondayOwnExpiry);
        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Equal(1, h.Count(BrokerCall.Place));
        Assert.Equal(0, http?.Calls ?? 0);
    }
}

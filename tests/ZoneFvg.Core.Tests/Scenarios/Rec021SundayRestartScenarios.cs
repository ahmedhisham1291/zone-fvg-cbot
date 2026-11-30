using System.Globalization;
using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution.Ports;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;
using Night = ZoneFvg.Core.Tests.OvernightBotData;
using Week = ZoneFvg.Core.Tests.LevelBreakWeekData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// REC-021 (spec 8.3 step 9, row CI of v0.24): a start or a reconnect on a Sunday (UTC) through
/// <see cref="BotCore"/> and a <see cref="FakeBroker"/>, on the example XAUUSD in LevelBreak mode
/// with the bars of <see cref="LevelBreakWeekData"/> around Saturday 2026-11-14 (New York winter
/// time, news off). Every instant was worked out by hand.
/// </summary>
/// <remarks>
/// <para>The order of the Monday trading day 2026-11-16 is placed at the evaluation, 18:15 New York
/// = 23:15 UTC on Sunday 2026-11-15: a buy stop 2670.30 (stop 2622.00, target 2766.00), 12 ounces,
/// with its own expiry 12:00 New York = 17:00 UTC on Monday; the timed exit is 16:30 New York =
/// 21:30 UTC on Monday. The weekend window of recovery (REC-009) lasts until 24:00 UTC on
/// Sunday, so a start at 23:40 or 23:50 UTC is inside it. A left-over trade is one created or
/// opened on Saturday 2026-11-14 at 23:59:59 UTC, one second before the Sunday.</para>
/// </remarks>
public class Rec021SundayRestartScenarios
{
    private static readonly DateTime Saturday = Data.Utc(2026, 11, 14, 0, 0);
    private static readonly DateTime Monday = new(2026, 11, 16);
    private static readonly DateTime SundayStart = Data.Utc(2026, 11, 15, 12, 0);
    private static readonly DateTime Placement = Data.Utc(2026, 11, 15, 23, 15);
    private static readonly DateTime OwnExpiry = Data.Utc(2026, 11, 16, 17, 0);
    private static readonly DateTime MondayExit = Data.Utc(2026, 11, 16, 21, 30);
    private static readonly DateTime LastSaturdaySecond = new(2026, 11, 14, 23, 59, 59, DateTimeKind.Utc);
    private static readonly string Label = Data.Label(Data.BuyId(Monday));

    // A stranger of the instance's family, named for the Tuesday trading day 2026-11-17, so that no timed exit is due on Sunday.
    private static readonly string LeftOverLabel = Data.Label(Data.BuyId(new DateTime(2026, 11, 17)));

    private static string Text(long id)
    {
        return id.ToString(CultureInfo.InvariantCulture);
    }

    private static BotHarness Placed()
    {
        BotHarness h = Data.Started(SundayStart, Week.Bars(Saturday));
        h.FeedTo(Placement);
        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Label, order.Label);
        Assert.Equal(Placement, order.CreatedTimeUtc);
        Assert.Equal(OwnExpiry, order.ExpiryUtc);
        return h;
    }

    [Fact]
    [Trait("Req", "REC-021")]
    public void Restart_OnSundayAt2340_TheMondayOrderCreatedAt2315_KeptAndNamed_ItLivesToItsOwnExpiry()
    {
        BotHarness h = Placed();
        long order = Assert.Single(h.Broker.GetPendingOrders()).Id;

        BotCore restarted = h.Start(Data.Utc(2026, 11, 15, 23, 40), Data.Parameters());

        Assert.Equal(order, Assert.Single(h.Broker.GetPendingOrders()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Cancel));
        Assert.Equal(new[] { order }, restarted.LastReport!.OrdersKept);
        Assert.Empty(restarted.LastReport.CatchUp);
        Assert.False(restarted.LastReport.WeekendClosePending);
        Assert.Equal(new[] { "order " + Text(order) }, restarted.LastReport.WeekendKept);
        Assert.Contains(" weekend-kept=[order " + Text(order) + "] ", restarted.LastReport.Text, StringComparison.Ordinal);
        Assert.Equal(1, h.Journal.Count("report", "\\sweekend-kept=[order\\s" + Text(order) + "]\\s"));

        // The order lives to its own expiry; the trading day has had its one evaluation, so nothing is placed again.
        h.FeedTo(OwnExpiry.AddMinutes(-15.0));
        Assert.Equal(order, Assert.Single(h.Broker.GetPendingOrders()).Id);
        h.FeedTo(OwnExpiry);
        Assert.Empty(h.Broker.GetPendingOrders());
        Assert.Equal(1, h.Count(BrokerCall.Place));
        Assert.Equal(0, h.Count(BrokerCall.Cancel));
        ScenarioAssert.Global(h.Broker);
    }

    [Fact]
    [Trait("Req", "REC-021")]
    public void Restart_OnSundayAt2350_APositionOpenedAt2340_KeptAndNamed_ClosedAtTheTimedExitOnMonday()
    {
        BotHarness h = Placed();
        h.Broker.AdvanceTo(Data.Utc(2026, 11, 15, 23, 40));
        h.Broker.Tick(Data.Symbol, 2670.10, 2670.40);
        h.Core.OnTradeEvent();
        PositionInfo position = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(Data.Utc(2026, 11, 15, 23, 40), position.OpenTimeUtc);

        BotCore restarted = h.Start(Data.Utc(2026, 11, 15, 23, 50), Data.Parameters());

        Assert.Equal(position.Id, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Close));
        Assert.Equal(new[] { position.Id }, restarted.LastReport!.PositionsAdopted);
        Assert.Empty(restarted.LastReport.CatchUp);
        Assert.False(restarted.LastReport.WeekendClosePending);
        Assert.Equal(new[] { "position " + Text(position.Id) }, restarted.LastReport.WeekendKept);
        Assert.Equal(1, h.Journal.Count("report", "\\sweekend-kept=[position\\s" + Text(position.Id) + "]\\s"));

        // Its stop and target stay; the timed exit at 16:30 New York closes it.
        h.FeedTo(MondayExit.AddMinutes(-15.0));
        Assert.Equal(0, h.Count(BrokerCall.Close));
        h.FeedTo(MondayExit);
        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(position.Id, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close).TargetId);
    }

    [Fact]
    [Trait("Req", "REC-021")]
    public void Start_OnSunday_APositionOpenedOnSaturdayAt235959_ClosedByTheWeekendClose_NothingKept()
    {
        var broker = new FakeBroker(LastSaturdaySecond, ExecutionData.Account(), Night.Gold());
        broker.MarginPerUnit = 10.0;
        long leftOver = broker.AddPosition(Data.Symbol, Side.Buy, 12.0, 2650.0, 2600.0, 2700.0, LeftOverLabel, "c");
        var h = new BotHarness(Week.Bars(Saturday), broker);

        BotCore started = h.Start(SundayStart, Data.Parameters());

        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(leftOver, Assert.Single(h.Broker.Requests, request => request.Call == BrokerCall.Close).TargetId);
        Assert.Contains(started.LastReport!.CatchUp, text => text.EndsWith(" Closed (weekend close)", StringComparison.Ordinal));
        Assert.Empty(started.LastReport.WeekendKept);
        Assert.DoesNotContain("weekend-kept", started.LastReport.Text, StringComparison.Ordinal);

        // The Monday order is placed on Sunday evening as usual.
        h.FeedTo(Placement);
        Assert.Equal(Label, Assert.Single(h.Broker.GetPendingOrders()).Label);
    }

    [Theory]
    [Trait("Req", "REC-021")]
    [InlineData(false)]
    [InlineData(true)]
    public void WeekendDuty_WaitingSinceAFailedClose_ClosesOnlyTheLeftOver_TheNewWeekOrderKeptAndJournaledOnce(bool leftOverEndsAtTheBroker)
    {
        // The position of Saturday 23:59:59 is not closed at the start on Sunday 12:00 (the close is refused once), so the
        // weekend close waits. A bot order of the instance's family created on Sunday at 23:15 UTC is then at the broker.
        var broker = new FakeBroker(LastSaturdaySecond, ExecutionData.Account(), Night.Gold());
        broker.MarginPerUnit = 10.0;
        long leftOver = broker.AddPosition(Data.Symbol, Side.Buy, 12.0, 2650.0, 2600.0, 2700.0, LeftOverLabel, "c");
        broker.Script(BrokerCall.Close, BrokerFault.Rejected, "Busy");
        var h = new BotHarness(Week.Bars(Saturday), broker);
        BotCore started = h.Start(SundayStart, Data.Parameters());
        Assert.True(started.LastReport!.WeekendClosePending);
        Assert.True(started.WeekendClosePending);
        Assert.Equal(leftOver, Assert.Single(h.Broker.GetPositions()).Id);

        h.SkipTo(Placement);
        if (leftOverEndsAtTheBroker)
        {
            // The left-over position reaches its target at the broker; no trade event reaches the bot.
            h.Broker.Tick(Data.Symbol, 2700.0, 2700.3);
            Assert.Empty(h.Broker.GetPositions());
        }

        long order = h.Broker.AddOrder(Data.Symbol, Side.Buy, 12.0, 2770.30, 2722.00, 2866.00, OwnExpiry, Label, "c");

        h.Timer(Data.Utc(2026, 11, 15, 23, 16));

        Assert.Empty(h.Broker.GetPositions());
        Assert.Equal(order, Assert.Single(h.Broker.GetPendingOrders()).Id);
        Assert.Equal(0, h.Count(BrokerCall.Cancel));
        Assert.False(started.WeekendClosePending);
        Assert.Equal(1, h.Journal.Count("weekend-close", "event=kept trade=order\\s" + Text(order) + " reason=new\\sweek"));
        Assert.Equal(leftOverEndsAtTheBroker ? 0 : 1, h.Journal.Count("action", "duty=weekend-close id=" + Text(leftOver) + " outcome=Closed "));

        // The duty no longer waits: a later timer writes nothing more.
        h.Timer(Data.Utc(2026, 11, 15, 23, 17));
        Assert.Single(h.Journal.Lines("weekend-close"));
        Assert.Equal(order, Assert.Single(h.Broker.GetPendingOrders()).Id);
    }
}

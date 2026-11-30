using System.Globalization;
using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Recovery;
using ZoneFvg.Core.Risk;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// REC-021 (spec 8.3 step 9, row CI of v0.24): the weekend close of <see cref="SafetyActions"/> at
/// an instant. On a Sunday (UTC) it leaves alone a bot pending order created, and a bot position
/// opened, at or after 00:00 UTC of that Sunday, as the broker port reports those times; a time
/// that is missing (the default value) or not of kind UTC counts as left over. On every other day
/// it closes and cancels as before. The weekend is Friday 2026-11-13, Saturday 2026-11-14, Sunday
/// 2026-11-15 and Monday 2026-11-16; the instance is a LevelBreak instance on EURUSD.
/// </summary>
public class Rec021NewWeekTradeTests
{
    private const string Own = "ZFVG|v1|EURUSD|LH-20261116";

    private static DateTime At(string text)
    {
        return DateTime.SpecifyKind(DateTime.ParseExact(text, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), DateTimeKind.Utc);
    }

    private static (FakeBroker Broker, SafetyActions Safety) Rig(string start)
    {
        FakeBroker broker = ExecutionHarness.DefaultBroker(ExecutionData.BuyQuote(), At(start));
        var safety = new SafetyActions(ExecutionData.Symbol, ExecutionData.ExecutionDefaults, broker, new RequestCounter(ExecutionData.RiskDefaults), new RecordingEvents(), TradeFamily.LevelBreak);
        return (broker, safety);
    }

    private static long Order(FakeBroker broker)
    {
        return broker.AddOrder(ExecutionData.Symbol, Side.Buy, 1000.0, 1.0864, 1.0823, 1.0943, null, Own, "c");
    }

    private static long Position(FakeBroker broker)
    {
        return broker.AddPosition(ExecutionData.Symbol, Side.Buy, 1000.0, 1.0864, 1.0823, 1.0943, Own, "c");
    }

    // ------------------------------------------------------------------ the rule

    [Theory]
    [Trait("Req", "REC-021")]
    [InlineData("2026-11-15 23:40:00", "2026-11-15 00:00:00", true)]  // created at Sunday 00:00:00 UTC
    [InlineData("2026-11-15 23:40:00", "2026-11-15 00:00:01", true)]  // one second later
    [InlineData("2026-11-15 23:40:00", "2026-11-14 23:59:59", false)] // one second before: Saturday
    [InlineData("2026-11-15 23:40:00", "2026-11-15 23:15:00", true)]  // the LevelBreak order of the Monday trading day
    [InlineData("2026-11-15 00:00:00", "2026-11-15 00:00:00", true)]  // the first second of the Sunday
    [InlineData("2026-11-15 23:59:59", "2026-11-15 23:40:00", true)]  // the last second of the Sunday
    [InlineData("2026-11-14 23:59:59", "2026-11-14 23:00:00", false)] // on a Saturday nothing changes
    [InlineData("2026-11-13 22:00:00", "2026-11-13 21:00:00", false)] // on a Friday after FridayCloseUtc nothing changes
    [InlineData("2026-11-16 00:00:00", "2026-11-15 23:15:00", false)] // Monday 00:00 is no longer the Sunday
    public void IsNewWeekTrade_TheSundayAndItsBoundaries(string now, string tradeTime, bool expected)
    {
        Assert.Equal(expected, SafetyActions.IsNewWeekTrade(At(tradeTime), At(now)));
    }

    [Theory]
    [Trait("Req", "REC-021")]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Local)]
    public void IsNewWeekTrade_ATimeNotOfKindUtcOrMissing_LeftOver(DateTimeKind kind)
    {
        DateTime now = At("2026-11-15 23:40:00");

        Assert.False(SafetyActions.IsNewWeekTrade(DateTime.SpecifyKind(At("2026-11-15 23:15:00"), kind), now));
        Assert.False(SafetyActions.IsNewWeekTrade(default, now));
    }

    // ------------------------------------------------------------------ the weekend close at an instant

    [Fact]
    [Trait("Req", "REC-021")]
    public void CloseSymbolTrades_OnASunday_LeftOverClosed_TheNewWeekKeptAndNamed()
    {
        (FakeBroker broker, SafetyActions safety) = Rig("2026-11-14 23:59:59");
        long saturdayOrder = Order(broker);
        long saturdayPosition = Position(broker);
        broker.AdvanceTo(At("2026-11-15 00:00:00"));
        long midnightOrder = Order(broker);
        broker.AdvanceTo(At("2026-11-15 23:15:00"));
        long eveningOrder = Order(broker);
        broker.AdvanceTo(At("2026-11-15 23:40:00"));
        long eveningPosition = Position(broker);
        DateTime now = At("2026-11-15 23:45:00");
        broker.AdvanceTo(now);

        Assert.True(safety.HasSymbolExposure(now));
        Assert.Equal(
            new[] { "order " + Text(midnightOrder), "order " + Text(eveningOrder), "position " + Text(eveningPosition) },
            safety.NewWeekSymbolTrades(now).ToArray());

        IReadOnlyList<TradeAction> actions = safety.CloseSymbolTrades("weekend close", now);

        Assert.Equal(new[] { saturdayOrder, saturdayPosition }, actions.Select(action => action.Id).ToArray());
        Assert.Equal(new[] { TradeActionOutcome.Cancelled, TradeActionOutcome.Closed }, actions.Select(action => action.Outcome).ToArray());
        Assert.Equal(new[] { midnightOrder, eveningOrder }, broker.GetPendingOrders().Select(o => o.Id).OrderBy(id => id).ToArray());
        Assert.Equal(eveningPosition, Assert.Single(broker.GetPositions()).Id);
        Assert.False(safety.HasSymbolExposure(now));
        Assert.True(safety.HasSymbolExposure());
    }

    [Fact]
    [Trait("Req", "REC-021")]
    public void NewWeekSymbolTrades_OnlyTheInstancesOwnBotTradesOnItsSymbol()
    {
        // Created on Sunday 23:15 UTC: a manual order and position, bot trades of another symbol and of another family
        // (Overnight), and one order and one position of the instance. Only the last two are named.
        (FakeBroker broker, SafetyActions safety) = Rig("2026-11-15 23:15:00");
        foreach (string label in new[] { "manual", "ZFVG|v1|GBPUSD|LH-20261116", "ZFVG|v1|EURUSD|ON-20261116" })
        {
            string symbol = label.Contains("GBPUSD", StringComparison.Ordinal) ? "GBPUSD" : ExecutionData.Symbol;
            broker.AddOrder(symbol, Side.Buy, 1000.0, 1.0864, 1.0823, 1.0943, null, label, "c");
            broker.AddPosition(symbol, Side.Buy, 1000.0, 1.0864, 1.0823, 1.0943, label, "c");
        }

        long order = Order(broker);
        long position = Position(broker);
        DateTime now = At("2026-11-15 23:45:00");
        broker.AdvanceTo(now);

        Assert.Equal(new[] { "order " + Text(order), "position " + Text(position) }, safety.NewWeekSymbolTrades(now).ToArray());
        Assert.False(safety.HasSymbolExposure(now));
        Assert.Empty(safety.CloseSymbolTrades("weekend close", now));
        Assert.Equal(0, broker.WriteRequestCount);
    }

    [Theory]
    [Trait("Req", "REC-021")]
    [InlineData("2026-11-13 22:00:00")] // Friday after FridayCloseUtc (21:00)
    [InlineData("2026-11-14 23:59:59")] // Saturday, one second before the Sunday
    [InlineData("2026-11-16 00:00:00")] // Monday, one second after the Sunday
    public void CloseSymbolTrades_OnAnyOtherDay_EverythingClosedAsBefore(string now)
    {
        // One order from Friday 20:00 and an order and a position one second before the instant.
        (FakeBroker broker, SafetyActions safety) = Rig("2026-11-13 20:00:00");
        long first = Order(broker);
        DateTime instant = At(now);
        broker.AdvanceTo(instant.AddSeconds(-1.0));
        long second = Order(broker);
        long position = Position(broker);
        broker.AdvanceTo(instant);

        Assert.Empty(safety.NewWeekSymbolTrades(instant));
        Assert.True(safety.HasSymbolExposure(instant));

        IReadOnlyList<TradeAction> actions = safety.CloseSymbolTrades("weekend close", instant);

        Assert.Equal(new[] { first, second, position }, actions.Select(action => action.Id).ToArray());
        Assert.Empty(broker.GetPendingOrders());
        Assert.Empty(broker.GetPositions());
        Assert.False(safety.HasSymbolExposure(instant));
    }

    [Fact]
    [Trait("Req", "REC-021")]
    public void CloseSymbolTrades_OnASunday_ATradeWithoutItsTime_LeftOverAndClosed()
    {
        // Created on Sunday 23:15 UTC, but the port reports no creation time (the default value) for one order, a time of
        // kind Unspecified for another, and no open time for the position. A fourth order reports its time and stays.
        DateTime now = At("2026-11-15 23:45:00");
        var port = new TimeHidingBroker(ExecutionHarness.DefaultBroker(ExecutionData.BuyQuote(), At("2026-11-15 23:15:00")));
        FakeBroker broker = port.Inner;
        var safety = new SafetyActions(ExecutionData.Symbol, ExecutionData.ExecutionDefaults, port, new RequestCounter(ExecutionData.RiskDefaults), new RecordingEvents(), TradeFamily.LevelBreak);
        long missing = Order(broker);
        long unspecified = Order(broker);
        long position = Position(broker);
        long reported = Order(broker);
        port.Missing.Add(missing);
        port.Missing.Add(position);
        port.Unspecified.Add(unspecified);
        broker.AdvanceTo(now);

        Assert.Equal(new[] { "order " + Text(reported) }, safety.NewWeekSymbolTrades(now).ToArray());
        IReadOnlyList<TradeAction> actions = safety.CloseSymbolTrades("weekend close", now);

        Assert.Equal(new[] { missing, unspecified, position }, actions.Select(action => action.Id).ToArray());
        Assert.Equal(reported, Assert.Single(broker.GetPendingOrders()).Id);
        Assert.Empty(broker.GetPositions());
    }

    private static string Text(long id)
    {
        return id.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A broker port over a <see cref="FakeBroker"/> that reports the time of the listed trades as missing or of kind Unspecified.</summary>
    private sealed class TimeHidingBroker : IBroker
    {
        internal TimeHidingBroker(FakeBroker inner)
        {
            Inner = inner;
        }

        internal FakeBroker Inner { get; }

        internal HashSet<long> Missing { get; } = new();

        internal HashSet<long> Unspecified { get; } = new();

        public DateTime ServerTimeUtc => Inner.ServerTimeUtc;

        public bool IsConnected => Inner.IsConnected;

        public AccountSnapshot GetAccount() => Inner.GetAccount();

        public SymbolInfo GetSymbol(string symbol) => Inner.GetSymbol(symbol);

        public IReadOnlyList<PositionInfo> GetPositions()
        {
            return Inner.GetPositions().Select(p => p with { OpenTimeUtc = Hidden(p.Id, p.OpenTimeUtc) }).ToList();
        }

        public IReadOnlyList<PendingOrderInfo> GetPendingOrders()
        {
            return Inner.GetPendingOrders().Select(o => o with { CreatedTimeUtc = Hidden(o.Id, o.CreatedTimeUtc) }).ToList();
        }

        public IReadOnlyList<ClosedTradeInfo> GetHistory(DateTime sinceUtc) => Inner.GetHistory(sinceUtc);

        public double EstimateMargin(string symbol, Side side, double volumeUnits) => Inner.EstimateMargin(symbol, side, volumeUnits);

        public OrderResult PlaceLimitOrder(LimitOrderRequest request) => Inner.PlaceLimitOrder(request);

        public OrderResult PlaceStopOrder(StopOrderRequest request) => Inner.PlaceStopOrder(request);

        public OrderResult CancelOrder(long orderId) => Inner.CancelOrder(orderId);

        public OrderResult ModifyPositionProtection(long positionId, double? stopLoss, double? takeProfit) => Inner.ModifyPositionProtection(positionId, stopLoss, takeProfit);

        public OrderResult ClosePosition(long positionId) => Inner.ClosePosition(positionId);

        private DateTime Hidden(long id, DateTime time)
        {
            if (Missing.Contains(id))
            {
                return default;
            }

            return Unspecified.Contains(id) ? DateTime.SpecifyKind(time, DateTimeKind.Unspecified) : time;
        }
    }
}

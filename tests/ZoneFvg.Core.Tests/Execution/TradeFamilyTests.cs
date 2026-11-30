using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Recovery;
using ZoneFvg.Core.Risk;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-034 (c) and (d), spec v0.21 row BP, in the execution layer with the EURUSD values of
/// <see cref="ExecutionData"/> (Wednesday 2026-01-14 10:00 UTC, winter time): the bot trades of a
/// symbol fall into three families by the id in their label; an instance cancels, closes,
/// modifies and time-exits only the trades of its own family and counts only them for its one
/// trade slot; the emergency close is not limited.
/// </summary>
public class TradeFamilyTests
{
    private const string Level = "LH-20260114";
    private const string LevelSell = "LL-20260114";
    private const string Night = "ON-20260114";
    private const string Range = "RH-20260114";

    private static readonly DateTime Expiry = ExecutionData.At(14, 17, 0);

    private static string L(string id, string symbol = ExecutionData.Symbol)
    {
        return "ZFVG|v1|" + symbol + "|" + id;
    }

    private static ExecutionHarness Harness()
    {
        return new ExecutionHarness(ExecutionHarness.DefaultBroker(ExecutionData.BuyQuote()));
    }

    private static TradeManager Manager(ExecutionHarness h, TradeFamily family)
    {
        return new TradeManager(ExecutionData.Symbol, ExecutionData.ExecutionDefaults, h.Broker, h.Counter, h.Events, family);
    }

    private static SafetyActions Safety(ExecutionHarness h, TradeFamily family)
    {
        return new SafetyActions(ExecutionData.Symbol, ExecutionData.ExecutionDefaults, h.Broker, h.Counter, h.Events, family);
    }

    private static long Order(ExecutionHarness h, string label, string symbol = ExecutionData.Symbol)
    {
        return h.Broker.AddOrder(symbol, Side.Buy, 1000.0, 1.0864, 1.0823, 1.0943, Expiry, label, "c");
    }

    private static long Position(ExecutionHarness h, string label, string symbol = ExecutionData.Symbol, double? stop = 1.0823)
    {
        return h.Broker.AddPosition(symbol, Side.Buy, 1000.0, 1.0864, stop, 1.0943, label, "c");
    }

    // ------------------------------------------------------------------ the three families

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData("ZFVG|v1|XAUUSD|LH-20260310", TradeFamily.LevelBreak)]
    [InlineData("ZFVG|v1|XAUUSD|LL-20260310", TradeFamily.LevelBreak)]
    [InlineData("ZFVG|v1|EURUSD|LH-20260114", TradeFamily.LevelBreak)]
    [InlineData("ZFVG|v1|XAUUSD|ON-20260310", TradeFamily.Overnight)]
    [InlineData("ZFVG|v1|XAUUSD|RH-20260310", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|RL-20260310", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|BH-20260310-0000", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|BL-20260310-0000", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|D-20260303-1600", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|S-20260303-1600", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|LH-2026031", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|LH-20260230", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|lh-20260310", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|ON-2026031", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD", TradeFamily.Other)]
    [InlineData("ZFVG|v1|XAUUSD|LH-20260310|x", TradeFamily.Other)]
    [InlineData("LH-20260310", TradeFamily.Other)]
    [InlineData("something else", TradeFamily.Other)]
    [InlineData("", TradeFamily.Other)]
    [InlineData(null, TradeFamily.Other)]
    public void FamilyOf_Label_LevelBreakIdsOvernightIdsAndEveryOtherBotTrade(string? label, TradeFamily expected)
    {
        Assert.Equal(expected, InstanceScope.FamilyOf(label));
        foreach (TradeFamily family in new[] { TradeFamily.Other, TradeFamily.Overnight, TradeFamily.LevelBreak })
        {
            // Exactly one family owns a label.
            Assert.Equal(family == expected, InstanceScope.Owns(family, label));
        }
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void FamilyOf_Mode_LevelBreakOvernightAndTheThirdForEveryOtherMode()
    {
        Assert.Equal(TradeFamily.Other, InstanceScope.FamilyOf(null, null));
        Assert.Equal(TradeFamily.Overnight, InstanceScope.FamilyOf(new OvernightParameters(), null));
        Assert.Equal(TradeFamily.LevelBreak, InstanceScope.FamilyOf(null, new LevelBreakParameters()));
        Assert.Equal(TradeFamily.Other, default(TradeFamily));
        Assert.Equal(new[] { TradeFamily.Other, TradeFamily.Overnight, TradeFamily.LevelBreak }, Enum.GetValues<TradeFamily>());
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Constructors_AFamilyThatIsNotDefined_Refused()
    {
        ExecutionHarness h = Harness();
        var unknown = (TradeFamily)3;

        Assert.Equal("family", Assert.Throws<ArgumentOutOfRangeException>(() => Manager(h, unknown)).ParamName);
        Assert.Equal("family", Assert.Throws<ArgumentOutOfRangeException>(() => Safety(h, unknown)).ParamName);
        Assert.Equal("family", Assert.Throws<ArgumentOutOfRangeException>(() => Filters(h, unknown)).ParamName);
        Assert.Equal("family", Assert.Throws<ArgumentOutOfRangeException>(() => Manager(h, (TradeFamily)(-1))).ParamName);
    }

    // ------------------------------------------------------------------ the trade manager acts on its own family only

    public static IEnumerable<object[]> Families()
    {
        yield return new object[] { TradeFamily.LevelBreak };
        yield return new object[] { TradeFamily.Overnight };
        yield return new object[] { TradeFamily.Other };
    }

    // One pending order of each kind on the symbol, and one LevelBreak order on another symbol and a manual order. Returns the ids the family owns.
    private static (long[] Own, long[] All) Orders(ExecutionHarness h, TradeFamily family)
    {
        long level = Order(h, L(Level));
        long levelSell = Order(h, L(LevelSell));
        long night = Order(h, L(Night));
        long range = Order(h, L(Range));
        long zone = Order(h, L(ExecutionData.BuyZone));
        long unreadable = Order(h, "ZFVG|v1|" + ExecutionData.Symbol);
        long otherSymbol = Order(h, L(Level, "GBPUSD"), "GBPUSD");
        long manual = Order(h, "manual " + Level);
        long[] own = family switch
        {
            TradeFamily.LevelBreak => new[] { level, levelSell },
            TradeFamily.Overnight => new[] { night },
            _ => new[] { range, zone, unreadable },
        };
        return (own, new[] { level, levelSell, night, range, zone, unreadable, otherSymbol, manual });
    }

    private static (long[] Own, long[] All) Positions(ExecutionHarness h, TradeFamily family, double? stop = 1.0823)
    {
        long level = Position(h, L(Level), stop: stop);
        long levelSell = Position(h, L(LevelSell), stop: stop);
        long night = Position(h, L(Night), stop: stop);
        long range = Position(h, L(Range), stop: stop);
        long zone = Position(h, L(ExecutionData.BuyZone), stop: stop);
        long unreadable = Position(h, "ZFVG|v1|" + ExecutionData.Symbol, stop: stop);
        long otherSymbol = Position(h, L(Level, "GBPUSD"), "GBPUSD", stop);
        long manual = Position(h, "manual " + Level, stop: stop);
        long[] own = family switch
        {
            TradeFamily.LevelBreak => new[] { level, levelSell },
            TradeFamily.Overnight => new[] { night },
            _ => new[] { range, zone, unreadable },
        };
        return (own, new[] { level, levelSell, night, range, zone, unreadable, otherSymbol, manual });
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [MemberData(nameof(Families))]
    public void CancelEntryOrders_CancelsOnlyTheOrdersOfTheInstancesFamily(TradeFamily family)
    {
        ExecutionHarness h = Harness();
        (long[] own, long[] all) = Orders(h, family);

        IReadOnlyList<TradeAction> actions = Manager(h, family).CancelEntryOrders("halted");

        Assert.Equal(own, actions.Select(action => action.Id).ToArray());
        Assert.All(actions, action => Assert.Equal(TradeActionOutcome.Cancelled, action.Outcome));
        Assert.Equal(all.Except(own).ToArray(), h.Broker.GetPendingOrders().Select(o => o.Id).OrderBy(id => id).ToArray());
        Assert.Equal(own, h.Broker.Requests.Select(request => request.TargetId!.Value).ToArray());
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [MemberData(nameof(Families))]
    public void FridayClose_CancelsAndClosesOnlyTheTradesOfTheInstancesFamily(TradeFamily family)
    {
        ExecutionHarness h = Harness();
        (long[] ownOrders, long[] allOrders) = Orders(h, family);
        (long[] ownPositions, long[] allPositions) = Positions(h, family);

        // Friday 2026-01-16 20:00 UTC is given as the server time; the broker's clock stays, so that the test orders do not expire.
        DateTime friday = ExecutionData.At(16, 20, 0);
        TradeManager manager = Manager(h, family);
        Assert.Empty(manager.FridayClose(friday.AddSeconds(-1.0)));

        IReadOnlyList<TradeAction> actions = manager.FridayClose(friday);

        Assert.Equal(ownOrders.Concat(ownPositions).ToArray(), actions.Select(action => action.Id).ToArray());
        Assert.Equal(allOrders.Except(ownOrders).ToArray(), h.Broker.GetPendingOrders().Select(o => o.Id).OrderBy(id => id).ToArray());
        Assert.Equal(allPositions.Except(ownPositions).ToArray(), h.Broker.GetPositions().Select(p => p.Id).OrderBy(id => id).ToArray());
        Assert.DoesNotContain(h.Broker.Requests, request => !ownOrders.Contains(request.TargetId!.Value) && !ownPositions.Contains(request.TargetId!.Value));
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [MemberData(nameof(Families))]
    public void EnsureProtection_RepairsOnlyThePositionsOfTheInstancesFamily(TradeFamily family)
    {
        ExecutionHarness h = Harness();
        (long[] own, long[] all) = Positions(h, family, stop: null);

        // The comment "c" cannot be read, so an unprotected position of the family is closed at once; the others are not touched.
        IReadOnlyList<TradeAction> actions = Manager(h, family).EnsureProtection();

        Assert.Equal(own, actions.Select(action => action.Id).ToArray());
        Assert.All(actions, action => Assert.Equal(TradeActionOutcome.Closed, action.Outcome));
        Assert.Equal(all.Except(own).ToArray(), h.Broker.GetPositions().Select(p => p.Id).OrderBy(id => id).ToArray());
        Assert.All(h.Broker.Requests, request => Assert.Contains(request.TargetId!.Value, own));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void OrdersOfAnId_AreSeenAndCancelledByTheirOwnFamilyOnly()
    {
        ExecutionHarness h = Harness();
        long level = Order(h, L(Level));
        long night = Order(h, L(Night));

        Assert.True(Manager(h, TradeFamily.LevelBreak).HasPendingOrderOf(Level));
        Assert.False(Manager(h, TradeFamily.Other).HasPendingOrderOf(Level));
        Assert.False(Manager(h, TradeFamily.Overnight).HasPendingOrderOf(Level));
        Assert.Empty(Manager(h, TradeFamily.Other).CancelOrdersOf(Level, "x"));
        Assert.Empty(Manager(h, TradeFamily.LevelBreak).CancelOrdersOf(Night, "x"));
        Assert.Equal(0, h.Broker.WriteRequestCount);

        Assert.Equal(level, Assert.Single(Manager(h, TradeFamily.LevelBreak).CancelOrdersOf(Level, "x")).Id);
        Assert.Equal(night, Assert.Single(h.Broker.GetPendingOrders()).Id);
    }

    // ------------------------------------------------------------------ the timed exit by family

    [Fact]
    [Trait("Req", "EXE-034")]
    public void TimedExit_LevelBreakInstance_ClosesOnlyItsPositionAt1630NewYorkOfTheIdsDate()
    {
        ExecutionHarness h = Harness();
        TimeSpan exit = new LevelBreakParameters().LevelExitNy;
        long mine = Position(h, L(Level));
        long tomorrow = Position(h, L("LL-20260115"));
        long range = Position(h, L(Range));
        long night = Position(h, L(Night));
        long otherSymbol = Position(h, L(Level, "GBPUSD"), "GBPUSD");
        long manual = Position(h, "manual");
        TradeManager manager = Manager(h, TradeFamily.LevelBreak);
        DateTime before = ExecutionData.At(14, 21, 29, 59);
        DateTime at = ExecutionData.At(14, 21, 30);

        Assert.False(manager.RangeExitDue(before, exit));
        Assert.Empty(manager.RangeExit(before, exit));
        Assert.True(manager.RangeExitDue(at, exit));
        h.Broker.AdvanceTo(at);
        TradeAction action = Assert.Single(manager.RangeExit(at, exit));

        Assert.Equal(new TradeAction(mine, TradeActionOutcome.Closed, "level exit"), action);
        Assert.Equal(new[] { tomorrow, range, night, otherSymbol, manual }, h.Broker.GetPositions().Select(p => p.Id).OrderBy(id => id).ToArray());
        Assert.Equal(1, h.Broker.WriteRequestCount);
        Assert.Empty(manager.RangeExit(at.AddMinutes(1.0), exit));
        Assert.False(manager.RangeExitDue(at.AddMinutes(1.0), exit));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void TimedExit_TheSessionRangeAndTheOvernightExit_DoNotCloseALevelBreakPosition()
    {
        ExecutionHarness h = Harness();
        long level = Position(h, L(Level));
        long range = Position(h, L(Range));
        long night = Position(h, L(Night));
        TimeSpan rangeExit = new SessionRangeParameters().ExitNy;
        TimeSpan nightExit = new OvernightParameters().NightExitNy;
        DateTime late = ExecutionData.At(14, 23, 0);
        h.Broker.AdvanceTo(late);

        // The Overnight exit (02:45 New York, 07:45 UTC) and the SessionRange exit (16:30 New York, 21:30 UTC) are both past.
        TradeAction nightAction = Assert.Single(Manager(h, TradeFamily.Overnight).RangeExit(late, nightExit));
        TradeAction rangeAction = Assert.Single(Manager(h, TradeFamily.Other).RangeExit(late, rangeExit));

        Assert.Equal(new TradeAction(night, TradeActionOutcome.Closed, "night exit"), nightAction);
        Assert.Equal(new TradeAction(range, TradeActionOutcome.Closed, "range exit"), rangeAction);
        Assert.Equal(level, Assert.Single(h.Broker.GetPositions()).Id);
        Assert.False(Manager(h, TradeFamily.Other).RangeExitDue(late, rangeExit));
        Assert.False(Manager(h, TradeFamily.Overnight).RangeExitDue(late, nightExit));
        Assert.True(Manager(h, TradeFamily.LevelBreak).RangeExitDue(late, new LevelBreakParameters().LevelExitNy));
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData("LH-20260312", 2026, 3, 12, 20, 30)]
    [InlineData("LL-20260306", 2026, 3, 6, 21, 30)]
    [InlineData("LH-20261102", 2026, 11, 2, 21, 30)]
    [InlineData("LL-20261030", 2026, 10, 30, 20, 30)]
    public void TimedExitDue_SummerAndWinterDates_ExactlyFromTheExitInstant(string id, int year, int month, int day, int hour, int minute)
    {
        ExecutionHarness h = Harness();
        Position(h, L(id));
        TradeManager manager = Manager(h, TradeFamily.LevelBreak);
        var exitUtc = new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc);

        Assert.False(manager.RangeExitDue(exitUtc.AddSeconds(-1.0), new LevelBreakParameters().LevelExitNy));
        Assert.True(manager.RangeExitDue(exitUtc, new LevelBreakParameters().LevelExitNy));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void TimedExit_CloseRejected_CloseFailedAlertedAndTriedAgainNextTime()
    {
        ExecutionHarness h = Harness();
        TimeSpan exit = new LevelBreakParameters().LevelExitNy;
        long mine = Position(h, L(Level));
        TradeManager manager = Manager(h, TradeFamily.LevelBreak);
        DateTime at = ExecutionData.At(14, 21, 30);
        h.Broker.AdvanceTo(at);
        h.Broker.Script(BrokerCall.Close, BrokerFault.Rejected, "Busy");

        Assert.Equal(new TradeAction(mine, TradeActionOutcome.CloseFailed, "level exit"), Assert.Single(manager.RangeExit(at, exit)));
        Assert.Equal(1, h.Events.AlertsOf(AlertKind.CloseFailed));
        Assert.Equal(new TradeAction(mine, TradeActionOutcome.Closed, "level exit"), Assert.Single(manager.RangeExit(at.AddMinutes(1.0), exit)));
        Assert.Empty(h.Broker.GetPositions());
    }

    // ------------------------------------------------------------------ the safety actions

    [Theory]
    [Trait("Req", "EXE-034")]
    [MemberData(nameof(Families))]
    public void WeekendClose_ActsOnTheInstancesFamilyOnly_TheEmergencyCloseOnEveryBotTrade(TradeFamily family)
    {
        ExecutionHarness h = Harness();
        h.Broker.SetSymbol(RiskData.GbpUsd);
        (long[] ownOrders, long[] allOrders) = Orders(h, family);
        (long[] ownPositions, long[] allPositions) = Positions(h, family);
        SafetyActions safety = Safety(h, family);

        Assert.True(safety.HasSymbolExposure());
        IReadOnlyList<TradeAction> weekend = safety.CloseSymbolTrades("weekend close");

        Assert.Equal(ownOrders.Concat(ownPositions).ToArray(), weekend.Select(action => action.Id).ToArray());
        Assert.False(safety.HasSymbolExposure());
        Assert.Equal(allOrders.Except(ownOrders).ToArray(), h.Broker.GetPendingOrders().Select(o => o.Id).OrderBy(id => id).ToArray());
        Assert.Equal(allPositions.Except(ownPositions).ToArray(), h.Broker.GetPositions().Select(p => p.Id).OrderBy(id => id).ToArray());

        // The emergency close of the account is not limited to a family or a symbol: every bot trade goes, the manual ones stay.
        safety.CloseAllBotTrades("emergency guard");

        Assert.Equal(new[] { allOrders[^1] }, h.Broker.GetPendingOrders().Select(o => o.Id).ToArray());
        Assert.Equal(new[] { allPositions[^1] }, h.Broker.GetPositions().Select(p => p.Id).ToArray());
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void HasSymbolExposure_OnlyAnotherFamilysTradeOnTheSymbol_False()
    {
        ExecutionHarness h = Harness();
        Position(h, L(Night));
        Order(h, L(Range));

        Assert.False(Safety(h, TradeFamily.LevelBreak).HasSymbolExposure());
        Assert.True(Safety(h, TradeFamily.Overnight).HasSymbolExposure());
        Assert.True(Safety(h, TradeFamily.Other).HasSymbolExposure());
        Assert.True(new SafetyActions(ExecutionData.Symbol, ExecutionData.ExecutionDefaults, h.Broker, h.Counter, h.Events).HasSymbolExposure());
        Assert.Empty(Safety(h, TradeFamily.LevelBreak).CloseSymbolTrades("weekend close"));
        Assert.Equal(0, h.Broker.WriteRequestCount);
    }

    // ------------------------------------------------------------------ one trade slot for each instance (EXE-034 (d))

    // Caps off, as the cBot defaults have them, so that only the slot and the entry counts decide.
    private static readonly RiskParameters CapsOff = ExecutionData.RiskDefaults with { OpenRiskCapEnabled = false, CurrencyCapEnabled = false };

    private static PreTradeFilters Filters(ExecutionHarness h, TradeFamily? family)
    {
        return new PreTradeFilters(ExecutionData.ExecutionDefaults, ExecutionData.SignalDefaults, CapsOff, h.Broker, h.News, h.Events, family: family);
    }

    private static PreTradeResult Evaluate(ExecutionHarness h, TradeFamily? family, Signal signal, bool unresolved = false)
    {
        var context = new PreTradeContext(ExecutionData.Symbol, BotState.Running, Array.Empty<Zone>(), unresolved);
        return Filters(h, family).Evaluate(signal, context);
    }

    private static Signal Stop(string id, SignalKind kind)
    {
        return new Signal(id, Side.Buy, 1.0863, 1.0823, 1.0943, null, ExecutionData.Now, false, 0.004)
        {
            Kind = kind,
            Level = 1.0863,
            ExpiryUtc = Expiry,
        };
    }

    private static Signal SignalOf(TradeFamily family)
    {
        return family switch
        {
            TradeFamily.LevelBreak => Stop("LH-20260115", SignalKind.LevelBreak),
            TradeFamily.Overnight => Stop("ON-20260115", SignalKind.Overnight),
            _ => Stop("RH-20260115", SignalKind.SessionRange),
        };
    }

    private static string OwnLabel(TradeFamily family)
    {
        return family switch
        {
            TradeFamily.LevelBreak => L(Level),
            TradeFamily.Overnight => L(Night),
            _ => L(Range),
        };
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [MemberData(nameof(Families))]
    public void SymbolBusy_TradesOfTheOtherTwoFamiliesOnTheSymbol_DoNotTakeTheInstancesSlot(TradeFamily family)
    {
        ExecutionHarness h = Harness();
        TradeFamily[] others = new[] { TradeFamily.Other, TradeFamily.Overnight, TradeFamily.LevelBreak }.Where(other => other != family).ToArray();
        Position(h, OwnLabel(others[0]));
        Order(h, OwnLabel(others[1]));

        PreTradeResult result = Evaluate(h, family, SignalOf(family));

        Assert.True(result.IsAllowed, result.Skip?.Reason + " " + result.Skip?.Detail);

        // Without a family (the core default) every bot trade of the symbol counts, as before.
        PreTradeResult before = Evaluate(h, null, SignalOf(family));
        Assert.Equal(SkipReason.SymbolBusy, before.Skip!.Reason);
        Assert.Equal(2.0, before.Skip.Measured);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(TradeFamily.LevelBreak, true)]
    [InlineData(TradeFamily.LevelBreak, false)]
    [InlineData(TradeFamily.Overnight, true)]
    [InlineData(TradeFamily.Overnight, false)]
    [InlineData(TradeFamily.Other, true)]
    [InlineData(TradeFamily.Other, false)]
    public void SymbolBusy_AnOrderOrPositionOfTheInstancesOwnFamily_TakesItsSlot(TradeFamily family, bool position)
    {
        // Two instances of the same mode share one slot: the trade of the first blocks the second.
        ExecutionHarness h = Harness();
        if (position)
        {
            Position(h, OwnLabel(family));
        }
        else
        {
            Order(h, OwnLabel(family));
        }

        PreTradeResult result = Evaluate(h, family, SignalOf(family));

        Assert.False(result.IsAllowed);
        Assert.Equal(SkipReason.SymbolBusy, result.Skip!.Reason);
        Assert.Equal(1.0, result.Skip.Measured);
        Assert.Equal("bot positions and orders on the symbol 1", result.Skip.Detail);
        Assert.Equal(0, h.Broker.WriteRequestCount);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData("D-20260114-0400")]
    [InlineData("BH-20260112-2200")]
    [InlineData("RL-20260114")]
    public void SymbolBusy_TheThirdFamily_CountsZoneBreakoutAndRangeTradesAndAnUnreadableLabelTogether(string id)
    {
        ExecutionHarness h = Harness();
        Order(h, L(id));
        Position(h, "ZFVG|v1|" + ExecutionData.Symbol);

        PreTradeResult result = Evaluate(h, TradeFamily.Other, SignalOf(TradeFamily.Other));

        Assert.Equal(SkipReason.SymbolBusy, result.Skip!.Reason);
        Assert.Equal(2.0, result.Skip.Measured);

        // Neither is of the LevelBreak or the Overnight family.
        Assert.True(Evaluate(h, TradeFamily.LevelBreak, SignalOf(TradeFamily.LevelBreak)).IsAllowed);
        Assert.True(Evaluate(h, TradeFamily.Overnight, SignalOf(TradeFamily.Overnight)).IsAllowed);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void SymbolBusy_ATradeOfTheFamilyOnAnotherSymbolOrAManualTrade_DoesNotTakeTheSlot()
    {
        ExecutionHarness h = Harness();
        h.Broker.SetSymbol(RiskData.GbpUsd);
        Order(h, L(Level, "GBPUSD"), "GBPUSD");
        Order(h, "manual " + Level);

        Assert.True(Evaluate(h, TradeFamily.LevelBreak, SignalOf(TradeFamily.LevelBreak)).IsAllowed);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [MemberData(nameof(Families))]
    public void SymbolBusy_AnUnresolvedPlacement_BlocksTheInstanceItself(TradeFamily family)
    {
        ExecutionHarness h = Harness();

        PreTradeResult result = Evaluate(h, family, SignalOf(family), unresolved: true);

        Assert.Equal(SkipReason.SymbolBusy, result.Skip!.Reason);
        Assert.Equal(0.0, result.Skip.Measured);
        Assert.Equal("bot positions and orders on the symbol 0, unresolved placement", result.Skip.Detail);
        Assert.True(Evaluate(h, family, SignalOf(family)).IsAllowed);
    }

    // ------------------------------------------------------------------ the entry count per symbol by family, through the filters (RSK-022)

    private static ClosedTradeInfo EnteredToday(long positionId, string id)
    {
        return new ClosedTradeInfo(positionId, ExecutionData.Symbol, L(id), ExecutionData.At(14, 2, 0), ExecutionData.At(14, 3, 0), 0.0, 0.0, 0.0, 100000.0);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "RSK-022")]
    public void LabelsOf_TheBotLabelsOfTheFamilyAmongPositionsOrdersAndHistoryOfTheSnapshot()
    {
        DateTime today = RiskData.Now.AddHours(-3.0);
        ClosedTradeInfo manual = RiskData.Closed(30, "EURUSD", today, RiskData.Now.AddHours(-2.0), 0.0, 100000.0, "LH-20260101");
        var snapshot = RiskData.Snapshot(
            RiskData.Account(100000.0),
            new[]
            {
                RiskData.Position(9, "EURUSD", Side.Buy, 1000.0, 1.1, 1.098, today, L("LL-20260113")),
                RiskData.Position(10, "EURUSD", Side.Buy, 1000.0, 1.1, 1.098, today, L(Range)),
            },
            new[]
            {
                RiskData.Order(20, "EURUSD", Side.Buy, 1000.0, 1.1, 1.098, today, L(Level)),
                RiskData.Order(21, "EURUSD", Side.Buy, 1000.0, 1.1, 1.098, today, L("ON-20260115")),
            },
            new[]
            {
                RiskData.Closed(1, "EURUSD", today, RiskData.Now.AddHours(-2.0), 0.0, 100000.0, L(Night)),
                RiskData.Closed(2, "EURUSD", today, RiskData.Now.AddHours(-2.0), 0.0, 100000.0, L("LH-20260112")),
                RiskData.Closed(3, "GBPUSD", today, RiskData.Now.AddHours(-2.0), 0.0, 100000.0, L("D-20260113-0800", "GBPUSD")),
                manual,
            });

        IReadOnlySet<string> level = InstanceScope.LabelsOf(TradeFamily.LevelBreak, snapshot);
        IReadOnlySet<string> night = InstanceScope.LabelsOf(TradeFamily.Overnight, snapshot);
        IReadOnlySet<string> other = InstanceScope.LabelsOf(TradeFamily.Other, snapshot);

        // Positions, pending orders and history, bot labels only, in ordinal order.
        Assert.Equal(new[] { L("LH-20260112"), L(Level), L("LL-20260113") }, level.ToArray());
        Assert.Equal(new[] { L(Night), L("ON-20260115") }, night.ToArray());
        Assert.Equal(new[] { L(Range), L("D-20260113-0800", "GBPUSD") }, other.ToArray());
        Assert.Empty(InstanceScope.LabelsOf(TradeFamily.LevelBreak, RiskData.Snapshot(RiskData.Account(100000.0))));
        Assert.Throws<ArgumentNullException>(() => InstanceScope.LabelsOf(TradeFamily.LevelBreak, null!));
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "RSK-022")]
    public void EntryCount_TwoEntriesOfTheOtherFamiliesToday_TheLevelBreakInstancesFirstEntryIsAllowed()
    {
        ExecutionHarness h = Harness();
        h.Broker.AddClosedTrade(EnteredToday(901L, "ON-20260114"));
        h.Broker.AddClosedTrade(EnteredToday(902L, "RH-20260114"));

        Assert.True(Evaluate(h, TradeFamily.LevelBreak, SignalOf(TradeFamily.LevelBreak)).IsAllowed);

        // Without a family the two count for the symbol, as before: the new entry would be the third.
        PreTradeResult before = Evaluate(h, null, SignalOf(TradeFamily.LevelBreak));
        Assert.Equal(SkipReason.SymbolEntryLimitReached, before.Skip!.Reason);
        Assert.Equal(3.0, before.Skip.Measured);
        Assert.Equal(2.0, before.Skip.Limit);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "RSK-022")]
    public void EntryCount_TwoLevelBreakEntriesToday_TheThirdIsSymbolEntryLimitReached_TheOtherInstancesStillEnter()
    {
        ExecutionHarness h = Harness();
        h.Broker.AddClosedTrade(EnteredToday(901L, "LH-20260113"));
        h.Broker.AddClosedTrade(EnteredToday(902L, "LL-20260114"));

        PreTradeResult result = Evaluate(h, TradeFamily.LevelBreak, SignalOf(TradeFamily.LevelBreak));

        Assert.Equal(SkipReason.SymbolEntryLimitReached, result.Skip!.Reason);
        Assert.Equal(3.0, result.Skip.Measured);
        Assert.Equal(2.0, result.Skip.Limit);
        Assert.Equal(ExecutionData.Symbol, result.Skip.Detail);
        Assert.True(Evaluate(h, TradeFamily.Overnight, SignalOf(TradeFamily.Overnight)).IsAllowed);
        Assert.True(Evaluate(h, TradeFamily.Other, SignalOf(TradeFamily.Other)).IsAllowed);
    }
}

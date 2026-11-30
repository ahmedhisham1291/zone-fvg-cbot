using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-034 (a) in the execution layer, with the EURUSD values of <see cref="ExecutionData"/>:
/// server time Wednesday 2026-01-14 10:00 UTC (winter, so 12:00 New York is 17:00 UTC), bid
/// 1.0858, ask 1.0859, spread 0.0001, MinStopPips 12, MaxStopAtr 2.0. The LevelBreak buy
/// LH-20260114 has the entry 1.0863 (the level high), the stop 1.0823 (2.0 x ATR(H4) 0.0020 = 40
/// pips) and the target 1.0943; its order is a buy stop at 1.0863 + 0.0001 = 1.0864, so 41 pips of
/// risk, more than 2.0 x ATR(H4): the largest-stop check does not apply to this kind. The sell
/// LL-20260114 has the entry 1.0767, the stop 1.0807 (1.0808 with the spread) and the target
/// 1.0687. EXE-020, EXE-021 and EXE-023 for this kind are the cases of
/// <c>SessionRangeUnclearPlacementTests</c>: the next bar opens 10:00 and closes 10:15.
/// </summary>
public class LevelBreakExecutionTests
{
    private const string BuyId = "LH-20260114";
    private const string SellId = "LL-20260114";

    private static readonly DateTime NextClose = ExecutionData.At(14, 10, 15);

    private static readonly DateTime Expiry = ExecutionData.At(14, 17, 0);

    private static Signal LevelBuy(DateTime? expiryUtc = null, double? level = 1.0863, double atrH4 = 0.002, double stop = 1.0823, bool fromReplay = false, DateTime? closeUtc = null)
    {
        return new Signal(BuyId, Side.Buy, 1.0863, stop, 1.0943, null, closeUtc ?? ExecutionData.Now, fromReplay, atrH4)
        {
            Kind = SignalKind.LevelBreak,
            Level = level,
            ExpiryUtc = expiryUtc ?? Expiry,
        };
    }

    private static Signal LevelSell(double stop = 1.0807, double atrH4 = 0.002)
    {
        return new Signal(SellId, Side.Sell, 1.0767, stop, 1.0687, null, ExecutionData.Now, false, atrH4)
        {
            Kind = SignalKind.LevelBreak,
            Level = 1.0767,
            ExpiryUtc = Expiry,
        };
    }

    private static ExecutionHarness Harness(string news = ExecutionData.QuietNews, DateTime? now = null, bool sell = false)
    {
        SymbolInfo quote = sell ? ExecutionData.SellQuote() : ExecutionData.BuyQuote();
        return new ExecutionHarness(ExecutionHarness.DefaultBroker(quote, now), news);
    }

    private static void SetQuote(ExecutionHarness h, double bid, double ask)
    {
        h.Broker.SetSymbol(h.Broker.Symbol(ExecutionData.Symbol) with { Bid = bid, Ask = ask });
    }

    // ------------------------------------------------------------------ the order

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Buy_Allowed_ABuyStopWithTheSpreadOnTheEntryTheLabelAndTheSignalsExpiry()
    {
        ExecutionHarness h = Harness();

        PlannedOrder order = h.OrderOf(LevelBuy());

        Assert.Equal(EntryOrderType.Stop, order.EntryType);
        Assert.Equal(Side.Buy, order.Side);
        Assert.Equal(1.0864, order.Entry, 9);
        Assert.Equal(1.0823, order.StopLoss, 9);
        Assert.Equal(1.0943, order.TakeProfit, 9);
        Assert.Equal(41.0, order.StopPips, 6);
        Assert.Equal(Expiry, order.ExpiryUtc);
        Assert.Equal("ZFVG|v1|EURUSD|LH-20260114", order.Label);

        // 0.5% of 100,000 = 500 over 41 pips at 0.0001 per unit: 121,951 units, rounded down to the step 1,000.
        Assert.Equal(121000.0, order.VolumeUnits);
        Assert.Equal(496.10, order.RiskMoney, 6);

        PlaceResult placed = h.Orders.TryPlace(order);
        Assert.Equal(PlaceOutcome.Placed, placed.Outcome);
        BrokerRequest request = Assert.Single(h.Broker.Requests);
        Assert.Null(request.Order);
        Assert.Equal(order.ToStopRequest(), request.StopOrder);
        PendingOrderInfo pending = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(Expiry, pending.ExpiryUtc);
        Assert.Equal(1.0823, pending.StopLoss!.Value, 9);
        Assert.Equal(1.0943, pending.TakeProfit!.Value, 9);
        ScenarioAssert.Global(h.Broker);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Sell_Allowed_ASellStopWithTheSpreadOnTheStop()
    {
        ExecutionHarness h = Harness(sell: true);

        PlannedOrder order = h.OrderOf(LevelSell());

        Assert.Equal(EntryOrderType.Stop, order.EntryType);
        Assert.Equal(Side.Sell, order.Side);
        Assert.Equal(1.0767, order.Entry, 9);
        Assert.Equal(1.0808, order.StopLoss, 9);
        Assert.Equal(1.0687, order.TakeProfit, 9);
        Assert.Equal(41.0, order.StopPips, 6);
        Assert.Equal(Expiry, order.ExpiryUtc);
        Assert.Equal("ZFVG|v1|EURUSD|LL-20260114", order.Label);
        Assert.Equal(PlaceOutcome.Placed, h.Orders.TryPlace(order).Outcome);
        Assert.Equal(Side.Sell, Assert.Single(h.Broker.Requests).StopOrder!.Side);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Filters_WithLevelBreakParameters_CommentCarriesTheLevelBreakHash()
    {
        ExecutionHarness h = Harness();
        var filters = new PreTradeFilters(ExecutionData.ExecutionDefaults, ExecutionData.SignalDefaults, ExecutionData.RiskDefaults, h.Broker, h.News, h.Events, levelBreak: new LevelBreakParameters());
        var context = new PreTradeContext(ExecutionData.Symbol, BotState.Running, Array.Empty<Zone>(), false);

        PreTradeResult result = filters.Evaluate(LevelBuy(), context);

        Assert.True(result.IsAllowed);
        Assert.Equal("ddf2d4bb", OrderComment.TryParse(result.Order!.Comment)!.ParameterHash);
        Assert.Equal("ddf2d4bb", filters.ParameterHashValue);
    }

    // ------------------------------------------------------------------ stop bounds

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(0.002)]   // the stop is 2.0 x ATR(H4) plus the spread: 41 pips against a largest stop of 40
    [InlineData(0.0005)]  // far above 2.0 x ATR(H4) = 10 pips
    [InlineData(0.0)]
    public void StopBounds_AStopOf2AtrH4PlusTheSpread_IsPlaced_NoStopTooLargeForThisKind(double atrH4)
    {
        ExecutionHarness buy = Harness();
        ExecutionHarness sell = Harness(sell: true);

        Assert.Equal(41.0, buy.OrderOf(LevelBuy(atrH4: atrH4)).StopPips, 6);
        Assert.Equal(41.0, sell.OrderOf(LevelSell(atrH4: atrH4)).StopPips, 6);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(0.002, 40.0)]
    [InlineData(0.0005, 10.0)]
    public void StopBounds_ASessionRangeSignalWithTheSameLevels_IsStillSkippedAsStopTooLarge(double atrH4, double limitPips)
    {
        ExecutionHarness h = Harness();
        Signal range = LevelBuy(atrH4: atrH4) with { ZoneId = "RH-20260114", Kind = SignalKind.SessionRange };

        SkipRecord skip = h.SkipOf(range);

        Assert.Equal(SkipReason.StopTooLarge, skip.Reason);
        Assert.Equal(41.0, skip.Measured, 6);
        Assert.Equal(limitPips, skip.Limit, 6);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(1.0852, true, 12.0)]   // order entry 1.0864 - 1.0852 = 12.0 pips: exactly MinStopPips
    [InlineData(1.08521, false, 11.9)] // one tick closer: 11.9 pips
    [InlineData(1.08519, true, 12.1)]  // one tick further
    public void StopBounds_Buy_OneTickUnderMinStopPipsIsStopTooSmall_ExactlyAtItIsPlaced(double stop, bool placed, double stopPips)
    {
        ExecutionHarness h = Harness();
        Signal signal = LevelBuy(stop: stop, atrH4: 0.0005);

        if (placed)
        {
            Assert.Equal(stopPips, h.OrderOf(signal).StopPips, 6);
            return;
        }

        SkipRecord skip = h.SkipOf(signal);
        Assert.Equal(SkipReason.StopTooSmall, skip.Reason);
        Assert.Equal(stopPips, skip.Measured, 6);
        Assert.Equal(12.0, skip.Limit, 9);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(1.0778, true, 12.0)]    // order stop 1.0778 + 0.0001 = 1.0779, 12.0 pips above the entry 1.0767
    [InlineData(1.07779, false, 11.9)]  // one tick closer
    [InlineData(1.07781, true, 12.1)]   // one tick further
    public void StopBounds_Sell_OneTickUnderMinStopPipsIsStopTooSmall_ExactlyAtItIsPlaced(double stop, bool placed, double stopPips)
    {
        ExecutionHarness h = Harness(sell: true);
        Signal signal = LevelSell(stop: stop, atrH4: 0.0005);

        if (placed)
        {
            Assert.Equal(stopPips, h.OrderOf(signal).StopPips, 6);
            return;
        }

        SkipRecord skip = h.SkipOf(signal);
        Assert.Equal(SkipReason.StopTooSmall, skip.Reason);
        Assert.Equal(stopPips, skip.Measured, 6);
        Assert.Equal(12.0, skip.Limit, 9);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(0.00041, true)]   // entry 1.08671, stop distance 41.0 pips: the cost 4.1 pips is exactly 10% of it
    [InlineData(0.00042, false)]  // entry 1.08672, stop distance 41.1 pips: the cost 4.2 pips is above 4.11
    public void Cost_SpreadAbove10PercentOfTheStopDistance_IsStillSkippedAsCostTooHigh(double spread, bool placed)
    {
        // MaxSpreadPips is lifted so that only the cost check decides. The signal's stop 1.08261 is 36.9 pips below its
        // entry 1.0863; the spread is added to the buy's entry, so the stop distance of the order is 36.9 pips plus the spread.
        var execution = ExecutionData.ExecutionDefaults with { MaxSpreadPips = 10.0 };
        var h = new ExecutionHarness(ExecutionHarness.DefaultBroker(ExecutionData.Quoted(1.0850, 1.0850 + spread, spread)), execution: execution);
        Signal signal = LevelBuy(stop: 1.08261);

        PreTradeResult result = h.Evaluate(signal);

        Assert.Equal(placed, result.IsAllowed);
        if (!placed)
        {
            Assert.Equal(SkipReason.CostTooHigh, result.Skip!.Reason);
        }
    }

    // ------------------------------------------------------------------ entry already reached

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(1.0863, 1.0864, true)]
    [InlineData(1.0864, 1.0865, true)]
    [InlineData(1.08629, 1.08639, false)]
    public void Buy_AskAtOrAboveTheOrderEntry_EntryAlreadyReached(double bid, double ask, bool reached)
    {
        ExecutionHarness h = Harness();
        SetQuote(h, bid, ask);

        if (reached)
        {
            SkipRecord skip = h.SkipOf(LevelBuy());
            Assert.Equal(SkipReason.EntryAlreadyReached, skip.Reason);
            Assert.Equal(1.0864, skip.Limit, 9);
            Assert.Equal(BuyId, skip.ZoneId);
        }
        else
        {
            Assert.Equal(1.0864, h.OrderOf(LevelBuy()).Entry, 9);
        }
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(1.0767, 1.0768, true)]
    [InlineData(1.0766, 1.0767, true)]
    [InlineData(1.07671, 1.07681, false)]
    public void Sell_BidAtOrBelowTheEntry_EntryAlreadyReached(double bid, double ask, bool reached)
    {
        ExecutionHarness h = Harness(sell: true);
        SetQuote(h, bid, ask);

        if (reached)
        {
            Assert.Equal(SkipReason.EntryAlreadyReached, h.SkipOf(LevelSell()).Reason);
        }
        else
        {
            Assert.Equal(1.0767, h.OrderOf(LevelSell()).Entry, 9);
        }
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Buy_BidOrAskNotUsable_BrokerDataInvalid()
    {
        ExecutionHarness h = Harness();
        SetQuote(h, 0.0, 0.0);

        Assert.Equal(SkipReason.BrokerDataInvalid, h.SkipOf(LevelBuy()).Reason);
    }

    // ------------------------------------------------------------------ news and expiry

    [Fact]
    [Trait("Req", "EXE-034")]
    public void News_InsideAWindow_NewsWindow()
    {
        ExecutionHarness h = Harness("2026-01-14 10:15,USD,High,Event\n");

        SkipRecord skip = h.SkipOf(LevelBuy());

        Assert.Equal(SkipReason.NewsWindow, skip.Reason);
        Assert.Equal(0, h.Broker.WriteRequestCount);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void News_CalendarDoesNotCoverNow_NewsCalendarUnavailable()
    {
        ExecutionHarness h = Harness("2026-03-04 13:30,USD,High,Event\n");

        Assert.Equal(SkipReason.NewsCalendarUnavailable, h.SkipOf(LevelBuy()).Reason);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void News_ConfirmingBarOverlapsAWindowThatHasEnded_NotASkipForALevelBreakSignal()
    {
        // The 09:20 event makes a window from 08:50 to 09:50: it overlaps the bar 09:45 to 10:00 but not 10:00. No bar is checked for this kind.
        ExecutionHarness h = Harness("2026-01-14 09:20,USD,High,Event\n");

        Assert.Equal(EntryOrderType.Stop, h.OrderOf(LevelBuy()).EntryType);
        Assert.Equal(SkipReason.NewsBreakoutBar, h.SkipOf(ExecutionData.BreakoutBuy()).Reason);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Expiry_ANewsWindowBeforeTheSignalsExpiry_TheOrderEndsAtTheWindowStart()
    {
        // The window of the 16:00 event starts at 15:30, before the expiry 17:00.
        ExecutionHarness h = Harness("2026-01-14 16:00,USD,High,Event\n");

        PlannedOrder order = h.OrderOf(LevelBuy());

        Assert.Equal(ExecutionData.At(14, 15, 30), order.ExpiryUtc);
        Assert.Equal(PlaceOutcome.Placed, h.Orders.TryPlace(order).Outcome);
        Assert.Equal(ExecutionData.At(14, 15, 30), Assert.Single(h.Broker.GetPendingOrders()).ExpiryUtc);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData("10:45", true)]   // the window starts at 10:15: exactly 15 minutes of order life
    [InlineData("10:44", false)]  // 14 minutes
    public void Expiry_LessThan15MinutesToTheNextWindow_ExpiryTooShort(string eventTime, bool placed)
    {
        ExecutionHarness h = Harness("2026-01-14 " + eventTime + ",USD,High,Event\n");

        if (placed)
        {
            Assert.Equal(ExecutionData.At(14, 10, 15), h.OrderOf(LevelBuy()).ExpiryUtc);
            return;
        }

        SkipRecord skip = h.SkipOf(LevelBuy());
        Assert.Equal(SkipReason.ExpiryTooShort, skip.Reason);
        Assert.Equal(14.0, skip.Measured, 6);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [InlineData(15, true)]
    [InlineData(14, false)]
    [InlineData(-1, false)]
    public void Expiry_OrderLifeToTheSignalsOwnExpiry_AtLeast15Minutes(int minutes, bool allowed)
    {
        ExecutionHarness h = Harness();
        Signal signal = LevelBuy(ExecutionData.Now.AddMinutes(minutes));

        if (allowed)
        {
            Assert.Equal(ExecutionData.Now.AddMinutes(minutes), h.OrderOf(signal).ExpiryUtc);
        }
        else
        {
            Assert.Equal(SkipReason.ExpiryTooShort, h.SkipOf(signal).Reason);
        }
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Friday_CapAlreadyPast_SkippedByTheFridayFilter()
    {
        // Friday 2026-01-16 12:00 UTC: the setup's expiry is the Friday cap 12:00, which is now.
        DateTime friday = ExecutionData.At(16, 12, 0);
        ExecutionHarness h = Harness(now: friday);

        SkipRecord skip = h.SkipOf(LevelBuy(friday, closeUtc: friday));

        Assert.Equal(SkipReason.FridayNoEntry, skip.Reason);
        Assert.Equal(0, h.Broker.WriteRequestCount);
    }

    // ------------------------------------------------------------------ the signal's shape

    public static IEnumerable<object?[]> BadInputs()
    {
        yield return new object?[] { "no expiry", LevelBuy() with { ExpiryUtc = null } };
        yield return new object?[] { "local expiry", LevelBuy(DateTime.SpecifyKind(Expiry, DateTimeKind.Local)) };
        yield return new object?[] { "unspecified expiry", LevelBuy(DateTime.SpecifyKind(Expiry, DateTimeKind.Unspecified)) };
        yield return new object?[] { "no level", LevelBuy(level: null) };
        yield return new object?[] { "zero level", LevelBuy(level: 0.0) };
        yield return new object?[] { "NaN level", LevelBuy(level: double.NaN) };
        yield return new object?[] { "gap", LevelBuy() with { Fvg = ExecutionData.Buy().Fvg } };
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [MemberData(nameof(BadInputs))]
    public void Signal_MissingOrInconsistentValue_IsInvalidSignal(string what, Signal signal)
    {
        ExecutionHarness h = Harness();

        SkipRecord skip = h.SkipOf(signal);

        Assert.True(skip.Reason == SkipReason.InvalidSignal, what);
        Assert.Equal(BuyId, skip.ZoneId);
        Assert.Equal(0, h.Broker.WriteRequestCount);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Signal_FromReplay_NotExecutable()
    {
        ExecutionHarness h = Harness();

        Assert.Equal(SkipReason.SignalFromReplay, h.SkipOf(LevelBuy(fromReplay: true)).Reason);
    }

    // ------------------------------------------------------------------ EXE-022 for the new kind

    [Fact]
    [Trait("Req", "EXE-034")]
    public void TryPlace_LevelBreakWithLimit_NothingSentInvalidSignalAbandoned()
    {
        ExecutionHarness h = Harness();
        PlannedOrder order = h.OrderOf(LevelBuy()) with { EntryType = EntryOrderType.Limit };

        PlaceResult result = h.Orders.TryPlace(order);

        Assert.Equal(PlaceOutcome.Abandoned, result.Outcome);
        Assert.Equal("entry type Limit does not fit signal kind LevelBreak", result.Detail);
        Assert.Equal(0, h.Broker.WriteRequestCount);
        SkipRecord skip = h.Events.Skips[^1];
        Assert.Equal(SkipReason.InvalidSignal, skip.Reason);
        Assert.Equal(BuyId, skip.ZoneId);
    }

    // ------------------------------------------------------------------ unclear placements (EXE-020, EXE-021, EXE-023)

    private static Bar NextBar(double high, double low)
    {
        double middle = (high + low) / 2.0;
        return ExecutionData.M15(ExecutionData.Now, middle, high, low, middle);
    }

    private static ClosedTradeInfo Trade(long positionId, string label)
    {
        return new ClosedTradeInfo(positionId, ExecutionData.Symbol, label, ExecutionData.At(14, 10, 5), ExecutionData.At(14, 10, 10), -100.0, 0.0, 0.0, 99900.0);
    }

    // The placement with an unclear outcome (not applied), through a port whose history can be replaced.
    private static (ExecutionHarness Harness, OrderManager Orders) Unclear(Signal? signal = null, IReadOnlyList<ClosedTradeInfo>? history = null)
    {
        Signal placed = signal ?? LevelBuy();
        ExecutionHarness h = Harness(sell: placed.Side == Side.Sell);
        var port = new SwitchableBroker(h.Broker);
        if (history != null)
        {
            port.History = _ => history;
        }

        var orders = new OrderManager(port, h.Counter, h.Events);
        h.Broker.Script(BrokerCall.Place, BrokerFault.UnclearNotApplied, "Timeout");
        Assert.Equal(PlaceOutcome.Unclear, orders.TryPlace(h.OrderOf(placed)).Outcome);
        Assert.Equal(1, orders.UnresolvedCount);
        h.Broker.AdvanceTo(NextClose);
        return (h, orders);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "EXE-020")]
    [InlineData(1.0862)]
    [InlineData(1.08629)]
    public void Unclear_Buy_NextBarBelowTheSignalEntry_ResentOnceAsAStopOrderWithTheSameExpiry(double high)
    {
        (ExecutionHarness h, OrderManager orders) = Unclear();

        PlaceResult resolved = Assert.Single(orders.ResolvePending(new[] { NextBar(high, 1.0855) }));

        Assert.Equal(PlaceOutcome.Placed, resolved.Outcome);
        Assert.Equal(2, h.Broker.Count(BrokerCall.Place));
        Assert.All(h.Broker.Requests, request => Assert.NotNull(request.StopOrder));
        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal(1.0864, order.EntryPrice, 9);
        Assert.Equal(1.0823, order.StopLoss!.Value, 9);
        Assert.Equal(Expiry, order.ExpiryUtc);
        Assert.Equal(0, orders.UnresolvedCount);
        Assert.Empty(orders.ResolvePending(new[] { NextBar(high, 1.0855) }));
        Assert.Equal(2, h.Broker.Count(BrokerCall.Place));
        ScenarioAssert.Global(h.Broker);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "EXE-020")]
    [InlineData(1.0863)]
    [InlineData(1.08635)]
    public void Unclear_Buy_NextBarReachedTheSignalEntry_NotResent(double high)
    {
        (ExecutionHarness h, OrderManager orders) = Unclear();

        PlaceResult resolved = Assert.Single(orders.ResolvePending(new[] { NextBar(high, 1.0855) }));

        Assert.Equal(PlaceOutcome.Abandoned, resolved.Outcome);
        Assert.Contains("traded through", resolved.Detail, StringComparison.Ordinal);
        Assert.Equal(1, h.Broker.Count(BrokerCall.Place));
        Assert.Empty(h.Broker.GetPendingOrders());
        SkipRecord skip = h.Events.Skips[^1];
        Assert.Equal(SkipReason.UnclearOutcomeNotResent, skip.Reason);
        Assert.Equal(BuyId, skip.ZoneId);
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "EXE-020")]
    [InlineData(1.07671, true)]  // the low stays one tick above the sell entry 1.0767
    [InlineData(1.0767, false)]  // the low reached it
    public void Unclear_Sell_ResentOnlyWhenNoBarReachedTheSignalEntry(double low, bool resent)
    {
        (ExecutionHarness h, OrderManager orders) = Unclear(LevelSell());

        PlaceResult resolved = Assert.Single(orders.ResolvePending(new[] { NextBar(1.0775, low) }));

        Assert.Equal(resent ? PlaceOutcome.Placed : PlaceOutcome.Abandoned, resolved.Outcome);
        Assert.Equal(resent ? 2 : 1, h.Broker.Count(BrokerCall.Place));
        if (resent)
        {
            PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
            Assert.Equal(Side.Sell, order.Side);
            Assert.Equal(1.0767, order.EntryPrice, 9);
            Assert.Equal(1.0808, order.StopLoss!.Value, 9);
        }
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "EXE-020")]
    [InlineData(30, true)]
    [InlineData(29, false)]
    public void Unclear_OrderLifeLeftToTheSignalsOwnExpiry_AtLeast15MinutesForAResend(int minutesAfterTen, bool resent)
    {
        DateTime expiry = ExecutionData.Now.AddMinutes(minutesAfterTen);
        (ExecutionHarness h, OrderManager orders) = Unclear(LevelBuy(expiry));

        PlaceResult resolved = Assert.Single(orders.ResolvePending(new[] { NextBar(1.0862, 1.0855) }));

        Assert.Equal(resent ? PlaceOutcome.Placed : PlaceOutcome.Abandoned, resolved.Outcome);
        Assert.Equal(resent ? 2 : 1, h.Broker.Count(BrokerCall.Place));
        if (!resent)
        {
            Assert.Equal("less than 15 minutes of order life left", resolved.Detail);
        }
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "EXE-021")]
    public void Unclear_ClosedTradeWithTheLabelInTheHistory_PlacedAndNothingResent()
    {
        string label = ExecutionData.Label(BuyId);
        (ExecutionHarness h, OrderManager orders) = Unclear(history: new[] { Trade(901L, ExecutionData.Label("RH-20260114")), Trade(902L, label) });

        PlaceResult resolved = Assert.Single(orders.ResolvePending(new[] { NextBar(1.0862, 1.0855) }));

        Assert.Equal(PlaceOutcome.Placed, resolved.Outcome);
        Assert.Equal("filled and closed as position 902", resolved.Detail);
        Assert.Equal(1, h.Broker.Count(BrokerCall.Place));
        Assert.Empty(h.Broker.GetPendingOrders());
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "EXE-021")]
    public void Unclear_OnlyAnotherFamilysClosedTradeInTheHistory_ResentAsUsual()
    {
        (ExecutionHarness h, OrderManager orders) = Unclear(history: new[] { Trade(901L, ExecutionData.Label("RH-20260114")), Trade(903L, ExecutionData.Label("ON-20260114")) });

        PlaceResult resolved = Assert.Single(orders.ResolvePending(new[] { NextBar(1.0862, 1.0855) }));

        Assert.Equal(PlaceOutcome.Placed, resolved.Outcome);
        Assert.Equal(2, h.Broker.Count(BrokerCall.Place));
    }

    [Theory]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "EXE-023")]
    [InlineData(false)]
    [InlineData(true)]
    public void Unclear_HistoryListWithAMissingEntry_UnclearOutcomeNotResent(bool labelledEntryToo)
    {
        ClosedTradeInfo[] history = labelledEntryToo ? new[] { Trade(902L, ExecutionData.Label(BuyId)), null! } : new ClosedTradeInfo[] { null! };
        (ExecutionHarness h, OrderManager orders) = Unclear(history: history);

        PlaceResult resolved = Assert.Single(orders.ResolvePending(new[] { NextBar(1.0862, 1.0855) }));

        Assert.Equal(PlaceOutcome.Abandoned, resolved.Outcome);
        Assert.Equal("history not available, not resent", resolved.Detail);
        Assert.Equal(1, h.Broker.Count(BrokerCall.Place));
        Assert.Equal(SkipReason.UnclearOutcomeNotResent, h.Events.Skips[^1].Reason);
    }
}

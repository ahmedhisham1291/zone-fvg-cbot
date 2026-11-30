using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-035 (spec 3.11 "Five-hour exit", row BY) in the trade manager, with the EURUSD values of
/// <see cref="ExecutionData"/>: positions are added to a <see cref="FakeBroker"/> at a chosen
/// server time, which is their entry time; the bar close times and the quotes are chosen per test.
/// A LevelBreak buy enters at 1.0864, a sell at 1.0864 too; LevelStaleHours is 5 unless a test
/// says otherwise, so a position that entered at 10:15:00 is examined at the bar closing 15:15.
/// </summary>
public class Exe035LevelStaleTests
{
    private const string Level = "ZFVG|v1|EURUSD|LH-20260114";
    private const string LevelSell = "ZFVG|v1|EURUSD|LL-20260114";
    private const double Entry = 1.0864;

    private static DateTime At(int hour, int minute, int second = 0)
    {
        return ExecutionData.At(14, hour, minute, second);
    }

    private static ExecutionHarness Harness()
    {
        return new ExecutionHarness(ExecutionHarness.DefaultBroker(ExecutionData.Quoted(1.0850, 1.0851)));
    }

    private static TradeManager Manager(ExecutionHarness h, TradeFamily family = TradeFamily.LevelBreak)
    {
        return new TradeManager(ExecutionData.Symbol, ExecutionData.ExecutionDefaults, h.Broker, h.Counter, h.Events, family);
    }

    private static long Position(ExecutionHarness h, DateTime entryUtc, Side side = Side.Buy, string? label = null, double entry = Entry)
    {
        h.Broker.AdvanceTo(entryUtc);
        double stop = side == Side.Buy ? entry - 0.004 : entry + 0.004;
        double target = side == Side.Buy ? entry + 0.008 : entry - 0.008;
        return h.Broker.AddPosition(ExecutionData.Symbol, side, 1000.0, entry, stop, target, label ?? (side == Side.Buy ? Level : LevelSell), "c");
    }

    private static void Quote(ExecutionHarness h, double bid, double ask)
    {
        h.Broker.SetSymbol(ExecutionData.Quoted(bid, ask));
    }

    // ------------------------------------------------------------------ the one-bar window

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(15, 0, false)]
    [InlineData(15, 15, true)]
    [InlineData(15, 30, false)]
    [InlineData(15, 45, false)]
    public void LevelStale_EntryAt101500_ExaminedAtTheBarClosing1515Only(int hour, int minute, bool examined)
    {
        ExecutionHarness h = Harness();
        long id = Position(h, At(10, 15));
        h.Broker.AdvanceTo(At(hour, minute));

        IReadOnlyList<LevelStaleCheck> checks = Manager(h).LevelStale(At(hour, minute), 5.0);

        Assert.Equal(examined ? new[] { id } : Array.Empty<long>(), checks.Select(check => check.Id).ToArray());
        Assert.Equal(examined ? 1 : 0, h.Broker.Count(BrokerCall.Close));
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(15, 15, false)]
    [InlineData(15, 30, true)]
    public void LevelStale_EntryAt101501_ExaminedAtTheBarClosing1530(int hour, int minute, bool examined)
    {
        ExecutionHarness h = Harness();
        long id = Position(h, At(10, 15, 1));
        h.Broker.AdvanceTo(At(hour, minute));

        IReadOnlyList<LevelStaleCheck> checks = Manager(h).LevelStale(At(hour, minute), 5.0);

        Assert.Equal(examined ? new[] { id } : Array.Empty<long>(), checks.Select(check => check.Id).ToArray());
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(0.25, 10, 15, true)] // 10:00 + 15 minutes = 10:15
    [InlineData(0.25, 10, 30, false)]
    [InlineData(24.0, 10, 15, false)] // the bar closing 10:15 the next day comes in its own test below
    public void LevelStale_OtherHours_TheWindowMovesWithThem(double hours, int hour, int minute, bool examined)
    {
        ExecutionHarness h = Harness();
        Position(h, At(10, 0));
        h.Broker.AdvanceTo(At(hour, minute));

        Assert.Equal(examined ? 1 : 0, Manager(h).LevelStale(At(hour, minute), hours).Count);
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    public void LevelStale_24Hours_ExaminedAtTheBarClosingADayLater()
    {
        ExecutionHarness h = Harness();
        long id = Position(h, At(10, 0));
        DateTime bar = ExecutionData.At(15, 10, 0);
        h.Broker.AdvanceTo(bar);

        LevelStaleCheck check = Assert.Single(Manager(h).LevelStale(bar, 24.0));

        Assert.Equal(id, check.Id);
        Assert.Equal(LevelStaleOutcome.Closed, check.Outcome);
    }

    // ------------------------------------------------------------------ losing side by bid and ask

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(1.0863, LevelStaleOutcome.Closed)]
    [InlineData(1.0864, LevelStaleOutcome.Kept)]
    [InlineData(1.0865, LevelStaleOutcome.Kept)]
    [InlineData(1.08639999995, LevelStaleOutcome.Kept)] // below by 5e-11: equal within the tolerance
    public void LevelStale_Buy_ClosedWhenTheBidIsBelowTheEntry(double bid, LevelStaleOutcome expected)
    {
        ExecutionHarness h = Harness();
        long id = Position(h, At(10, 15));
        Quote(h, bid, bid + 0.0001);
        h.Broker.AdvanceTo(At(15, 15));

        LevelStaleCheck check = Assert.Single(Manager(h).LevelStale(At(15, 15), 5.0));

        Assert.Equal(new LevelStaleCheck(id, Side.Buy, At(10, 15), Entry, bid, expected), check);
        Assert.Equal(expected == LevelStaleOutcome.Closed ? 1 : 0, h.Broker.Count(BrokerCall.Close));
        Assert.Equal(expected == LevelStaleOutcome.Closed, h.Broker.GetPositions().Count == 0);
        Assert.Equal(0, h.Events.AlertsOf(AlertKind.CloseFailed));
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(1.0865, LevelStaleOutcome.Closed)]
    [InlineData(1.0864, LevelStaleOutcome.Kept)]
    [InlineData(1.0863, LevelStaleOutcome.Kept)]
    public void LevelStale_Sell_ClosedWhenTheAskIsAboveTheEntry(double ask, LevelStaleOutcome expected)
    {
        ExecutionHarness h = Harness();
        long id = Position(h, At(10, 15), Side.Sell);
        Quote(h, ask - 0.0001, ask);
        h.Broker.AdvanceTo(At(15, 15));

        LevelStaleCheck check = Assert.Single(Manager(h).LevelStale(At(15, 15), 5.0));

        Assert.Equal(new LevelStaleCheck(id, Side.Sell, At(10, 15), Entry, ask, expected), check);
        Assert.Equal(expected == LevelStaleOutcome.Closed ? 1 : 0, h.Broker.Count(BrokerCall.Close));
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    public void LevelStale_KeptAtTheBar_NotExaminedAgainWhenTheBidFallsLater()
    {
        ExecutionHarness h = Harness();
        Position(h, At(10, 15));
        TradeManager manager = Manager(h);
        Quote(h, 1.0870, 1.0871);
        h.Broker.AdvanceTo(At(15, 15));
        Assert.Equal(LevelStaleOutcome.Kept, Assert.Single(manager.LevelStale(At(15, 15), 5.0)).Outcome);

        Quote(h, 1.0800, 1.0801);
        h.Broker.AdvanceTo(At(15, 30));

        Assert.Empty(manager.LevelStale(At(15, 30), 5.0));
        Assert.Empty(Manager(h).LevelStale(At(15, 30), 5.0));
        Assert.Equal(0, h.Broker.Count(BrokerCall.Close));
        Assert.Single(h.Broker.GetPositions());
    }

    // ------------------------------------------------------------------ the quote and the entry price

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void LevelStale_QuoteNotUsable_NothingClosed(double quote)
    {
        ExecutionHarness h = Harness();
        long buy = Position(h, At(10, 15));
        long sell = Position(h, At(10, 15), Side.Sell);
        Quote(h, quote, quote);
        h.Broker.AdvanceTo(At(15, 15));

        IReadOnlyList<LevelStaleCheck> checks = Manager(h).LevelStale(At(15, 15), 5.0);

        Assert.Equal(new[] { buy, sell }, checks.Select(check => check.Id).ToArray());
        Assert.All(checks, check => Assert.Equal(LevelStaleOutcome.PriceUnusable, check.Outcome));
        Assert.Equal(0, h.Broker.Count(BrokerCall.Close));
        Assert.Equal(2, h.Broker.GetPositions().Count);
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(0.0)]
    [InlineData(double.NaN)]
    public void LevelStale_EntryPriceNotUsable_NothingClosed(double entry)
    {
        ExecutionHarness h = Harness();
        h.Broker.AdvanceTo(At(10, 15));
        h.Broker.AddPosition(ExecutionData.Symbol, Side.Buy, 1000.0, entry, 1.08, 1.09, Level, "c");
        h.Broker.AdvanceTo(At(15, 15));

        Assert.Equal(LevelStaleOutcome.PriceUnusable, Assert.Single(Manager(h).LevelStale(At(15, 15), 5.0)).Outcome);
        Assert.Equal(0, h.Broker.Count(BrokerCall.Close));
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    public void LevelStale_NothingDue_TheQuoteIsNotRead()
    {
        ExecutionHarness h = Harness();
        Position(h, At(10, 15));
        h.Broker.AdvanceTo(At(15, 0));
        int before = h.Broker.QueryCount;

        Assert.Empty(Manager(h).LevelStale(At(15, 0), 5.0));

        // One read of the positions; GetSymbol is not called.
        Assert.Equal(before + 1, h.Broker.QueryCount);
    }

    // ------------------------------------------------------------------ the close path

    [Fact]
    [Trait("Req", "EXE-035")]
    public void LevelStale_CloseRefused_AlertedAsAFailedCloseAndNotTriedAgainAtTheNextBar()
    {
        ExecutionHarness h = Harness();
        long id = Position(h, At(10, 15));
        TradeManager manager = Manager(h);
        h.Broker.Script(BrokerCall.Close, BrokerFault.Rejected, "MarketClosed");
        h.Broker.AdvanceTo(At(15, 15));

        LevelStaleCheck check = Assert.Single(manager.LevelStale(At(15, 15), 5.0));

        Assert.Equal(LevelStaleOutcome.CloseFailed, check.Outcome);
        ExecutionAlert alert = Assert.Single(h.Events.Alerts);
        Assert.Equal(AlertKind.CloseFailed, alert.Kind);
        Assert.Contains("position " + id + " (level stale) close Rejected MarketClosed", alert.Message, StringComparison.Ordinal);

        h.Broker.AdvanceTo(At(15, 30));
        Assert.Empty(manager.LevelStale(At(15, 30), 5.0));
        Assert.Equal(1, h.Broker.Count(BrokerCall.Close));

        // The position keeps its stop and target, and the timed exit of the LevelBreak family still closes it.
        PositionInfo kept = Assert.Single(h.Broker.GetPositions());
        Assert.Equal(Entry - 0.004, kept.StopLoss!.Value, 9);
        Assert.Equal(Entry + 0.008, kept.TakeProfit!.Value, 9);
        DateTime exit = NewYorkClock.UtcInTradingDay(new DateTime(2026, 1, 14), new TimeSpan(16, 30, 0));
        h.Broker.AdvanceTo(exit);
        TradeAction closed = Assert.Single(manager.RangeExit(exit, new TimeSpan(16, 30, 0)));
        Assert.Equal(TradeActionOutcome.Closed, closed.Outcome);
        Assert.Equal("level exit", closed.Detail);
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    public void LevelStale_Closed_ClosedByTheBotWithoutAnAlert()
    {
        ExecutionHarness h = Harness();
        h.Broker.ReportExitReasons = true;
        Position(h, At(10, 15));
        h.Broker.AdvanceTo(At(15, 15));

        Assert.Equal(LevelStaleOutcome.Closed, Assert.Single(Manager(h).LevelStale(At(15, 15), 5.0)).Outcome);

        Assert.Empty(h.Events.Alerts);
        Assert.Equal(TradeExitReason.ClosedByBot, Assert.Single(h.Broker.History).ExitReason);
    }

    // ------------------------------------------------------------------ families, order and the switch

    [Fact]
    [Trait("Req", "EXE-035")]
    public void LevelStale_OtherFamiliesAndSymbols_NeverExamined_OwnPositionsInIdOrder()
    {
        ExecutionHarness h = Harness();
        h.Broker.AdvanceTo(At(10, 15));
        long range = h.Broker.AddPosition(ExecutionData.Symbol, Side.Buy, 1000.0, Entry, 1.08, 1.09, "ZFVG|v1|EURUSD|RH-20260114", "c");
        long night = h.Broker.AddPosition(ExecutionData.Symbol, Side.Buy, 1000.0, Entry, 1.08, 1.09, "ZFVG|v1|EURUSD|ON-20260114", "c");
        long manual = h.Broker.AddPosition(ExecutionData.Symbol, Side.Buy, 1000.0, Entry, 1.08, 1.09, "manual", "c");
        long first = h.Broker.AddPosition(ExecutionData.Symbol, Side.Buy, 1000.0, Entry, 1.08, 1.09, Level, "c");
        long second = h.Broker.AddPosition(ExecutionData.Symbol, Side.Sell, 1000.0, 1.0840, 1.09, 1.08, LevelSell, "c");
        h.Broker.AdvanceTo(At(15, 15));

        IReadOnlyList<LevelStaleCheck> checks = Manager(h).LevelStale(At(15, 15), 5.0);

        Assert.Equal(new[] { first, second }, checks.Select(check => check.Id).ToArray());
        Assert.Equal(new[] { LevelStaleOutcome.Closed, LevelStaleOutcome.Closed }, checks.Select(check => check.Outcome).ToArray());
        Assert.Equal(new[] { range, night, manual }, h.Broker.GetPositions().Select(p => p.Id).OrderBy(id => id).ToArray());
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(TradeFamily.Other)]
    [InlineData(TradeFamily.Overnight)]
    public void LevelStale_AnInstanceOfAnotherFamily_ExaminesNothing(TradeFamily family)
    {
        ExecutionHarness h = Harness();
        h.Broker.AdvanceTo(At(10, 15));
        h.Broker.AddPosition(ExecutionData.Symbol, Side.Buy, 1000.0, Entry, 1.08, 1.09, Level, "c");
        h.Broker.AddPosition(ExecutionData.Symbol, Side.Buy, 1000.0, Entry, 1.08, 1.09, "ZFVG|v1|EURUSD|RH-20260114", "c");
        h.Broker.AddPosition(ExecutionData.Symbol, Side.Buy, 1000.0, Entry, 1.08, 1.09, "ZFVG|v1|EURUSD|ON-20260114", "c");
        h.Broker.AdvanceTo(At(15, 15));

        Assert.Empty(Manager(h, family).LevelStale(At(15, 15), 5.0));
        Assert.Equal(0, h.Broker.Count(BrokerCall.Close));
        Assert.Equal(3, h.Broker.GetPositions().Count);
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(double.NaN)]
    public void LevelStale_HoursNotAboveZero_NothingExamined(double hours)
    {
        ExecutionHarness h = Harness();
        Position(h, At(10, 15));
        h.Broker.AdvanceTo(At(15, 15));

        Assert.Empty(Manager(h).LevelStale(At(15, 15), hours));
        Assert.Equal(0, h.Broker.Count(BrokerCall.Close));
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    public void LevelStale_BarTimeNotUtc_Refused()
    {
        ExecutionHarness h = Harness();

        var exception = Assert.Throws<ArgumentException>(() => Manager(h).LevelStale(new DateTime(2026, 1, 14, 15, 15, 0, DateTimeKind.Unspecified), 5.0));

        Assert.Equal("barCloseUtc", exception.ParamName);
    }

    // ------------------------------------------------------------------ the parameter

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(0.0)]
    [InlineData(5.0)]
    [InlineData(24.0)]
    [InlineData(0.25)]
    public void Validate_FromZeroTo24_Accepted(double hours)
    {
        var parameters = new LevelBreakParameters { LevelStaleHours = hours };

        parameters.Validate();
        parameters.Validate(50);
        Assert.Equal(hours, LevelBreakText.WithStaleHours(new LevelBreakParameters(), hours).LevelStaleHours);
    }

    [Theory]
    [Trait("Req", "EXE-035")]
    [InlineData(-1.0, "-1")]
    [InlineData(24.5, "24.5")]
    [InlineData(double.NaN, "NaN")]
    [InlineData(double.PositiveInfinity, "Infinity")]
    public void Validate_OutOfRange_RefusedNamingLevelStaleHours(double hours, string shown)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new LevelBreakParameters { LevelStaleHours = hours }.Validate());
        var viaText = Assert.Throws<ArgumentOutOfRangeException>(() => LevelBreakText.WithStaleHours(new LevelBreakParameters(), hours));

        Assert.Equal("LevelStaleHours", exception.ParamName);
        Assert.Equal("LevelStaleHours", viaText.ParamName);
        Assert.StartsWith("LevelStaleHours must be a finite number from 0 (off) to 24 but was " + shown + ".", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    public void Parameters_CoreDefaultZero_AndWithStaleHoursKeepsTheOtherValues()
    {
        LevelBreakParameters built = LevelBreakText.Build(20, 20, "18:15", "12:00", "16:30", 2.0);

        Assert.Equal(0.0, new LevelBreakParameters().LevelStaleHours);
        Assert.Equal(0.0, built.LevelStaleHours);
        Assert.Equal(built with { LevelStaleHours = 5.0 }, LevelBreakText.WithStaleHours(built, 5.0));
        Assert.Throws<ArgumentNullException>(() => LevelBreakText.WithStaleHours(null!, 5.0));
    }

    // ------------------------------------------------------------------ the hash

    private const string LevelPart = "LevelLookbackDays=20;LevelTrendFastEma=20;LevelStartNy=18:15:00;LevelLastEntryNy=12:00:00;LevelExitNy=16:30:00;LevelStopAtr=2;";

    [Fact]
    [Trait("Req", "EXE-035")]
    public void Hash_AboveZero_TheFieldAfterLevelStopAtr_0e804c00()
    {
        // Computed with Python's hashlib from this text (script in the pull request of WP47).
        var levelBreak = new LevelBreakParameters { LevelStaleHours = 5.0 };

        string text = ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), levelBreak: levelBreak);

        Assert.EndsWith(LevelPart + "LevelStaleHours=5;", text, StringComparison.Ordinal);
        Assert.Equal("0e804c00", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), levelBreak: levelBreak));
        Assert.EndsWith("LevelStaleHours=0.25;", ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), levelBreak: new LevelBreakParameters { LevelStaleHours = 0.25 }), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "EXE-035")]
    public void Hash_Zero_TheFieldIsNotWritten_ddf2d4bbUnchanged()
    {
        var zero = new LevelBreakParameters { LevelStaleHours = 0.0 };

        Assert.EndsWith(LevelPart, ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), levelBreak: zero), StringComparison.Ordinal);
        Assert.Equal("ddf2d4bb", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), levelBreak: zero));
    }
}

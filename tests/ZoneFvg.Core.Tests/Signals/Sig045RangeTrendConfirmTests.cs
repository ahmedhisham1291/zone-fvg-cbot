using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Signals;
using Data = ZoneFvg.Core.Tests.SessionRangeBotData;
using Trend = ZoneFvg.Core.Tests.SignalEngineRangeTrendTests;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-045 (spec 3.8, row BX of v0.22): with RangeTrendConfirm the SessionRange direction of SIG-042
/// also needs the close of the last closed D1 bar on the side of D1 EMA(RangeTrendFastEma). The
/// engine tests use the bars of <see cref="SignalEngineRangeTrendTests"/>: rising D1 closes,
/// 100.0 - 0.001 x (bars after this one); at the evaluation of 2026-03-04 (08:00 UTC) the last
/// closed D1 bar is the one of 2026-03-03. Its close is about 0.0095 above EMA(20) when left alone,
/// and 99.94, below EMA(20) (about 99.9757) and EMA(20) still above EMA(50), when lowered by 0.05.
/// Every EMA an expectation rests on is computed in the test with the reference formula of
/// <see cref="SignalEngineRangeTrendTests.ReferenceEma"/>, independently of the code under test.
/// </summary>
public class Sig045RangeTrendConfirmTests
{
    private static readonly DateTime D1Start = Data.Utc(2025, 6, 1, 0, 0);

    /// <summary>The D1 bar that opens on 2026-03-03, the last one closed at the evaluation of 2026-03-04.</summary>
    private static readonly DateTime LastBeforeWinter = Data.Utc(2026, 3, 3, 0, 0);

    private static readonly DateTime DayEnd = Data.Utc(2026, 3, 4, 16, 0);

    private static SignalEngine Engine(bool confirm, int fast = 20)
    {
        return new SignalEngine(new SignalParameters(), new SessionRangeParameters { RangeTrendFastEma = fast, RangeTrendConfirm = confirm }, new ExecutionParameters().FridayNoEntryUtc);
    }

    private static List<(FeedBar Input, IReadOnlyList<Signal> Signals)> Run(SignalEngine engine, IEnumerable<FeedBar> feed, bool replay = false)
    {
        var steps = new List<(FeedBar, IReadOnlyList<Signal>)>();
        foreach (FeedBar item in feed)
        {
            steps.Add((item, engine.OnBarClosed(item.TimeFrame, item.Bar, replay).ToArray()));
        }

        return steps;
    }

    private static IEnumerable<FeedBar> Day(Func<DateTime, double> close, bool sell)
    {
        return Trend.WithD1(Trend.D1(D1Start, close, sell), sell, Data.Winter).Feed.Where(item => item.CloseUtc <= DayEnd);
    }

    private static List<double> ClosedCloses(Func<DateTime, double> close)
    {
        return Trend.D1(D1Start, close, false).Where(bar => bar.OpenTimeUtc.AddDays(1.0) <= Data.Evaluation(Data.Winter)).Select(bar => bar.Close).ToList();
    }

    /// <summary>
    /// The EMA(20) of the window that ends one bar before the last closed bar, started where the
    /// window of the last bar starts (4 x 20 closes back): a last close equal to it gives an
    /// EMA(20) equal to that close.
    /// </summary>
    private static double FastBeforeTheLastBar(List<double> closes)
    {
        const int period = 20;
        int last = closes.Count - 1;
        int start = last - (4 * period) + 1;
        double ema = closes.Skip(start).Take(period).Sum() / period;
        double alpha = 2.0 / (period + 1.0);
        for (int i = start + period; i < last; i++)
        {
            ema = (alpha * closes[i]) + ((1.0 - alpha) * ema);
        }

        return ema;
    }

    /// <summary>The rising closes with the close of the last bar before the evaluation set to the EMA(20) before it plus <paramref name="above"/>.</summary>
    private static Func<DateTime, double> CloseAtTheFastEma(double above)
    {
        Func<DateTime, double> rising = Trend.Rising(LastBeforeWinter, 0.0);
        double fast = FastBeforeTheLastBar(ClosedCloses(rising));
        return open => open == LastBeforeWinter ? fast + above : rising(open);
    }

    // ------------------------------------------------------------------ the rule with exact numbers

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(2650.0, 2600.0, 2660.0, Bias.Long)]
    [InlineData(2650.0, 2600.0, 2640.0, Bias.Neutral)]
    [InlineData(2650.0, 2600.0, 2650.0, Bias.Neutral)]
    [InlineData(2600.0, 2650.0, 2590.0, Bias.Short)]
    [InlineData(2600.0, 2650.0, 2610.0, Bias.Neutral)]
    [InlineData(2600.0, 2650.0, 2600.0, Bias.Neutral)]
    public void Confirmed_ExactNumbers_LongShortOrNoSetup(double fast, double slow, double close, Bias expected)
    {
        Bias direction = SignalEngine.Direction(fast, slow);

        Assert.Equal(fast > slow ? Bias.Long : Bias.Short, direction);
        Assert.Equal(expected, SignalEngine.Confirmed(direction, close, fast));
    }

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(Bias.Long, 2650.000000002, Bias.Long)] // 2e-9 above: more than the tolerance 1e-9
    [InlineData(Bias.Long, 2650.0000000005, Bias.Neutral)] // within the tolerance
    [InlineData(Bias.Short, 2649.999999998, Bias.Short)]
    [InlineData(Bias.Short, 2649.9999999995, Bias.Neutral)]
    [InlineData(Bias.Neutral, 2660.0, Bias.Neutral)] // no direction stays no direction
    [InlineData(Bias.Neutral, 2640.0, Bias.Neutral)]
    public void Confirmed_OneToleranceEitherSide_AndNoDirection(Bias direction, double close, Bias expected)
    {
        Assert.Equal(expected, SignalEngine.Confirmed(direction, close, 2650.0));
    }

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(Bias.Long, 2660.0)]
    [InlineData(Bias.Short, 2640.0)]
    public void Confirmed_MissingFastEma_NoSetup(Bias direction, double close)
    {
        Assert.Equal(Bias.Neutral, SignalEngine.Confirmed(direction, close, null));
    }

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Confirmed_CloseNotFinite_NoSetup(double close)
    {
        Assert.Equal(Bias.Neutral, SignalEngine.Confirmed(Bias.Long, close, 2650.0));
        Assert.Equal(Bias.Neutral, SignalEngine.Confirmed(Bias.Short, close, 2650.0));
    }

    // ------------------------------------------------------------------ through the engine

    [Fact]
    [Trait("Req", "SIG-045")]
    public void Data_TheTwoSeries_CloseAboveOrBelowTheFastEmaWhileTheFastIsAboveTheSlow()
    {
        List<double> right = ClosedCloses(Trend.Rising(LastBeforeWinter, 0.0));
        List<double> wrong = ClosedCloses(Trend.Rising(LastBeforeWinter, -0.05));
        int last = right.Count - 1;

        Assert.True(Trend.ReferenceEma(right, last, 20) > Trend.ReferenceEma(right, last, 50) + 0.001);
        Assert.True(right[last] > Trend.ReferenceEma(right, last, 20) + 0.001);
        Assert.True(Trend.ReferenceEma(wrong, last, 20) > Trend.ReferenceEma(wrong, last, 50) + 0.001);
        Assert.True(wrong[last] < Trend.ReferenceEma(wrong, last, 20) - 0.001);
    }

    [Fact]
    [Trait("Req", "SIG-045")]
    public void OnBarClosed_CloseAboveTheFastEma_BuysAsWithoutTheConfirmation()
    {
        SignalEngine on = Engine(true);
        SignalEngine off = Engine(false);

        var withConfirm = Run(on, Day(Trend.Rising(LastBeforeWinter, 0.0), false));
        var without = Run(off, Day(Trend.Rising(LastBeforeWinter, 0.0), false));

        Signal signal = Assert.Single(withConfirm.SelectMany(step => step.Signals));
        Assert.Equal(Data.BuyId(Data.Winter), signal.ZoneId);
        Assert.Equal(Side.Buy, signal.Side);
        Assert.Equal(100.4, signal.Entry, 9);
        Assert.Equal(Data.Evaluation(Data.Winter), signal.ConfirmationCloseUtc);
        Assert.Equal(ExactRecords.Keys(without.SelectMany(step => step.Signals)), ExactRecords.Keys(withConfirm.SelectMany(step => step.Signals)));
        Assert.Equal(Bias.Long, on.RangeDirection);
        Assert.Equal(Bias.Long, on.JournalBias);
    }

    [Fact]
    [Trait("Req", "SIG-045")]
    public void OnBarClosed_CloseBelowTheFastEma_NoSetup_WithoutTheConfirmationTheSameBarsStillBuy()
    {
        SignalEngine on = Engine(true);
        SignalEngine off = Engine(false);

        var withConfirm = Run(on, Day(Trend.Rising(LastBeforeWinter, -0.05), false));
        var without = Run(off, Day(Trend.Rising(LastBeforeWinter, -0.05), false));

        Assert.All(withConfirm, step => Assert.Empty(step.Signals));
        Assert.True(on.IsReady);
        Assert.Null(on.RangeSetup);
        Assert.Equal(Bias.Neutral, on.RangeDirection);
        Assert.Equal(Bias.Neutral, on.JournalBias);

        // SIG-042 alone: the close on the wrong side of the fast EMA still trades.
        Signal signal = Assert.Single(without.SelectMany(step => step.Signals));
        Assert.Equal(Data.BuyId(Data.Winter), signal.ZoneId);
        Assert.Equal(Bias.Long, off.RangeDirection);
    }

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(false)]
    [InlineData(true)]
    public void OnBarClosed_Mirror_SellOrNothing(bool wrongSide)
    {
        SignalEngine on = Engine(true);

        var steps = Run(on, Day(Trend.Rising(LastBeforeWinter, wrongSide ? -0.05 : 0.0), true));

        if (wrongSide)
        {
            Assert.All(steps, step => Assert.Empty(step.Signals));
            Assert.Equal(Bias.Neutral, on.RangeDirection);
            return;
        }

        Signal signal = Assert.Single(steps.SelectMany(step => step.Signals));
        Assert.Equal(Data.SellId(Data.Winter), signal.ZoneId);
        Assert.Equal(Side.Sell, signal.Side);
        Assert.Equal(Data.SellEntry, signal.Entry, 9);
        Assert.Equal(Data.SellStop, signal.Stop, 9);
        Assert.Equal(Data.SellTarget, signal.Target, 9);
        Assert.Equal(Bias.Short, on.RangeDirection);
    }

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(false)]
    [InlineData(true)]
    public void OnBarClosed_CloseEqualToTheFastEma_NoSetup_BuyAndMirror(bool sell)
    {
        Func<DateTime, double> close = CloseAtTheFastEma(0.0);
        List<double> closes = ClosedCloses(close);
        int last = closes.Count - 1;
        double fast = Trend.ReferenceEma(closes, last, 20)!.Value;
        Assert.True(Math.Abs(closes[last] - fast) <= 1e-12);
        Assert.True(fast > Trend.ReferenceEma(closes, last, 50) + 0.001);
        SignalEngine on = Engine(true);
        SignalEngine off = Engine(false);

        var steps = Run(on, Day(close, sell));
        var control = Run(off, Day(close, sell));

        Assert.All(steps, step => Assert.Empty(step.Signals));
        Assert.Null(on.RangeSetup);
        Assert.Equal(Bias.Neutral, on.RangeDirection);
        Assert.Equal(sell ? Side.Sell : Side.Buy, Assert.Single(control.SelectMany(step => step.Signals)).Side);
    }

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(4e-9, true)] // the close is above EMA(20) by 19/21 x 4e-9, about 3.6e-9: more than the tolerance
    [InlineData(1e-9, false)] // by about 0.9e-9: within the tolerance
    public void OnBarClosed_CloseOneToleranceFromTheFastEma_BuyOrNothing(double above, bool buys)
    {
        Func<DateTime, double> close = CloseAtTheFastEma(above);
        List<double> closes = ClosedCloses(close);
        int last = closes.Count - 1;
        double difference = closes[last] - Trend.ReferenceEma(closes, last, 20)!.Value;
        Assert.InRange(difference, (19.0 / 21.0 * above) - 1e-11, (19.0 / 21.0 * above) + 1e-11);

        var steps = Run(Engine(true), Day(close, false));

        Assert.Equal(buys ? 1 : 0, steps.Sum(step => step.Signals.Count));
    }

    [Fact]
    [Trait("Req", "SIG-045")]
    public void OnBarClosed_AFormingD1BarOnTheRightSide_DoesNotRescueTheClosedOne_AndTheRefusedDayGivesNoLaterSetup()
    {
        // D1 bars open at 12:00 UTC here. At the evaluation of 2026-03-04 (08:00 UTC) the last closed bar opened on
        // 2026-03-02 12:00 and its close is lowered by 0.05, below EMA(20). The bar that opened on 2026-03-03 12:00 is
        // still forming then; it closes at 12:00 UTC on 2026-03-04, inside the trading day, far above EMA(20).
        DateTime first = Data.Utc(2025, 6, 1, 12, 0);
        DateTime wrongOpen = Data.Utc(2026, 3, 2, 12, 0);
        DateTime formingOpen = Data.Utc(2026, 3, 3, 12, 0);
        DateTime formingClose = Data.Utc(2026, 3, 4, 12, 0);
        DateTime dayEnd = Data.Utc(2026, 3, 4, 22, 0);
        var nextDay = new DateTime(2026, 3, 5);
        Func<DateTime, double> rising = Trend.Rising(LastBeforeWinter, 0.0);
        List<Bar> d1 = Trend.D1(first, open => rising(open) + (open == wrongOpen ? -0.05 : open == formingOpen ? 0.05 : 0.0), false);
        List<double> atEvaluation = d1.Where(bar => bar.OpenTimeUtc.AddDays(1.0) <= Data.Evaluation(Data.Winter)).Select(bar => bar.Close).ToList();
        List<double> withForming = d1.Where(bar => bar.OpenTimeUtc.AddDays(1.0) <= formingClose).Select(bar => bar.Close).ToList();
        Assert.Equal(wrongOpen, d1[atEvaluation.Count - 1].OpenTimeUtc);
        Assert.True(atEvaluation[^1] < Trend.ReferenceEma(atEvaluation, atEvaluation.Count - 1, 20));
        Assert.True(Trend.ReferenceEma(atEvaluation, atEvaluation.Count - 1, 20) > Trend.ReferenceEma(atEvaluation, atEvaluation.Count - 1, 50));
        Assert.True(withForming[^1] > Trend.ReferenceEma(withForming, withForming.Count - 1, 20));
        SignalEngine engine = Engine(true);

        var steps = new List<(FeedBar Input, IReadOnlyList<Signal> Signals, Bias Direction)>();
        foreach (FeedBar item in Trend.WithD1(d1, false, Data.Winter, nextDay).Feed)
        {
            steps.Add((item, engine.OnBarClosed(item.TimeFrame, item.Bar, false).ToArray(), engine.RangeDirection));
        }

        // The trading day of 2026-03-04: nothing, also after the forming bar has closed and the direction is Long again.
        var day = steps.Where(step => step.Input.CloseUtc <= dayEnd).ToList();
        Assert.All(day, step => Assert.Empty(step.Signals));
        Assert.Equal(Bias.Neutral, Assert.Single(day, step => step.Input.TimeFrame == TimeFrame.M15 && step.Input.CloseUtc == Data.Evaluation(Data.Winter)).Direction);
        Assert.Equal(Bias.Long, Assert.Single(day, step => step.Input.TimeFrame == TimeFrame.D1 && step.Input.CloseUtc == formingClose).Direction);

        // The next trading day is decided by that bar, now closed: a buy.
        Signal next = Assert.Single(steps.Where(step => step.Input.CloseUtc > dayEnd).SelectMany(step => step.Signals));
        Assert.Equal(Data.BuyId(nextDay), next.ZoneId);
        Assert.Equal(Data.Evaluation(nextDay), next.ConfirmationCloseUtc);
    }

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(0.0)]
    [InlineData(-0.05)]
    public void OnBarClosed_Determinism_TwoEnginesGiveTheSameSignals(double change)
    {
        var first = Run(Engine(true), Day(Trend.Rising(LastBeforeWinter, change), false));
        var second = Run(Engine(true), Day(Trend.Rising(LastBeforeWinter, change), false));

        Assert.Equal(ExactRecords.Keys(first.SelectMany(step => step.Signals)), ExactRecords.Keys(second.SelectMany(step => step.Signals)));
    }

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(0.0, 1)]
    [InlineData(-0.05, 0)]
    public void OnBarClosed_ReplayEqualToLive_ApartFromTheReplayFlag(double change, int count)
    {
        SignalEngine live = Engine(true);
        SignalEngine replayed = Engine(true);

        Signal[] fromLive = Run(live, Day(Trend.Rising(LastBeforeWinter, change), false)).SelectMany(step => step.Signals).ToArray();
        Signal[] fromReplay = Run(replayed, Day(Trend.Rising(LastBeforeWinter, change), false), replay: true).SelectMany(step => step.Signals).ToArray();

        Assert.Equal(count, fromLive.Length);
        Assert.All(fromReplay, signal => Assert.True(signal.FromReplay));
        Assert.Equal(ExactRecords.Keys(fromLive), ExactRecords.Keys(fromReplay.Select(signal => signal with { FromReplay = false })));
        Assert.Equal(live.RangeDirection, replayed.RangeDirection);
    }

    [Fact]
    [Trait("Req", "SIG-045")]
    public void OnBarClosed_FastPeriodZeroInTheEngine_TheConfirmationIsNotApplied_TheBiasDecides()
    {
        // BotParameters refuses this pair; the engine alone falls back to the bias of 3.1, as with RangeTrendFastEma 0.
        SignalEngine engine = Engine(true, fast: 0);
        SignalEngine control = Engine(false, fast: 0);

        var steps = Run(engine, Day(Trend.Rising(LastBeforeWinter, -0.05), false));
        var controlSteps = Run(control, Day(Trend.Rising(LastBeforeWinter, -0.05), false));

        Assert.Equal(ExactRecords.Keys(controlSteps.SelectMany(step => step.Signals)), ExactRecords.Keys(steps.SelectMany(step => step.Signals)));
        Assert.Equal(Bias.Neutral, engine.RangeDirection);
    }

    // ------------------------------------------------------------------ validation

    [Fact]
    [Trait("Req", "SIG-045")]
    public void SessionRangeParameters_CoreDefault_False()
    {
        Assert.False(new SessionRangeParameters().RangeTrendConfirm);
        Assert.False(SessionRangeText.Build("19:00", "03:00", "12:00", "16:30", 0.5, 1.0, 20).RangeTrendConfirm);
    }

    [Fact]
    [Trait("Req", "SIG-045")]
    public void Validate_TrueWithRangeTrendFastEmaZero_RefusedNamingRangeTrendConfirm()
    {
        BotParameters parameters = Data.Parameters(newsEnabled: false) with { SessionRange = new SessionRangeParameters { RangeTrendFastEma = 0, RangeTrendConfirm = true } };

        var exception = Assert.Throws<ArgumentException>(() => parameters.Validate(true));

        Assert.Equal("RangeTrendConfirm", exception.ParamName);
        Assert.StartsWith("RangeTrendConfirm may be true only with RangeTrendFastEma above 0", exception.Message, StringComparison.Ordinal);

        // The parameters alone are in range: the pair is checked where both values are known.
        new SessionRangeParameters { RangeTrendFastEma = 0, RangeTrendConfirm = true }.Validate();
    }

    [Theory]
    [Trait("Req", "SIG-045")]
    [InlineData(20, true)]
    [InlineData(2, true)]
    [InlineData(20, false)]
    [InlineData(0, false)]
    public void Validate_OtherPairs_Accepted(int fast, bool confirm)
    {
        BotParameters parameters = Data.Parameters(newsEnabled: false) with { SessionRange = new SessionRangeParameters { RangeTrendFastEma = fast, RangeTrendConfirm = confirm } };

        parameters.Validate(true);

        Assert.Equal(confirm, parameters.SessionRange!.RangeTrendConfirm);
    }

    [Fact]
    [Trait("Req", "SIG-045")]
    public void WithConfirm_SetsTheValueAndKeepsTheOthers()
    {
        SessionRangeParameters built = SessionRangeText.Build("19:00", "03:00", "12:00", "16:30", 0.5, 1.0, 20);

        Assert.Equal(built with { RangeTrendConfirm = true }, SessionRangeText.WithConfirm(built, true));
        Assert.Equal(built, SessionRangeText.WithConfirm(built, false));
        Assert.Throws<ArgumentNullException>(() => SessionRangeText.WithConfirm(null!, true));
    }

    // ------------------------------------------------------------------ the hash

    private const string CanonicalDefaults =
        "BiasTimeFrame=D1;ZoneTimeFrame=H4;BiasEmaPeriod=50;AtrPeriod=14;SwingStrength=3;ImpulseAtrMult=2;"
        + "MaxImpulseBars=3;MaxBaseBars=3;RequireBos=true;MinZoneAtr=0.2;MaxZoneAtr=1.5;MaxZoneAgeBars=120;"
        + "ConfirmWindowBars=16;MinFvgAtr=0.25;EntryLevelPct=50;StopBufferAtr=0.1;RewardRisk=2;"
        + "SessionStartUtc=07:00:00;SessionEndUtc=17:00:00;FridayNoEntryUtc=12:00:00;FridayCloseUtc=20:00:00;"
        + "MaxSpreadPips=1.5;MinStopPips=12;MaxStopAtr=2;CostToRiskMax=0.1;MinFvgSpreadMult=3;MinRoomR=1.5;EntryExpiryBars=8;";

    private const string RangePart =
        "RangeStartNy=19:00:00;RangeEndNy=03:00:00;RangeLastEntryNy=12:00:00;RangeExitNy=16:30:00;RangeMinWidthAtr=0.5;RangeStopAtr=1;";

    [Fact]
    [Trait("Req", "SIG-045")]
    public void Hash_True_TheFieldAfterRangeTrendFastEma_3c8bc103()
    {
        // Computed with Python's hashlib from this text (script in the pull request of WP47).
        var range = new SessionRangeParameters { RangeTrendFastEma = 20, RangeTrendConfirm = true };

        Assert.Equal(CanonicalDefaults + RangePart + "RangeTrendFastEma=20;RangeTrendConfirm=true;", ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), null, range));
        Assert.Equal("3c8bc103", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), null, range));
    }

    [Fact]
    [Trait("Req", "SIG-045")]
    public void Hash_False_EveryExistingSessionRangePinUnchanged()
    {
        Assert.Equal("3f0f30a3", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), null, new SessionRangeParameters { RangeTrendConfirm = false }));
        Assert.Equal("c3c1d46e", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), null, new SessionRangeParameters { RangeTrendFastEma = 20, RangeTrendConfirm = false }));
        Assert.DoesNotContain("RangeTrendConfirm", ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), null, new SessionRangeParameters { RangeTrendFastEma = 20 }), StringComparison.Ordinal);
    }
}

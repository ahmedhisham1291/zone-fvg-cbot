using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Signals;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-044: the signal engine in LevelBreak mode, fed the bars of <see cref="LevelBreakBotData"/>
/// (ATR(H4) 24; rising D1 bars whose last closed high is the level high, or their mirror image;
/// bars until 2026-03-19 00:00 UTC, weekends included). From 2026-03-01 the trading days that end
/// on a Monday to Friday are 2 to 6, 9 to 13 and 16 to 19 March; the engine is ready from
/// 2026-02-21 12:00 UTC (1968 M15 bars from 2026-02-01). New York changes to summer time on
/// Sunday 2026-03-08, so the evaluation bar closes at 23:15 UTC up to the trading day of 6 March
/// and at 22:15 UTC from the trading day of 9 March, and 12:00 New York is 17:00 UTC and then
/// 16:00 UTC.
/// </summary>
public class SignalEngineLevelBreakTests
{
    private static readonly int[] MarchDays = { 2, 3, 4, 5, 6, 9, 10, 11, 12, 13, 16, 17, 18, 19 };

    private static readonly DateTime FromMarch = Data.Utc(2026, 3, 1, 0, 0);

    private static List<Signal> Run(SignalEngine engine, BarSet bars, DateTime fromUtc, bool replay = false)
    {
        var signals = new List<Signal>();
        foreach (FeedBar item in bars.Feed)
        {
            IReadOnlyList<Signal> found = engine.OnBarClosed(item.TimeFrame, item.Bar, replay);
            if (item.CloseUtc >= fromUtc)
            {
                signals.AddRange(found);
            }
        }

        return signals;
    }

    private static DateTime March(int day)
    {
        return new DateTime(2026, 3, day);
    }

    private static int[] Values(IReadOnlyDictionary<TimeFrame, int> bars)
    {
        Assert.Equal(new[] { TimeFrame.D1, TimeFrame.H4, TimeFrame.M15 }, bars.Keys.ToArray());
        return bars.Values.ToArray();
    }

    // 12:00 New York of the trading date, worked out by hand: 17:00 UTC up to 6 March, 16:00 UTC from 9 March; on a Friday the cap 12:00 UTC.
    private static DateTime ExpectedExpiry(int day)
    {
        if (day == 6 || day == 13)
        {
            return Data.Utc(2026, 3, day, 12, 0);
        }

        return Data.Utc(2026, 3, day, day < 8 ? 17 : 16, 0);
    }

    // 18:15 New York of the evening before, worked out by hand: 23:15 UTC up to the trading day of 6 March, 22:15 UTC from that of 9 March.
    private static DateTime ExpectedEvaluation(int day)
    {
        return Data.Utc(2026, 3, day - 1, day < 8 ? 23 : 22, 15);
    }

    // ------------------------------------------------------------------ one signal per trading day

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OnBarClosed_RisingD1_OneBuySignalAtTheLevelHighPerMondayToFridayTradingDay()
    {
        SignalEngine engine = Data.Engine();

        List<Signal> signals = Run(engine, Data.Bars(), FromMarch);

        Assert.Equal(MarchDays.Select(day => Data.BuyId(March(day))).ToArray(), signals.Select(signal => signal.ZoneId).ToArray());
        for (int i = 0; i < MarchDays.Length; i++)
        {
            Signal signal = signals[i];
            double level = 2670.0 - (0.05 * (20 - MarchDays[i]));
            Assert.Equal(SignalKind.LevelBreak, signal.Kind);
            Assert.Equal(Side.Buy, signal.Side);
            Assert.Equal(level, signal.Entry, 9);
            Assert.Equal(level - 48.0, signal.Stop, 9);
            Assert.Equal(level + 96.0, signal.Target, 9);
            Assert.Equal(signal.Entry, signal.Level);
            Assert.Null(signal.Fvg);
            Assert.Equal(24.0, signal.AtrH4, 9);
            Assert.Equal(ExpectedEvaluation(MarchDays[i]), signal.ConfirmationCloseUtc);
            Assert.Equal(ExpectedExpiry(MarchDays[i]), signal.ExpiryUtc);
            Assert.Equal(new TimeSpan(18, 15, 0), NewYorkClock.ToNewYork(signal.ConfirmationCloseUtc).TimeOfDay);
            Assert.False(signal.FromReplay);
            Assert.Null(signal.Swept);
            Assert.Null(signal.TargetSource);
        }

        // 11 March: the D1 bar of 9 March is the last one closed at 22:15 UTC on 10 March; its high is 2649.55 + 20.
        Signal eleventh = signals[7];
        Assert.Equal("LH-20260311", eleventh.ZoneId);
        Assert.Equal(2669.55, eleventh.Entry, 9);
        Assert.Equal(2621.55, eleventh.Stop, 9);
        Assert.Equal(2765.55, eleventh.Target, 9);
        Assert.Equal(Data.Utc(2026, 3, 10, 22, 15), eleventh.ConfirmationCloseUtc);
        Assert.Equal(Data.Utc(2026, 3, 11, 16, 0), eleventh.ExpiryUtc);

        Assert.Empty(engine.Zones);
        Assert.Null(engine.RangeSetup);
        Assert.Null(engine.NightSetup);
        Assert.Null(engine.LastRangeVoid);
        Assert.Equal("LH-20260319", engine.LevelSetup!.Id);
        Assert.Equal(Bias.Long, engine.LevelDirection);
        Assert.Equal(Bias.Long, engine.JournalBias);
        Assert.Equal(Bias.Neutral, engine.RangeDirection);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OnBarClosed_FallingD1_OneSellSignalAtTheLevelLowPerTradingDay()
    {
        SignalEngine engine = Data.Engine();

        List<Signal> signals = Run(engine, Data.Bars(falling: true), FromMarch);

        Assert.Equal(MarchDays.Select(day => Data.SellId(March(day))).ToArray(), signals.Select(signal => signal.ZoneId).ToArray());
        for (int i = 0; i < MarchDays.Length; i++)
        {
            Signal signal = signals[i];
            double level = 2630.0 + (0.05 * (20 - MarchDays[i]));
            Assert.Equal(SignalKind.LevelBreak, signal.Kind);
            Assert.Equal(Side.Sell, signal.Side);
            Assert.Equal(level, signal.Entry, 9);
            Assert.Equal(level + 48.0, signal.Stop, 9);
            Assert.Equal(level - 96.0, signal.Target, 9);
            Assert.Equal(signal.Entry, signal.Level);
            Assert.Equal(ExpectedEvaluation(MarchDays[i]), signal.ConfirmationCloseUtc);
            Assert.Equal(ExpectedExpiry(MarchDays[i]), signal.ExpiryUtc);
        }

        Signal eleventh = signals[7];
        Assert.Equal("LL-20260311", eleventh.ZoneId);
        Assert.Equal(2630.45, eleventh.Entry, 9);
        Assert.Equal(2678.45, eleventh.Stop, 9);
        Assert.Equal(2534.45, eleventh.Target, 9);
        Assert.Equal(Bias.Short, engine.LevelDirection);
        Assert.Equal(Bias.Short, engine.JournalBias);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OnBarClosed_MirroredBars_GiveTheMirroredSignals()
    {
        List<Signal> buys = Run(Data.Engine(), Data.Bars(), FromMarch);
        List<Signal> sells = Run(Data.Engine(), Data.Bars(falling: true), FromMarch);

        Assert.Equal(buys.Count, sells.Count);
        Assert.NotEmpty(buys);
        for (int i = 0; i < buys.Count; i++)
        {
            Assert.Equal("LH-" + buys[i].ZoneId.Substring(3), buys[i].ZoneId);
            Assert.Equal("LL-" + buys[i].ZoneId.Substring(3), sells[i].ZoneId);
            Assert.Equal(Side.Buy, buys[i].Side);
            Assert.Equal(Side.Sell, sells[i].Side);
            Assert.Equal(Data.Mirror - buys[i].Entry, sells[i].Entry, 9);
            Assert.Equal(Data.Mirror - buys[i].Stop, sells[i].Stop, 9);
            Assert.Equal(Data.Mirror - buys[i].Target, sells[i].Target, 9);
            Assert.Equal(buys[i].ConfirmationCloseUtc, sells[i].ConfirmationCloseUtc);
            Assert.Equal(buys[i].ExpiryUtc, sells[i].ExpiryUtc);
            Assert.Equal(buys[i].AtrH4, sells[i].AtrH4, 9);
        }
    }

    // ------------------------------------------------------------------ determinism, replay, warm-up

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OnBarClosed_SameBarsTwice_BitIdenticalSignals_AndReplayEqualsLive()
    {
        BarSet bars = Data.Bars();

        List<Signal> first = Run(Data.Engine(), bars, DateTime.MinValue);
        List<Signal> second = Run(Data.Engine(), bars, DateTime.MinValue);
        List<Signal> replayed = Run(Data.Engine(), bars, DateTime.MinValue, replay: true);

        Assert.NotEmpty(first);
        Assert.Equal(ExactRecords.Keys(first), ExactRecords.Keys(second));
        Assert.Equal(first, second);
        Assert.All(replayed, signal => Assert.True(signal.FromReplay));
        Assert.Equal(first, replayed.Select(signal => signal with { FromReplay = false }).ToList());
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OnBarClosed_BeforeTheEngineIsReady_NoSignal_TheFirstIsTheTradingDayOf23February()
    {
        SignalEngine engine = Data.Engine();

        List<Signal> signals = Run(engine, Data.Bars(), DateTime.MinValue);

        // Ready on Saturday 2026-02-21 12:00 UTC; the next evaluation bar closes on Sunday 2026-02-22 at 23:15 UTC.
        Assert.Equal("LH-20260223", signals[0].ZoneId);
        Assert.Equal(Data.Utc(2026, 2, 22, 23, 15), signals[0].ConfirmationCloseUtc);
        Assert.DoesNotContain(signals, signal => signal.ConfirmationCloseUtc < Data.Utc(2026, 2, 21, 12, 0));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OnBarClosed_EvaluationBarWhileNotReady_TheDayIsUsedUp()
    {
        // The M15 bars start on 2026-03-10 00:00 UTC, so the engine is far from ready at the evaluation of 11 March.
        BarSet all = Data.Bars();
        var bars = new BarSet(all.D1, all.H4, all.M15.Where(bar => bar.OpenTimeUtc >= Data.Utc(2026, 3, 10, 0, 0)).ToList());
        SignalEngine engine = Data.Engine();
        var setups = new List<string?>();
        var signals = new List<Signal>();
        foreach (FeedBar item in bars.Feed.Where(item => item.CloseUtc <= Data.Utc(2026, 3, 11, 20, 0)))
        {
            signals.AddRange(engine.OnBarClosed(item.TimeFrame, item.Bar, false));
            setups.Add(engine.LevelSetup?.Id);
        }

        Assert.Empty(signals);
        Assert.False(engine.IsReady);
        Assert.Contains("LH-20260311", setups);
        Assert.Equal("LH-20260311", engine.LevelSetup!.Id);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OnBarClosed_WithoutH4Bars_NoSetupAndNoSignal()
    {
        BarSet all = Data.Bars();
        var bars = new BarSet(all.D1, Array.Empty<Bar>(), all.M15);
        SignalEngine engine = Data.Engine();

        // ATR(H4) is missing, so the tracker gives no setup, and the engine is never ready (fail closed).
        Assert.Empty(Run(engine, bars, DateTime.MinValue));
        Assert.Null(engine.LevelSetup);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Warmup_Defaults_201D1_248H4_1968M15_AndTheD1BarsOfTheLevels()
    {
        SignalEngine engine = Data.Engine();

        Assert.Equal(new[] { 201, 248, 1968 }, Values(engine.WarmupBars));
        Assert.Equal(new[] { 201, 248, 1968 }, Values(WarmupCalculator.For(new SignalParameters(), null, null, null, null, new LevelBreakParameters())));
        Assert.Equal(Values(WarmupCalculator.For(new SignalParameters())), Values(engine.WarmupBars));
        Assert.Equal(Values(WarmupCalculator.For(new SignalParameters(), null, null, null, null)), Values(WarmupCalculator.For(new SignalParameters(), null, null, null, null, null)));

        // D1 is the larger of 4 x BiasEmaPeriod + 1 and LevelLookbackDays; M15 covers at least one trading day (100 bars).
        var small = new SignalParameters { BiasEmaPeriod = 5, MaxZoneAgeBars = 1 };
        var level = new LevelBreakParameters { LevelTrendFastEma = 2 };
        Assert.Equal(new[] { 21, 129, 64 }, Values(WarmupCalculator.For(small, null, null, null, null, null)));
        Assert.Equal(new[] { 21, 129, 100 }, Values(WarmupCalculator.For(small, null, null, null, null, level)));
        Assert.Equal(new[] { 21, 129, 100 }, Values(WarmupCalculator.For(small, null, null, null, null, level with { LevelLookbackDays = 21 })));
        Assert.Equal(new[] { 22, 129, 100 }, Values(WarmupCalculator.For(small, null, null, null, null, level with { LevelLookbackDays = 22 })));
        Assert.Equal(new[] { 100, 129, 100 }, Values(WarmupCalculator.For(small, null, null, null, null, level with { LevelLookbackDays = 100 })));
        Assert.Equal(new[] { 201, 248, 1968 }, Values(WarmupCalculator.For(new SignalParameters(), null, null, null, null, new LevelBreakParameters { LevelLookbackDays = 100 })));

        var store = new BarStore(small, null, null, null, null, level with { LevelLookbackDays = 100 });
        Assert.Equal(new[] { 100, 129, 100 }, Values(store.WarmupBars));
        Assert.Equal(100 + BarStore.CapacityMargin, store.Capacity(TimeFrame.D1));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Engine_LevelBreakParametersNullOrInvalidOrWithAnotherMode_Refused()
    {
        TimeSpan friday = new ExecutionParameters().FridayNoEntryUtc;

        Assert.Throws<ArgumentNullException>(() => SignalEngine.WithLevelBreak(new SignalParameters(), null!, friday));
        Assert.Throws<ArgumentNullException>(() => SignalEngine.WithLevelBreak(null!, new LevelBreakParameters(), friday));
        Assert.Equal("LevelTrendFastEma", Assert.Throws<ArgumentOutOfRangeException>(() => SignalEngine.WithLevelBreak(new SignalParameters(), new LevelBreakParameters { LevelTrendFastEma = 50 }, friday)).ParamName);
        Assert.Equal("LevelTrendFastEma", Assert.Throws<ArgumentOutOfRangeException>(() => SignalEngine.WithLevelBreak(new SignalParameters { BiasEmaPeriod = 20 }, new LevelBreakParameters(), friday)).ParamName);
        Assert.Equal("LevelStopAtr", Assert.Throws<ArgumentOutOfRangeException>(() => SignalEngine.WithLevelBreak(new SignalParameters(), new LevelBreakParameters { LevelStopAtr = 0.0 }, friday)).ParamName);
        Assert.Equal("fridayNoEntryUtc", Assert.Throws<ArgumentOutOfRangeException>(() => SignalEngine.WithLevelBreak(new SignalParameters(), new LevelBreakParameters(), TimeSpan.FromHours(24.0))).ParamName);

        var level = new LevelBreakParameters();
        Assert.Equal("levelBreak", Assert.Throws<ArgumentException>(() => WarmupCalculator.For(new SignalParameters(), new BreakoutParameters(), null, null, null, level)).ParamName);
        Assert.Equal("levelBreak", Assert.Throws<ArgumentException>(() => WarmupCalculator.For(new SignalParameters(), null, new SessionRangeParameters(), null, null, level)).ParamName);
        Assert.Equal("levelBreak", Assert.Throws<ArgumentException>(() => WarmupCalculator.For(new SignalParameters(), null, null, new ChochParameters(), null, level)).ParamName);
        Assert.Equal("levelBreak", Assert.Throws<ArgumentException>(() => WarmupCalculator.For(new SignalParameters(), null, null, null, new OvernightParameters(), level)).ParamName);
        Assert.Throws<ArgumentException>(() => new BarStore(new SignalParameters(), null, null, null, new OvernightParameters(), level));
    }

    // ------------------------------------------------------------------ nothing of this mode in the others

    public static IEnumerable<object[]> OtherModes()
    {
        yield return new object[] { "ZoneFvg" };
        yield return new object[] { "Breakout" };
        yield return new object[] { "SessionRange" };
        yield return new object[] { "Overnight" };
        yield return new object[] { "Choch" };
    }

    private static SignalEngine OtherEngine(string mode)
    {
        return mode switch
        {
            "ZoneFvg" => new SignalEngine(new SignalParameters()),
            "Breakout" => new SignalEngine(new SignalParameters(), new BreakoutParameters()),
            "SessionRange" => new SignalEngine(new SignalParameters(), new SessionRangeParameters(), new ExecutionParameters().FridayNoEntryUtc),
            "Overnight" => SignalEngine.WithOvernight(new SignalParameters(), new OvernightParameters()),
            _ => SignalEngine.WithChoch(new SignalParameters(), new ChochParameters()),
        };
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [MemberData(nameof(OtherModes))]
    public void OnBarClosed_AnyOtherMode_NoLevelBreakSetupSignalOrDirection(string mode)
    {
        SignalEngine engine = OtherEngine(mode);
        var kinds = new SortedSet<SignalKind>();
        var ids = new List<string>();
        bool anySetup = false;
        bool anyDirection = false;
        foreach (FeedBar item in Data.Bars(false, March(10), March(11)).Feed)
        {
            foreach (Signal signal in engine.OnBarClosed(item.TimeFrame, item.Bar, false))
            {
                kinds.Add(signal.Kind);
                ids.Add(signal.ZoneId);
            }

            anySetup |= engine.LevelSetup is not null;
            anyDirection |= engine.LevelDirection != Bias.Neutral;
        }

        Assert.False(anySetup);
        Assert.False(anyDirection);
        Assert.DoesNotContain(SignalKind.LevelBreak, kinds);
        Assert.DoesNotContain(ids, id => id.StartsWith("LH-", StringComparison.Ordinal) || id.StartsWith("LL-", StringComparison.Ordinal));
        Assert.Equal(engine.Bias, engine.JournalBias);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OnBarClosed_LevelBreakMode_NoSignalOfAnotherKindAndNoZone_AlsoOnBarsWithASessionRange()
    {
        SignalEngine engine = Data.Engine();
        var zones = 0;

        var signals = new List<Signal>();
        foreach (FeedBar item in Data.Bars(false, March(10), March(11)).Feed)
        {
            signals.AddRange(engine.OnBarClosed(item.TimeFrame, item.Bar, false));
            zones += engine.Zones.Count;
        }

        Assert.NotEmpty(signals);
        Assert.All(signals, signal => Assert.Equal(SignalKind.LevelBreak, signal.Kind));
        Assert.Equal(0, zones);
        Assert.Null(engine.RangeSetup);
        Assert.Null(engine.NightSetup);
    }

    // ------------------------------------------------------------------ the levels from exactly the last LevelLookbackDays closed D1 bars

    /// <summary>
    /// D1 bars from 2025-06-01 to 2026-03-03 with closes rising (or falling) by 0.05 a day around
    /// 2650, high close + 10 and low close - 10, except: the bar of 2026-02-20 has the high 2700,
    /// the bar of 2026-02-25 the low 2580 (both among the 20 bars of 11 February to 2 March, the
    /// last 20 closed at 23:15 UTC on 3 March), the bar of 2026-02-10 (21 bars back) the high 2750
    /// and the low 2500, and the bar of 2026-03-03, which closes 45 minutes after the evaluation,
    /// the high 2800 and the low 2400. H4 bars (2650, 2654.5, 2645.5, 2650): ATR(H4) 9.
    /// </summary>
    private static BarSet ExactBars(bool falling)
    {
        DateTime first = Data.Utc(2025, 6, 1, 0, 0);
        DateTime last = Data.Utc(2026, 3, 3, 0, 0);
        int count = (int)(last - first).TotalDays + 1;
        var d1 = new List<Bar>();
        for (int i = 0; i < count; i++)
        {
            DateTime open = first.AddDays(i);
            double step = 0.05 * (count - 1 - i);
            double close = falling ? 2650.0 + step : 2650.0 - step;
            double high = close + 10.0;
            double low = close - 10.0;
            if (open == Data.Utc(2026, 2, 20, 0, 0))
            {
                high = 2700.0;
            }
            else if (open == Data.Utc(2026, 2, 25, 0, 0))
            {
                low = 2580.0;
            }
            else if (open == Data.Utc(2026, 2, 10, 0, 0))
            {
                high = 2750.0;
                low = 2500.0;
            }
            else if (open == last)
            {
                high = 2800.0;
                low = 2400.0;
            }

            d1.Add(BarBuilder.One(TimeFrame.D1, open, close, high, low, close));
        }

        var h4 = new List<Bar>();
        for (DateTime open = Data.Utc(2026, 1, 1, 0, 0); open < Data.Utc(2026, 3, 5, 0, 0); open = open.AddHours(4.0))
        {
            h4.Add(BarBuilder.One(TimeFrame.H4, open, 2650.0, 2654.5, 2645.5, 2650.0));
        }

        var m15 = new List<Bar>();
        for (DateTime open = Data.Utc(2026, 2, 1, 0, 0); open < Data.Utc(2026, 3, 5, 0, 0); open = open.AddMinutes(15.0))
        {
            m15.Add(BarBuilder.One(TimeFrame.M15, open, 2650.0, 2651.5, 2648.5, 2650.0));
        }

        return new BarSet(d1, h4, m15);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Levels_HighestHigh2700OfTheLast20ClosedD1Bars_BuyAt2700Stop2682Target2736()
    {
        SignalEngine engine = Data.Engine();

        List<Signal> signals = Run(engine, ExactBars(falling: false), Data.Utc(2026, 3, 3, 0, 0));

        // The higher high 2750 lies 21 bars back, and the bar with the high 2800 closes after the evaluation: neither counts.
        Signal signal = Assert.Single(signals, s => s.ZoneId == "LH-20260304");
        Assert.Equal(Data.Utc(2026, 3, 3, 23, 15), signal.ConfirmationCloseUtc);
        Assert.Equal(2700.0, signal.Entry, 9);
        Assert.Equal(2682.0, signal.Stop, 9);
        Assert.Equal(2736.0, signal.Target, 9);
        Assert.Equal(9.0, signal.AtrH4, 9);
        Assert.Equal(Data.Utc(2026, 3, 4, 17, 0), signal.ExpiryUtc);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Levels_LowestLow2580OfTheLast20ClosedD1Bars_SellAt2580Stop2598Target2544()
    {
        SignalEngine engine = Data.Engine();

        List<Signal> signals = Run(engine, ExactBars(falling: true), Data.Utc(2026, 3, 3, 0, 0));

        // The lower low 2500 lies 21 bars back, and the bar with the low 2400 closes after the evaluation: neither counts.
        Signal signal = Assert.Single(signals, s => s.ZoneId == "LL-20260304");
        Assert.Equal(2580.0, signal.Entry, 9);
        Assert.Equal(2598.0, signal.Stop, 9);
        Assert.Equal(2544.0, signal.Target, 9);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Levels_TheNextTradingDay_ReadsTheBarThatHasClosedSince()
    {
        // At the evaluation of 5 March (23:15 UTC on 4 March) the bar of 3 March has closed: its high 2800 is the level high.
        SignalEngine engine = Data.Engine();

        List<Signal> signals = Run(engine, ExactBars(falling: false), Data.Utc(2026, 3, 4, 0, 0));

        Signal next = Assert.Single(signals);
        Assert.Equal("LH-20260305", next.ZoneId);
        Assert.Equal(Data.Utc(2026, 3, 4, 23, 15), next.ConfirmationCloseUtc);
        Assert.Equal(2800.0, next.Entry, 9);
        Assert.Equal(2782.0, next.Stop, 9);
        Assert.Equal(2836.0, next.Target, 9);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(19, false)]
    [InlineData(20, true)]
    [InlineData(21, true)]
    public void Levels_FewerThanLevelLookbackDaysClosedD1Bars_NoSetup(int closedAtEvaluation, bool setup)
    {
        // BiasEmaPeriod 4 and LevelTrendFastEma 2 need 16 and 8 closes, so with 19 closed D1 bars both EMAs are there
        // and only the 20 bars of the levels are missing. The setup is read from LevelSetup, which is shown also
        // while the engine is not ready.
        var signal = new SignalParameters { BiasEmaPeriod = 4 };
        var level = new LevelBreakParameters { LevelTrendFastEma = 2 };
        DateTime lastClosed = Data.Utc(2026, 3, 2, 0, 0);
        var d1 = new List<Bar>();
        for (int i = closedAtEvaluation - 1; i >= 0; i--)
        {
            double close = 2650.0 - (0.05 * i);
            d1.Add(BarBuilder.One(TimeFrame.D1, lastClosed.AddDays(-i), close, close + 20.0, close - 20.0, close));
        }

        BarSet other = ExactBars(falling: false);
        SignalEngine engine = Data.Engine(level, signal);

        foreach (FeedBar item in new BarSet(d1, other.H4, other.M15).Feed.Where(item => item.CloseUtc <= Data.Utc(2026, 3, 3, 23, 15)))
        {
            engine.OnBarClosed(item.TimeFrame, item.Bar, false);
        }

        Assert.Equal(Bias.Long, engine.LevelDirection);
        Assert.Equal(setup, engine.LevelSetup is not null);
        if (setup)
        {
            Assert.Equal("LH-20260304", engine.LevelSetup!.Id);
            Assert.Equal(2670.0, engine.LevelSetup.Entry, 9);
        }
    }

    // ------------------------------------------------------------------ the direction

    private static List<Bar> D1(int closedAtEvaluation, Func<int, double> closeOfBarsBack)
    {
        DateTime lastClosed = Data.Utc(2026, 3, 2, 0, 0);
        var d1 = new List<Bar>();
        for (int i = closedAtEvaluation - 1; i >= 0; i--)
        {
            double close = closeOfBarsBack(i);
            d1.Add(BarBuilder.One(TimeFrame.D1, lastClosed.AddDays(-i), close, close + 20.0, close - 20.0, close));
        }

        return d1;
    }

    private static SignalEngine FedToTheEvaluation(List<Bar> d1)
    {
        BarSet other = ExactBars(falling: false);
        SignalEngine engine = Data.Engine();
        foreach (FeedBar item in new BarSet(d1, other.H4, other.M15).Feed.Where(item => item.CloseUtc <= Data.Utc(2026, 3, 3, 23, 15)))
        {
            engine.OnBarClosed(item.TimeFrame, item.Bar, false);
        }

        return engine;
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Direction_FlatD1_TheTwoEmasEqual_NoSetup()
    {
        SignalEngine engine = FedToTheEvaluation(D1(230, _ => 2650.0));

        Assert.True(engine.IsReady);
        Assert.Equal(Bias.Neutral, engine.LevelDirection);
        Assert.Equal(Bias.Neutral, engine.JournalBias);
        Assert.Null(engine.LevelSetup);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(4e-8, Bias.Long, "LH-20260304")]   // the last close lifts EMA(20) above EMA(50) by about 2.2e-9, more than the tolerance 1e-9
    [InlineData(-4e-8, Bias.Short, "LL-20260304")] // below by about 2.2e-9
    public void Direction_OneToleranceEitherSideOfEqual_LongOrShort(double change, Bias expected, string id)
    {
        List<Bar> d1 = D1(230, back => back == 0 ? 2650.0 + change : 2650.0);
        List<double> closes = d1.Select(bar => bar.Close).ToList();
        double difference = SignalEngineRangeTrendTests.ReferenceEma(closes, closes.Count - 1, 20)!.Value - SignalEngineRangeTrendTests.ReferenceEma(closes, closes.Count - 1, 50)!.Value;
        Assert.True(Math.Abs(difference) > PriceMath.DefaultTolerance, "difference " + Invariant.Text(difference));

        SignalEngine engine = FedToTheEvaluation(d1);

        Assert.Equal(expected, engine.LevelDirection);
        Assert.Equal(id, engine.LevelSetup!.Id);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(1e-8)]  // EMA(20) above EMA(50) by about 5.6e-10: within the tolerance
    [InlineData(-1e-8)]
    public void Direction_WithinOneToleranceOfEqual_NoSetup(double change)
    {
        List<Bar> d1 = D1(230, back => back == 0 ? 2650.0 + change : 2650.0);
        List<double> closes = d1.Select(bar => bar.Close).ToList();
        double difference = SignalEngineRangeTrendTests.ReferenceEma(closes, closes.Count - 1, 20)!.Value - SignalEngineRangeTrendTests.ReferenceEma(closes, closes.Count - 1, 50)!.Value;
        Assert.InRange(Math.Abs(difference), 1e-10, 0.9e-9);

        SignalEngine engine = FedToTheEvaluation(d1);

        Assert.Equal(Bias.Neutral, engine.LevelDirection);
        Assert.Null(engine.LevelSetup);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(79, false)]  // too few for EMA(20) (80 closes) and for EMA(50) (200 closes)
    [InlineData(80, false)]  // EMA(20) only
    [InlineData(199, false)] // one close short of EMA(50)
    [InlineData(200, true)]  // both
    public void Direction_TooFewD1BarsForAnEma_NoSetup(int closedAtEvaluation, bool setup)
    {
        // The engine is not ready before 201 D1 bars, so the answer is read from LevelSetup, which is shown also before.
        SignalEngine engine = FedToTheEvaluation(D1(closedAtEvaluation, back => 2650.0 - (0.05 * back)));

        Assert.Equal(setup ? Bias.Long : Bias.Neutral, engine.LevelDirection);
        Assert.Equal(setup, engine.LevelSetup is not null);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Direction_TheBiasOf31IsNotUsed_CloseBelowTheSlowEmaWhileTheFastIsAboveIt_Buys()
    {
        // The last close is lowered by 5: it is below EMA(50), so the bias of 3.1 is Short, while EMA(20) stays above EMA(50).
        List<Bar> d1 = D1(230, back => back == 0 ? 2645.0 : 2650.0 - (0.05 * back));
        List<double> closes = d1.Select(bar => bar.Close).ToList();
        double fast = SignalEngineRangeTrendTests.ReferenceEma(closes, closes.Count - 1, 20)!.Value;
        double slow = SignalEngineRangeTrendTests.ReferenceEma(closes, closes.Count - 1, 50)!.Value;
        Assert.True(fast > slow + 0.1, "EMA(20) " + Invariant.Text(fast) + " not above EMA(50) " + Invariant.Text(slow));
        Assert.True(closes[^1] < slow - 0.1, "close not below EMA(50) " + Invariant.Text(slow));

        SignalEngine engine = FedToTheEvaluation(d1);

        Assert.Equal(Bias.Short, engine.Bias);
        Assert.Equal(Bias.Long, engine.LevelDirection);
        Assert.Equal(Bias.Long, engine.JournalBias);
        Assert.Equal("LH-20260304", engine.LevelSetup!.Id);
    }
}

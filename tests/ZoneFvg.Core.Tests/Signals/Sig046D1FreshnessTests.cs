using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Signals;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-046 (a), spec 3.11 row CJ of v0.24: LevelBreak only from an up-to-date D1 series. With c
/// the close time of the last closed D1 bar (open time plus 24 hours) and q the latest of c, c +
/// 24 hours, c + 48 hours and so on that is not after the open time of the evaluation bar, the
/// series is behind when a stored M15 bar opens at or after c and before q. Every instant below
/// was worked out by hand.
/// </summary>
/// <remarks>
/// <para>Hand-made bars: D1 bars at the open times the test gives, M15 bars every 15 minutes over
/// the ranges the test gives (open and close 2650, high 2651, low 2649). In March 2026 New York is
/// on summer time from Sunday 8 March, so the evaluation bar of a trading day opens at 22:00 UTC
/// on the evening before (18:15 New York is its close); in February it opens at 23:00 UTC.</para>
/// </remarks>
public class Sig046D1FreshnessTests
{
    private static DateTime Utc(int month, int day, int hour, int minute, int second = 0)
    {
        return new DateTime(2026, month, day, hour, minute, second, DateTimeKind.Utc);
    }

    private static List<Bar> D1(params DateTime[] opens)
    {
        return opens.Select(open => BarBuilder.One(TimeFrame.D1, open, 2650.0, 2670.0, 2630.0, 2650.0)).ToList();
    }

    // M15 bars opening every 15 minutes from each range's start up to, not including, its end.
    private static List<Bar> M15(params (DateTime From, DateTime To)[] ranges)
    {
        var bars = new List<Bar>();
        foreach ((DateTime from, DateTime to) in ranges)
        {
            for (DateTime open = from; open < to; open = open.AddMinutes(15.0))
            {
                bars.Add(BarBuilder.One(TimeFrame.M15, open, 2650.0, 2651.0, 2649.0, 2650.0));
            }
        }

        return bars;
    }

    private static Bar Evaluation(DateTime open)
    {
        return BarBuilder.One(TimeFrame.M15, open, 2650.0, 2651.0, 2649.0, 2650.0);
    }

    // ------------------------------------------------------------------ the boundary of q

    [Theory]
    [Trait("Req", "SIG-046")]
    [InlineData(0, true)]   // c = 9 March 22:00:00, q = c + 24 h = 10 March 22:00:00, exactly the evaluation bar's open
    [InlineData(-1, true)]  // c = 9 March 21:59:59, q = 10 March 21:59:59, one second before it
    [InlineData(1, false)]  // c = 9 March 22:00:01: c + 24 h would be one second after it, so q = c and nothing lies in [c, q)
    public void Find_QAtOrOneSecondEitherSideOfTheEvaluationOpen(int seconds, bool behind)
    {
        // The evaluation bar of the trading day of 11 March opens at 22:00 UTC on 10 March. M15 bars every quarter hour
        // from 8 March 00:00 to the evaluation bar. The last D1 bar opens 24 hours before c.
        DateTime c = Utc(3, 9, 22, 0).AddSeconds(seconds);
        List<Bar> d1 = D1(c.AddHours(-48.0), c.AddHours(-24.0));
        DateTime e = Utc(3, 10, 22, 0);
        List<Bar> m15 = M15((Utc(3, 8, 0, 0), e.AddMinutes(15.0)));

        LevelBreakD1Behind? found = LevelBreakD1Behind.Find(d1, m15, Evaluation(e));

        if (!behind)
        {
            Assert.Null(found);
            return;
        }

        Assert.NotNull(found);
        Assert.Equal(new DateTime(2026, 3, 11), found!.TradingDate);
        Assert.Equal(c, found.D1CloseUtc);
        Assert.Equal(Utc(3, 9, 22, 0), found.M15OpenUtc);
    }

    // ------------------------------------------------------------------ fresh: a weekend and a market holiday

    [Fact]
    [Trait("Req", "SIG-046")]
    public void Find_AWeekendBetweenTheLastD1CloseAndTheEvaluation_Fresh()
    {
        // D1 bars Monday to Friday at 00:00 UTC; M15 bars Monday 00:00 to Friday 21:00 and again from Sunday 23:00 (gold).
        // The Monday trading day of 16 February is evaluated by the bar that opens on Sunday 15 February at 23:00 UTC.
        // c = Saturday 14 February 00:00 (the Friday bar's close); e - c = 47 h, so q = Sunday 00:00; no bar opens in the
        // weekend.
        List<Bar> d1 = D1(Utc(2, 9, 0, 0), Utc(2, 10, 0, 0), Utc(2, 11, 0, 0), Utc(2, 12, 0, 0), Utc(2, 13, 0, 0));
        List<Bar> m15 = M15((Utc(2, 9, 0, 0), Utc(2, 13, 21, 0)), (Utc(2, 15, 23, 0), Utc(2, 15, 23, 15)));

        Assert.Null(LevelBreakD1Behind.Find(d1, m15, Evaluation(Utc(2, 15, 23, 0))));
    }

    [Fact]
    [Trait("Req", "SIG-046")]
    public void Find_AMarketHolidayBetweenTheLastD1CloseAndTheEvaluation_Fresh()
    {
        // Wednesday 11 February has no bars (a market holiday): no D1 bar, no M15 bar from 11 February 00:00 to 12 February
        // 00:00. The Friday trading day of 13 February is evaluated on Thursday 12 February at 23:00 UTC: the last closed D1
        // bar is Tuesday's (Thursday's closes on Friday 00:00), c = 11 February 00:00, e - c = 47 h, q = 12 February 00:00.
        List<Bar> d1 = D1(Utc(2, 9, 0, 0), Utc(2, 10, 0, 0));
        List<Bar> m15 = M15((Utc(2, 9, 0, 0), Utc(2, 11, 0, 0)), (Utc(2, 12, 0, 0), Utc(2, 12, 23, 15)));

        Assert.Null(LevelBreakD1Behind.Find(d1, m15, Evaluation(Utc(2, 12, 23, 0))));
    }

    // ------------------------------------------------------------------ behind

    [Fact]
    [Trait("Req", "SIG-046")]
    public void Find_OneBarBehindOverTheWeekend_Behind()
    {
        // The data of the weekend test without the Friday D1 bar: c = Friday 13 February 00:00, q = c + 48 h = Sunday 00:00;
        // the Friday M15 bars open in between.
        List<Bar> d1 = D1(Utc(2, 9, 0, 0), Utc(2, 10, 0, 0), Utc(2, 11, 0, 0), Utc(2, 12, 0, 0));
        List<Bar> m15 = M15((Utc(2, 9, 0, 0), Utc(2, 13, 21, 0)), (Utc(2, 15, 23, 0), Utc(2, 15, 23, 15)));

        LevelBreakD1Behind? found = LevelBreakD1Behind.Find(d1, m15, Evaluation(Utc(2, 15, 23, 0)));

        Assert.Equal(new LevelBreakD1Behind(new DateTime(2026, 2, 16), Utc(2, 13, 0, 0), Utc(2, 13, 0, 0)), found);
    }

    [Theory]
    [Trait("Req", "SIG-046")]
    [InlineData(1)]
    [InlineData(2)]
    public void Find_OneOrTwoBarsBehindOnAWeekday_Behind(int behind)
    {
        // Every day traded around the clock, D1 bars at 00:00 UTC. The trading day of 11 March is evaluated by the bar that
        // opens on 10 March at 22:00 UTC; the last closed D1 bar of the complete series opened on 9 March. One bar behind:
        // c = 9 March 00:00, q = 10 March 00:00; two bars behind: c = 8 March 00:00, q = 10 March 00:00.
        var opens = new List<DateTime>();
        for (DateTime open = Utc(3, 1, 0, 0); open <= Utc(3, 9, 0, 0).AddDays(-behind); open = open.AddDays(1.0))
        {
            opens.Add(open);
        }

        List<Bar> m15 = M15((Utc(3, 1, 0, 0), Utc(3, 10, 22, 15)));
        DateTime c = Utc(3, 10, 0, 0).AddDays(-behind);

        LevelBreakD1Behind? found = LevelBreakD1Behind.Find(D1(opens.ToArray()), m15, Evaluation(Utc(3, 10, 22, 0)));

        Assert.Equal(new LevelBreakD1Behind(new DateTime(2026, 3, 11), c, c), found);

        // The complete series is fresh: c = 10 March 00:00 = q.
        opens.AddRange(Enumerable.Range(1, behind).Select(day => Utc(3, 9, 0, 0).AddDays(day - behind)));
        Assert.Null(LevelBreakD1Behind.Find(D1(opens.ToArray()), m15, Evaluation(Utc(3, 10, 22, 0))));
    }

    [Fact]
    [Trait("Req", "SIG-046")]
    public void Find_ASessionThatStartedLate_Behind_WhereTheTwentyFourHourRuleOfBreakoutMisses()
    {
        // The last stored D1 bar opened on Monday 9 March: c = Tuesday 10 March 00:00. Tuesday's session started late: its
        // first M15 bar opens at 23:15 UTC. The Thursday trading day of 12 March is evaluated on Wednesday 11 March at 22:00
        // UTC: e - c = 46 h, q = Wednesday 00:00, and the bar of Tuesday 23:15 opens in [c, q), so Tuesday's D1 bar is
        // missing. The rule of row J (24 hours after the first M15 bar at or after c) would not see it: 22:00 is 22 h 45
        // min after 23:15.
        List<Bar> d1 = D1(Utc(3, 8, 0, 0), Utc(3, 9, 0, 0));
        List<Bar> m15 = M15((Utc(3, 9, 0, 0), Utc(3, 9, 21, 0)), (Utc(3, 10, 23, 15), Utc(3, 11, 22, 15)));

        LevelBreakD1Behind? found = LevelBreakD1Behind.Find(d1, m15, Evaluation(Utc(3, 11, 22, 0)));

        Assert.Equal(new LevelBreakD1Behind(new DateTime(2026, 3, 12), Utc(3, 10, 0, 0), Utc(3, 10, 23, 15)), found);
    }

    // ------------------------------------------------------------------ edges of the computation

    [Fact]
    [Trait("Req", "SIG-046")]
    public void Find_NoD1BarNoM15BarAfterCOrAnEvaluationBeforeC_Null()
    {
        List<Bar> m15 = M15((Utc(3, 8, 0, 0), Utc(3, 10, 22, 15)));

        // No D1 bar: nothing to judge (the levels are missing anyway).
        Assert.Null(LevelBreakD1Behind.Find(Array.Empty<Bar>(), m15, Evaluation(Utc(3, 10, 22, 0))));

        // c = 11 March 00:00: no stored M15 bar opens at or after it, and the evaluation bar opens 2 hours before it.
        Assert.Null(LevelBreakD1Behind.Find(D1(Utc(3, 10, 0, 0)), m15, Evaluation(Utc(3, 10, 22, 0))));

        // c = 10 March 22:15, a quarter hour after the evaluation bar's open (D1 bars opening at 22:15 UTC): q = c.
        Assert.Null(LevelBreakD1Behind.Find(D1(Utc(3, 9, 22, 15)), m15, Evaluation(Utc(3, 10, 22, 0))));

        // No M15 bar at all.
        Assert.Null(LevelBreakD1Behind.Find(D1(Utc(3, 1, 0, 0)), Array.Empty<Bar>(), Evaluation(Utc(3, 10, 22, 0))));
    }

    [Fact]
    [Trait("Req", "SIG-046")]
    public void Find_NullArgument_Throws()
    {
        List<Bar> d1 = D1(Utc(3, 9, 0, 0));
        List<Bar> m15 = M15((Utc(3, 9, 0, 0), Utc(3, 10, 0, 0)));
        Bar e = Evaluation(Utc(3, 10, 22, 0));

        Assert.Equal("d1", Assert.Throws<ArgumentNullException>(() => LevelBreakD1Behind.Find(null!, m15, e)).ParamName);
        Assert.Equal("m15", Assert.Throws<ArgumentNullException>(() => LevelBreakD1Behind.Find(d1, null!, e)).ParamName);
        Assert.Equal("evaluationBar", Assert.Throws<ArgumentNullException>(() => LevelBreakD1Behind.Find(d1, m15, null!)).ParamName);
    }

    // ------------------------------------------------------------------ the tracker

    [Fact]
    [Trait("Req", "SIG-046")]
    public void OnM15Closed_BehindAtTheEvaluationBar_NoSetupForTheDay_LastBarBehindOnlyAtThatBar()
    {
        // The trading day of 11 March: the bar 21:45 to 22:00 UTC on 10 March is not the evaluation bar, the bar 22:00 to
        // 22:15 is (its close is 18:15 New York), the bar 22:15 to 22:30 comes after it.
        var tracker = new LevelBreakTracker(new LevelBreakParameters(), 2.0, TimeSpan.FromHours(12.0));

        Assert.Null(tracker.OnM15Closed(Evaluation(Utc(3, 10, 21, 45)), Bias.Long, 2669.55, 2630.45, 24.0, true));
        Assert.False(tracker.LastBarBehind);
        Assert.Null(tracker.OnM15Closed(Evaluation(Utc(3, 10, 22, 0)), Bias.Long, 2669.55, 2630.45, 24.0, true));
        Assert.True(tracker.LastBarBehind);
        Assert.Null(tracker.Setup);
        Assert.Null(tracker.OnM15Closed(Evaluation(Utc(3, 10, 22, 15)), Bias.Long, 2669.55, 2630.45, 24.0, false));
        Assert.False(tracker.LastBarBehind);
        Assert.Null(tracker.Setup);

        // The next trading day, fresh: a setup as before.
        Assert.NotNull(tracker.OnM15Closed(Evaluation(Utc(3, 11, 22, 0)), Bias.Long, 2669.60, 2630.40, 24.0, false));
        Assert.False(tracker.LastBarBehind);
        Assert.Equal("LH-20260312", tracker.Setup!.Id);
    }

    [Fact]
    [Trait("Req", "SIG-046")]
    public void OnM15Closed_BehindOnAWeekendTradingDay_NoSetupAsBefore_NotReportedAsBehind()
    {
        // The trading day of Saturday 7 March starts on Friday 6 March at 17:00 New York; its evaluation bar closes at
        // 18:15 New York = 23:15 UTC (winter time). A weekend trading day gives no setup whatever the D1 series.
        var tracker = new LevelBreakTracker(new LevelBreakParameters(), 2.0, TimeSpan.FromHours(12.0));

        Assert.Null(tracker.OnM15Closed(Evaluation(Utc(3, 6, 23, 0)), Bias.Long, 2669.55, 2630.45, 24.0, true));

        Assert.False(tracker.LastBarBehind);
    }

    // ------------------------------------------------------------------ the engine, live and in the replay

    // The bars of LevelBreakBotData without the D1 bars that open on the given days of March 2026.
    private static BarSet Without(params int[] days)
    {
        BarSet bars = Data.Bars();
        List<Bar> d1 = bars.D1.Where(bar => !(bar.OpenTimeUtc.Month == 3 && days.Contains(bar.OpenTimeUtc.Day))).ToList();
        return new BarSet(d1, bars.H4, bars.M15);
    }

    private static (List<Signal> Signals, List<LevelBreakD1Behind> Behind) Run(BarSet bars, bool replay)
    {
        SignalEngine engine = Data.Engine();
        var signals = new List<Signal>();
        var behind = new List<LevelBreakD1Behind>();
        foreach (FeedBar item in bars.Feed)
        {
            IReadOnlyList<Signal> found = engine.OnBarClosed(item.TimeFrame, item.Bar, replay);
            if (item.CloseUtc >= Utc(3, 1, 0, 0))
            {
                signals.AddRange(found);
            }

            if (engine.LastLevelBehind is not null)
            {
                behind.Add(engine.LastLevelBehind);
            }
        }

        return (signals, behind);
    }

    [Theory]
    [Trait("Req", "SIG-046")]
    [InlineData(false)]
    [InlineData(true)]
    public void OnBarClosed_D1BarOf9MarchMissing_NoSignalFor11March_ReportedOnce_TheSameInTheReplay(bool replay)
    {
        // Evaluation for 11 March at 22:00 UTC on 10 March: the last stored D1 bar opened on 8 March, c = 9 March 00:00,
        // q = 10 March 00:00, the M15 bar of 9 March 00:00 opens in between. For 10 March (evaluated on 9 March at 22:00) the
        // series is complete: c = 9 March 00:00 = q. For 12 March the bar of 10 March has closed: c = 11 March 00:00 = q.
        (List<Signal> signals, List<LevelBreakD1Behind> behind) = Run(Without(9), replay);

        int[] days = { 2, 3, 4, 5, 6, 9, 10, 12, 13, 16, 17, 18, 19 };
        Assert.Equal(days.Select(day => Data.BuyId(new DateTime(2026, 3, day))).ToArray(), signals.Select(signal => signal.ZoneId).ToArray());
        Assert.All(signals, signal => Assert.Equal(replay, signal.FromReplay));
        LevelBreakD1Behind only = Assert.Single(behind);
        Assert.Equal(new LevelBreakD1Behind(new DateTime(2026, 3, 11), Utc(3, 9, 0, 0), Utc(3, 9, 0, 0)), only);
    }

    [Fact]
    [Trait("Req", "SIG-046")]
    public void OnBarClosed_D1BarsOf8And9MarchMissing_NoSignalFor10And11March()
    {
        // 10 March (evaluated 9 March 22:00): c = 8 March 00:00 (bar of 7 March), q = 9 March 00:00. 11 March: c = 8 March
        // 00:00, q = 10 March 00:00.
        (List<Signal> signals, List<LevelBreakD1Behind> behind) = Run(Without(8, 9), false);

        int[] days = { 2, 3, 4, 5, 6, 9, 12, 13, 16, 17, 18, 19 };
        Assert.Equal(days.Select(day => Data.BuyId(new DateTime(2026, 3, day))).ToArray(), signals.Select(signal => signal.ZoneId).ToArray());
        Assert.Equal(new[] { new DateTime(2026, 3, 10), new DateTime(2026, 3, 11) }, behind.Select(b => b.TradingDate).ToArray());
        Assert.All(behind, b => Assert.Equal(Utc(3, 8, 0, 0), b.D1CloseUtc));
    }

    [Fact]
    [Trait("Req", "SIG-046")]
    public void OnBarClosed_CompleteSeries_NeverBehind()
    {
        (List<Signal> signals, List<LevelBreakD1Behind> behind) = Run(Data.Bars(), false);

        Assert.Equal(14, signals.Count);
        Assert.Empty(behind);
    }
}

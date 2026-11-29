using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-044: the LevelBreak tracker. Bars are M15 bars built with <see cref="BarBuilder"/>; the
/// direction, the two levels and ATR(H4) are passed in. New York times were converted by hand: on
/// Wednesday 2026-03-04 (winter time, UTC-5) the trading day starts at 22:00 UTC on 2026-03-03,
/// 18:15 New York is 23:15 UTC on 2026-03-03, 12:00 New York is 17:00 UTC and 16:30 New York is
/// 21:30 UTC on 2026-03-04; in summer time (UTC-4, from Sunday 2026-03-08 07:00 UTC) the same
/// times are one hour earlier. FridayNoEntryUtc is 12:00 UTC unless a test says otherwise.
/// </summary>
public class LevelBreakTrackerTests
{
    private const double LevelHigh = 2700.0;
    private const double LevelLow = 2580.0;
    private const double AtrH4 = 9.0;

    private static readonly DateTime Wednesday = new(2026, 3, 4);

    private static DateTime Utc(int year, int month, int day, int hour, int minute)
    {
        return new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Utc);
    }

    private static Bar M15(DateTime openUtc)
    {
        return BarBuilder.One(TimeFrame.M15, openUtc, 2650.0, 2651.5, 2648.5, 2650.0);
    }

    private static LevelBreakTracker Tracker(LevelBreakParameters? parameters = null, double rewardRisk = 2.0, double fridayNoEntryHoursUtc = 12.0)
    {
        return new LevelBreakTracker(parameters ?? new LevelBreakParameters(), rewardRisk, TimeSpan.FromHours(fridayNoEntryHoursUtc));
    }

    // Every M15 bar from the first open to the last open, both included, except the skipped opens.
    private static List<LevelBreakSetup?> Feed(LevelBreakTracker tracker, DateTime firstOpen, DateTime lastOpen, DateTime[]? skipped = null, Bias direction = Bias.Long)
    {
        var answers = new List<LevelBreakSetup?>();
        for (DateTime open = firstOpen; open <= lastOpen; open = open.AddMinutes(15.0))
        {
            if (skipped is null || !skipped.Contains(open))
            {
                answers.Add(tracker.OnM15Closed(M15(open), direction, LevelHigh, LevelLow, AtrH4));
            }
        }

        return answers;
    }

    private static LevelBreakSetup Only(IEnumerable<LevelBreakSetup?> answers)
    {
        return Assert.Single(answers, answer => answer is not null)!;
    }

    // Every bar open from the first to the last, both included.
    private static DateTime[] Opens(DateTime firstOpen, DateTime lastOpen)
    {
        var opens = new List<DateTime>();
        for (DateTime open = firstOpen; open <= lastOpen; open = open.AddMinutes(15.0))
        {
            opens.Add(open);
        }

        return opens.ToArray();
    }

    // ------------------------------------------------------------------ the levels, exact numbers

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Levels_Long_BuyAtTheLevelHigh_Stop2682Target2736()
    {
        LevelBreakTracker tracker = Tracker();

        LevelBreakSetup setup = Only(Feed(tracker, Utc(2026, 3, 3, 22, 0), Utc(2026, 3, 4, 21, 45)));

        // Entry = level high 2700; stop = 2700 - 2.0 x 9 = 2682; target = 2700 + 2.0 x 18 = 2736.
        Assert.Equal(Side.Buy, setup.Side);
        Assert.Equal(2700.0, setup.Entry);
        Assert.Equal(2682.0, setup.Stop, 9);
        Assert.Equal(2736.0, setup.Target, 9);
        Assert.Equal("LH-20260304", setup.Id);
        Assert.Equal(Utc(2026, 3, 3, 23, 15), setup.EvaluationCloseUtc);
        Assert.Equal(Utc(2026, 3, 4, 17, 0), setup.ExpiryUtc);
        Assert.Equal(DateTimeKind.Utc, setup.ExpiryUtc.Kind);
        Assert.Equal(Wednesday, setup.TradingDate);
        Assert.Same(setup, tracker.Setup);
        Assert.Equal(Wednesday, tracker.TradingDate);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Levels_Short_SellAtTheLevelLow_Stop2598Target2544()
    {
        LevelBreakTracker tracker = Tracker();

        LevelBreakSetup setup = Only(Feed(tracker, Utc(2026, 3, 3, 22, 0), Utc(2026, 3, 4, 21, 45), direction: Bias.Short));

        // Entry = level low 2580; stop = 2580 + 2.0 x 9 = 2598; target = 2580 - 2.0 x 18 = 2544.
        Assert.Equal(Side.Sell, setup.Side);
        Assert.Equal(2580.0, setup.Entry);
        Assert.Equal(2598.0, setup.Stop, 9);
        Assert.Equal(2544.0, setup.Target, 9);
        Assert.Equal("LL-20260304", setup.Id);
        Assert.Equal(Utc(2026, 3, 3, 23, 15), setup.EvaluationCloseUtc);
        Assert.Equal(Utc(2026, 3, 4, 17, 0), setup.ExpiryUtc);
        Assert.Equal(Wednesday, setup.TradingDate);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Levels_OtherParameters_AreUsed()
    {
        var parameters = new LevelBreakParameters { LevelStartNy = new TimeSpan(19, 0, 0), LevelLastEntryNy = new TimeSpan(10, 0, 0), LevelExitNy = new TimeSpan(11, 0, 0), LevelStopAtr = 1.5 };
        LevelBreakTracker tracker = Tracker(parameters, rewardRisk: 3.0);

        LevelBreakSetup setup = Only(Feed(tracker, Utc(2026, 3, 3, 22, 0), Utc(2026, 3, 4, 21, 45)));

        // 19:00 New York is 00:00 UTC, 10:00 New York is 15:00 UTC; stop 2700 - 1.5 x 9 = 2686.5; target 2700 + 3 x 13.5 = 2740.5.
        Assert.Equal(Utc(2026, 3, 4, 0, 0), setup.EvaluationCloseUtc);
        Assert.Equal(Utc(2026, 3, 4, 15, 0), setup.ExpiryUtc);
        Assert.Equal(2686.5, setup.Stop, 9);
        Assert.Equal(2740.5, setup.Target, 9);
    }

    // ------------------------------------------------------------------ the evaluation bar

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Evaluation_BarClosingExactlyAt1815_IsUsed_TheBarBeforeIsNot()
    {
        LevelBreakTracker tracker = Tracker();

        Assert.Null(tracker.OnM15Closed(M15(Utc(2026, 3, 3, 22, 45)), Bias.Long, LevelHigh, LevelLow, AtrH4));
        Assert.Null(tracker.Setup);
        LevelBreakSetup? setup = tracker.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), Bias.Long, LevelHigh, LevelLow, AtrH4);

        Assert.NotNull(setup);
        Assert.Equal(Utc(2026, 3, 3, 23, 15), setup!.EvaluationCloseUtc);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Evaluation_The1815BarMissing_TheNextBarIsUsed()
    {
        LevelBreakTracker tracker = Tracker();

        LevelBreakSetup setup = Only(Feed(tracker, Utc(2026, 3, 3, 22, 0), Utc(2026, 3, 4, 21, 45), skipped: new[] { Utc(2026, 3, 3, 23, 0) }));

        Assert.Equal(Utc(2026, 3, 3, 23, 30), setup.EvaluationCloseUtc);
        Assert.Equal(Utc(2026, 3, 4, 17, 0), setup.ExpiryUtc);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Evaluation_TheLastBarBefore1200_IsUsedWhenTheEarlierOnesAreMissing()
    {
        LevelBreakTracker tracker = Tracker();

        // Every bar from the one closing 18:15 New York to the one closing 11:30 is missing; the next closes 16:45 UTC, 11:45 New York.
        LevelBreakSetup setup = Only(Feed(tracker, Utc(2026, 3, 3, 22, 0), Utc(2026, 3, 4, 21, 45), skipped: Opens(Utc(2026, 3, 3, 23, 0), Utc(2026, 3, 4, 16, 15))));

        Assert.Equal(Utc(2026, 3, 4, 16, 45), setup.EvaluationCloseUtc);
        Assert.Equal(Utc(2026, 3, 4, 17, 0), setup.ExpiryUtc);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Evaluation_TheFirstBarClosesExactlyAt1200_NoSetupAndNoLaterBarGivesOne()
    {
        LevelBreakTracker tracker = Tracker();

        // The first bar at or after 18:15 New York opens 16:45 UTC and closes 17:00 UTC, 12:00 New York.
        List<LevelBreakSetup?> answers = Feed(tracker, Utc(2026, 3, 3, 22, 0), Utc(2026, 3, 4, 21, 45), skipped: Opens(Utc(2026, 3, 3, 23, 0), Utc(2026, 3, 4, 16, 30)));

        Assert.All(answers, answer => Assert.Null(answer));
        Assert.Null(tracker.Setup);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Evaluation_TheFirstBarClosesAfter1200_NoSetup()
    {
        LevelBreakTracker tracker = Tracker();

        List<LevelBreakSetup?> answers = Feed(tracker, Utc(2026, 3, 3, 22, 0), Utc(2026, 3, 4, 21, 45), skipped: Opens(Utc(2026, 3, 3, 23, 0), Utc(2026, 3, 4, 19, 0)));

        Assert.All(answers, answer => Assert.Null(answer));
        Assert.Null(tracker.Setup);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OneSetupPerTradingDay_LaterBarsOfTheDayGiveNone_TheNextDayGivesItsOwn()
    {
        LevelBreakTracker tracker = Tracker();

        List<LevelBreakSetup?> answers = Feed(tracker, Utc(2026, 3, 3, 22, 0), Utc(2026, 3, 5, 0, 0));
        List<LevelBreakSetup> setups = answers.Where(answer => answer is not null).Select(answer => answer!).ToList();

        Assert.Equal(new[] { "LH-20260304", "LH-20260305" }, setups.Select(setup => setup.Id).ToArray());
        Assert.Equal(Utc(2026, 3, 4, 23, 15), setups[1].EvaluationCloseUtc);
        Assert.Equal(Utc(2026, 3, 5, 17, 0), setups[1].ExpiryUtc);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OneEvaluationPerTradingDay_TheEvaluationGaveNone_NoLaterBarOfTheDayGivesASetup()
    {
        LevelBreakTracker tracker = Tracker();

        // No direction at the evaluation bar; from the next bar on everything a setup needs is there.
        Assert.Null(tracker.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), Bias.Neutral, LevelHigh, LevelLow, AtrH4));
        List<LevelBreakSetup?> rest = Feed(tracker, Utc(2026, 3, 3, 23, 15), Utc(2026, 3, 4, 21, 45));

        Assert.All(rest, answer => Assert.Null(answer));
        Assert.Null(tracker.Setup);

        // The next trading day starts at 22:00 UTC and has its own evaluation.
        LevelBreakSetup next = Only(Feed(tracker, Utc(2026, 3, 4, 22, 0), Utc(2026, 3, 4, 23, 30)));
        Assert.Equal("LH-20260305", next.Id);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Setup_IsForgottenAtTheFirstBarOfTheNextTradingDay()
    {
        LevelBreakTracker tracker = Tracker();
        Feed(tracker, Utc(2026, 3, 3, 22, 0), Utc(2026, 3, 4, 21, 45));
        Assert.Equal("LH-20260304", tracker.Setup!.Id);

        Assert.Null(tracker.OnM15Closed(M15(Utc(2026, 3, 4, 22, 0)), Bias.Long, LevelHigh, LevelLow, AtrH4));

        Assert.Null(tracker.Setup);
        Assert.Equal(new DateTime(2026, 3, 5), tracker.TradingDate);
    }

    // ------------------------------------------------------------------ days

    public static IEnumerable<object[]> TradingDays()
    {
        // Trading date, opening of its evaluation bar (UTC, winter time), whether it gives a setup. The date names the day on which the trading day ends.
        yield return new object[] { new DateTime(2026, 3, 2), Utc(2026, 3, 1, 23, 0), true };   // Monday: starts Sunday evening
        yield return new object[] { new DateTime(2026, 3, 3), Utc(2026, 3, 2, 23, 0), true };   // Tuesday
        yield return new object[] { new DateTime(2026, 3, 4), Utc(2026, 3, 3, 23, 0), true };   // Wednesday
        yield return new object[] { new DateTime(2026, 3, 5), Utc(2026, 3, 4, 23, 0), true };   // Thursday
        yield return new object[] { new DateTime(2026, 3, 6), Utc(2026, 3, 5, 23, 0), true };   // Friday: starts Thursday evening
        yield return new object[] { new DateTime(2026, 3, 7), Utc(2026, 3, 6, 23, 0), false };  // Saturday: starts Friday evening
        yield return new object[] { new DateTime(2026, 3, 8), Utc(2026, 3, 7, 23, 0), false };  // Sunday: starts Saturday evening
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [MemberData(nameof(TradingDays))]
    public void Days_ATradingDayThatEndsOnSaturdayOrSunday_GivesNoSetup(DateTime tradingDate, DateTime evaluationOpen, bool trades)
    {
        foreach (Bias direction in new[] { Bias.Long, Bias.Short })
        {
            LevelBreakTracker tracker = Tracker();

            LevelBreakSetup? setup = tracker.OnM15Closed(M15(evaluationOpen), direction, LevelHigh, LevelLow, AtrH4);

            Assert.Equal(trades, setup is not null);
            Assert.Equal(tradingDate, tracker.TradingDate);
            if (trades)
            {
                Assert.Equal(LevelBreakId.For(direction == Bias.Long ? Side.Buy : Side.Sell, tradingDate), setup!.Id);
                Assert.Equal(tradingDate, setup.TradingDate);
            }

            // Whatever the evaluation gave, the rest of the trading day gives nothing.
            Assert.Null(tracker.OnM15Closed(M15(evaluationOpen.AddMinutes(15.0)), direction, LevelHigh, LevelLow, AtrH4));
        }
    }

    public static IEnumerable<object[]> DaylightSavingDays()
    {
        // March 2026: summer time from Sunday 2026-03-08 07:00 UTC. November 2026: winter time from Sunday 2026-11-01 06:00 UTC.
        // Trading date, start of the trading day (UTC), close of the 18:15 New York bar (UTC), 12:00 New York of the trading date (UTC).
        yield return new object[] { new DateTime(2026, 3, 5), Utc(2026, 3, 4, 22, 0), Utc(2026, 3, 4, 23, 15), Utc(2026, 3, 5, 17, 0) };      // Thursday, winter
        yield return new object[] { new DateTime(2026, 3, 9), Utc(2026, 3, 8, 21, 0), Utc(2026, 3, 8, 22, 15), Utc(2026, 3, 9, 16, 0) };      // Monday, the first summer day
        yield return new object[] { new DateTime(2026, 3, 10), Utc(2026, 3, 9, 21, 0), Utc(2026, 3, 9, 22, 15), Utc(2026, 3, 10, 16, 0) };    // Tuesday, summer
        yield return new object[] { new DateTime(2026, 10, 29), Utc(2026, 10, 28, 21, 0), Utc(2026, 10, 28, 22, 15), Utc(2026, 10, 29, 16, 0) }; // Thursday, summer
        yield return new object[] { new DateTime(2026, 11, 2), Utc(2026, 11, 1, 22, 0), Utc(2026, 11, 1, 23, 15), Utc(2026, 11, 2, 17, 0) };  // Monday, the first winter day
        yield return new object[] { new DateTime(2026, 11, 3), Utc(2026, 11, 2, 22, 0), Utc(2026, 11, 2, 23, 15), Utc(2026, 11, 3, 17, 0) };  // Tuesday, winter
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [MemberData(nameof(DaylightSavingDays))]
    public void Days_AcrossTheDaylightSavingChanges_TheEvaluationBarClosesAt1815AndTheOrderEndsAt1200NewYork(DateTime tradingDate, DateTime dayStartUtc, DateTime expectedCloseUtc, DateTime expectedExpiryUtc)
    {
        LevelBreakTracker tracker = Tracker();

        LevelBreakSetup setup = Only(Feed(tracker, dayStartUtc, dayStartUtc.AddHours(6.0)));

        Assert.Equal(expectedCloseUtc, setup.EvaluationCloseUtc);
        Assert.Equal(expectedExpiryUtc, setup.ExpiryUtc);
        Assert.Equal(tradingDate, setup.TradingDate);
        Assert.Equal(new TimeSpan(18, 15, 0), NewYorkClock.ToNewYork(setup.EvaluationCloseUtc).TimeOfDay);
        Assert.Equal(new TimeSpan(12, 0, 0), NewYorkClock.ToNewYork(setup.ExpiryUtc).TimeOfDay);
        Assert.Equal(tradingDate, NewYorkClock.ToNewYork(setup.ExpiryUtc).Date);
    }

    // ------------------------------------------------------------------ the expiry and the Friday rule

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(3, 5, 23, 0, 6)]   // winter: evaluated Thursday 2026-03-05 23:15 UTC, 12:00 New York on Friday is 17:00 UTC
    [InlineData(3, 12, 22, 0, 13)] // summer: evaluated Thursday 2026-03-12 22:15 UTC, 12:00 New York on Friday is 16:00 UTC
    public void Expiry_TheFridayTradingDay_EndsAtFridayNoEntryUtc_AlthoughItIsEvaluatedOnThursdayEvening(int month, int thursday, int openHour, int openMinute, int friday)
    {
        LevelBreakTracker tracker = Tracker();

        LevelBreakSetup? setup = tracker.OnM15Closed(M15(Utc(2026, month, thursday, openHour, openMinute)), Bias.Long, LevelHigh, LevelLow, AtrH4);

        Assert.NotNull(setup);
        Assert.Equal(new DateTime(2026, month, friday), setup!.TradingDate);
        Assert.Equal(DayOfWeek.Thursday, setup.EvaluationCloseUtc.DayOfWeek);
        Assert.Equal(Utc(2026, month, friday, 12, 0), setup.ExpiryUtc);
        Assert.Equal(DayOfWeek.Friday, setup.ExpiryUtc.DayOfWeek);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(2)] // Monday
    [InlineData(3)] // Tuesday
    [InlineData(4)] // Wednesday
    [InlineData(5)] // Thursday
    public void Expiry_AMondayToThursdayTradingDay_Is1200NewYorkWithoutACap(int day)
    {
        // A Friday time of 00:00 UTC would cap every expiry if it were applied on these days.
        LevelBreakTracker tracker = Tracker(fridayNoEntryHoursUtc: 0.0);

        LevelBreakSetup? setup = tracker.OnM15Closed(M15(Utc(2026, 3, day - 1, 23, 0)), Bias.Short, LevelHigh, LevelLow, AtrH4);

        Assert.NotNull(setup);
        Assert.Equal(Utc(2026, 3, day, 17, 0), setup!.ExpiryUtc);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(18.0)] // later than 12:00 New York (17:00 UTC in winter): the New York time wins
    [InlineData(17.0)] // exactly 12:00 New York
    [InlineData(23.75)]
    public void Expiry_FridayNoEntryUtcAtOrAfter1200NewYork_TheNewYorkTimeWins(double fridayNoEntryHoursUtc)
    {
        LevelBreakTracker tracker = Tracker(fridayNoEntryHoursUtc: fridayNoEntryHoursUtc);

        LevelBreakSetup? setup = tracker.OnM15Closed(M15(Utc(2026, 3, 5, 23, 0)), Bias.Long, LevelHigh, LevelLow, AtrH4);

        Assert.NotNull(setup);
        Assert.Equal(Utc(2026, 3, 6, 17, 0), setup!.ExpiryUtc);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(16.75, 16, 45)] // one bar before 12:00 New York
    [InlineData(12.0, 12, 0)]
    [InlineData(0.0, 0, 0)]
    public void Expiry_FridayNoEntryUtcBefore1200NewYork_IsTheExpiry(double fridayNoEntryHoursUtc, int hour, int minute)
    {
        LevelBreakTracker tracker = Tracker(fridayNoEntryHoursUtc: fridayNoEntryHoursUtc);

        LevelBreakSetup? setup = tracker.OnM15Closed(M15(Utc(2026, 3, 5, 23, 0)), Bias.Long, LevelHigh, LevelLow, AtrH4);

        Assert.NotNull(setup);
        Assert.Equal(Utc(2026, 3, 6, hour, minute), setup!.ExpiryUtc);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Expiry_LateEvaluationOnFridayAfterFridayNoEntryUtc_TheCapThatIsAlreadyPastIsKept()
    {
        LevelBreakTracker tracker = Tracker();

        // Every bar from 18:15 New York on Thursday to 12:45 UTC on Friday is missing: the evaluation bar closes at
        // 13:00 UTC on Friday, 08:00 New York, before 12:00 New York but after FridayNoEntryUtc 12:00 UTC.
        LevelBreakSetup setup = Only(Feed(tracker, Utc(2026, 3, 5, 22, 0), Utc(2026, 3, 6, 21, 45), skipped: Opens(Utc(2026, 3, 5, 23, 0), Utc(2026, 3, 6, 12, 30))));

        Assert.Equal(Utc(2026, 3, 6, 13, 0), setup.EvaluationCloseUtc);
        Assert.Equal(Utc(2026, 3, 6, 12, 0), setup.ExpiryUtc);
        Assert.True(setup.ExpiryUtc < setup.EvaluationCloseUtc);
    }

    // ------------------------------------------------------------------ fail closed

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(Bias.Neutral)]
    [InlineData((Bias)99)]
    public void Direction_NoneOrNotDefined_NoSetupAndTheDayStaysWithout(Bias direction)
    {
        LevelBreakTracker tracker = Tracker();

        Assert.Null(tracker.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), direction, LevelHigh, LevelLow, AtrH4));
        Assert.Null(tracker.OnM15Closed(M15(Utc(2026, 3, 3, 23, 15)), Bias.Long, LevelHigh, LevelLow, AtrH4));
        Assert.Null(tracker.Setup);
    }

    public static IEnumerable<object?[]> BadNumbers()
    {
        foreach (double? bad in new double?[] { null, 0.0, -1.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            yield return new object?[] { bad };
        }
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [MemberData(nameof(BadNumbers))]
    public void Atr_MissingZeroNegativeOrNotFinite_NoSetupAndTheDayStaysWithout(double? atrH4)
    {
        foreach (Bias direction in new[] { Bias.Long, Bias.Short })
        {
            LevelBreakTracker tracker = Tracker();

            Assert.Null(tracker.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), direction, LevelHigh, LevelLow, atrH4));
            Assert.Null(tracker.OnM15Closed(M15(Utc(2026, 3, 3, 23, 15)), direction, LevelHigh, LevelLow, AtrH4));
            Assert.Null(tracker.Setup);
        }
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [MemberData(nameof(BadNumbers))]
    public void Level_TheTradedLevelMissingOrNotAPositiveFiniteNumber_NoSetup(double? level)
    {
        LevelBreakTracker buy = Tracker();
        LevelBreakTracker sell = Tracker();

        Assert.Null(buy.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), Bias.Long, level, LevelLow, AtrH4));
        Assert.Null(sell.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), Bias.Short, LevelHigh, level, AtrH4));
        Assert.Null(buy.Setup);
        Assert.Null(sell.Setup);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [MemberData(nameof(BadNumbers))]
    public void Level_OnlyTheOtherLevelIsMissing_TheSetupOfTheDirectionIsGiven(double? other)
    {
        LevelBreakTracker buy = Tracker();
        LevelBreakTracker sell = Tracker();

        // Only the side of the direction is traded; the other level is not read.
        LevelBreakSetup? bought = buy.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), Bias.Long, LevelHigh, other, AtrH4);
        LevelBreakSetup? sold = sell.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), Bias.Short, other, LevelLow, AtrH4);

        Assert.Equal(2700.0, bought!.Entry);
        Assert.Equal(2580.0, sold!.Entry);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Levels_AStopOrTargetThatIsNotPositive_NoSetup()
    {
        LevelBreakTracker buy = Tracker();
        LevelBreakTracker sell = Tracker();

        // Buy at 10 with ATR(H4) 9: the stop would be 10 - 18 = -8. Sell at 30: stop 48, target 30 - 36 = -6.
        Assert.Null(buy.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), Bias.Long, 10.0, 5.0, AtrH4));
        Assert.Null(sell.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), Bias.Short, 40.0, 30.0, AtrH4));
        Assert.Null(buy.Setup);
        Assert.Null(sell.Setup);

        // The day's evaluation is used up all the same.
        Assert.Null(buy.OnM15Closed(M15(Utc(2026, 3, 3, 23, 15)), Bias.Long, LevelHigh, LevelLow, AtrH4));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void OnM15Closed_BarNotAfterTheLast_ThrowsAndChangesNothing()
    {
        LevelBreakTracker tracker = Tracker();
        tracker.OnM15Closed(M15(Utc(2026, 3, 3, 22, 45)), Bias.Long, LevelHigh, LevelLow, AtrH4);

        Assert.Throws<InvalidOperationException>(() => tracker.OnM15Closed(M15(Utc(2026, 3, 3, 22, 45)), Bias.Long, LevelHigh, LevelLow, AtrH4));
        Assert.Throws<InvalidOperationException>(() => tracker.OnM15Closed(M15(Utc(2026, 3, 3, 22, 30)), Bias.Long, LevelHigh, LevelLow, AtrH4));
        Assert.Throws<ArgumentNullException>(() => tracker.OnM15Closed(null!, Bias.Long, LevelHigh, LevelLow, AtrH4));
        Assert.NotNull(tracker.OnM15Closed(M15(Utc(2026, 3, 3, 23, 0)), Bias.Long, LevelHigh, LevelLow, AtrH4));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void SameBarsAndInputs_TwoTrackers_GiveEqualSetups()
    {
        List<LevelBreakSetup?> first = Feed(Tracker(), Utc(2026, 3, 1, 22, 0), Utc(2026, 3, 14, 0, 0));
        List<LevelBreakSetup?> second = Feed(Tracker(), Utc(2026, 3, 1, 22, 0), Utc(2026, 3, 14, 0, 0));

        Assert.Equal(first, second);
        // Monday to Friday trading days; the two that end on Saturday 7 and Sunday 8 March, and the one that starts on Friday 13 March, give none.
        Assert.Equal(new[] { "LH-20260302", "LH-20260303", "LH-20260304", "LH-20260305", "LH-20260306", "LH-20260309", "LH-20260310", "LH-20260311", "LH-20260312", "LH-20260313" }, first.Where(answer => answer is not null).Select(answer => answer!.Id).ToArray());
    }

    // ------------------------------------------------------------------ the id

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(Side.Buy, "LH-20260304", 2026, 3, 4)]
    [InlineData(Side.Sell, "LL-20260304", 2026, 3, 4)]
    [InlineData(Side.Buy, "LH-20261103", 2026, 11, 3)]
    [InlineData(Side.Sell, "LL-20270101", 2027, 1, 1)]
    public void Id_FromTheDateThatNamesTheTradingDay_ReadBack(Side side, string id, int year, int month, int day)
    {
        var date = new DateTime(year, month, day);

        Assert.Equal(id, LevelBreakId.For(side, date));
        Assert.Equal(id, LevelBreakId.For(side, date.AddHours(13.0)));
        Assert.True(LevelBreakId.TryTradingDate(id, out DateTime read));
        Assert.Equal(date, read);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("RH-20260304")]
    [InlineData("RL-20260304")]
    [InlineData("ON-20260304")]
    [InlineData("BH-20260304-0000")]
    [InlineData("BL-20260304-0000")]
    [InlineData("D-20260303-1600")]
    [InlineData("S-20260303-1600")]
    [InlineData("LH-2026030")]
    [InlineData("LH-202603041")]
    [InlineData("LH-2026O304")]
    [InlineData("LH-20260230")]
    [InlineData("LH-00010101")]
    [InlineData("LL-99991231")]
    [InlineData("lh-20260304")]
    [InlineData("LX-20260304")]
    [InlineData("LH20260304X")]
    [InlineData(" LH-2026030")]
    public void Id_AnyOtherText_IsNotALevelBreakId(string? id)
    {
        Assert.False(LevelBreakId.TryTradingDate(id, out DateTime read));
        Assert.Equal(DateTime.MinValue, read);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Id_TheOtherModesReadersRefuseALevelBreakId()
    {
        foreach (string id in new[] { "LH-20260304", "LL-20260304" })
        {
            Assert.False(SessionRangeId.TryTradingDate(id, out _));
            Assert.False(OvernightId.TryTradingDate(id, out _));
        }
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Id_SideNotDefined_Refused()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => LevelBreakId.For((Side)7, Wednesday));

        Assert.Equal("side", exception.ParamName);
    }
}

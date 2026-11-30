using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.News;
using ZoneFvg.Core.Risk;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-036 (a) to (c), spec 6.1 (row CD of v0.23): when an order is placed its expiry is the
/// earliest of the normal expiry (for the kinds with their own expiry: the signal's expiry), the
/// start of the next news window of the symbol and the end of the coverage of the news calendar
/// that is trusted at the server time of the placement. With fewer than 15 minutes of life the
/// signal is skipped as ExpiryTooShort; the record names the end of the calendar's coverage only
/// when that end alone is the earliest of the three. Without a trusted calendar the news check
/// has already skipped the signal as NewsCalendarUnavailable.
/// </summary>
/// <remarks>
/// <para>EURUSD with the values of <see cref="ExecutionData"/> (pip 0.0001, spread 1 pip), all day
/// (00:00 to 24:00 UTC), the other execution parameters at their defaults: EntryExpiryBars 8, so
/// the normal expiry of a ZoneFvg, Choch or Breakout order is the server time plus 2 hours.</para>
/// <para>The week is Monday 2026-11-09 to Monday 2026-11-16 (US winter time). The calendar "of
/// the ending week" is an embedded history with one USD event on Wednesday 2026-11-11 13:30 UTC:
/// it covers Monday 2026-11-09 00:00 up to, not including, Monday 2026-11-16 00:00 UTC, and has no
/// window on Sunday or Monday. The calendar "of two weeks" has one more USD event on Wednesday
/// 2026-11-18 19:00 UTC, so its coverage ends on Monday 2026-11-23 00:00 UTC. The server time is
/// on Sunday 2026-11-15; a signal is confirmed at the last quarter hour at or before it.</para>
/// <para>The signals: the ZoneFvg buy, the Choch buy and the Breakout buy of
/// <see cref="ExecutionData"/> and <see cref="ChochExecutionData"/>; a SessionRange, an Overnight
/// and a LevelBreak buy with the entry 1.0863, the stop 1.0823 and the target 1.0943, each with
/// the expiry the test gives it.</para>
/// </remarks>
public class Exe036CoverageExpiryScenarios
{
    private const string Week = "2026-11-11 13:30,USD,High,CPI m/m\n";
    private const string TwoWeeks = Week + "2026-11-18 19:00,USD,High,FOMC Meeting Minutes\n";
    private const string CoverageText = "the end of the news calendar's coverage";

    private static readonly ExecutionParameters AllDay = new() { SessionStartUtc = TimeSpan.Zero, SessionEndUtc = TimeSpan.FromHours(24.0) };

    /// <summary>Monday 2026-11-16 00:00:00 UTC: the end of the coverage of the calendar of the ending week.</summary>
    private static readonly DateTime CoverageEnd = Monday(0, 0);

    public static IEnumerable<object[]> Kinds()
    {
        // The kind, and the expiry without the coverage bound for a placement on Sunday at 23:15:00 UTC: 2 hours later
        // (Monday 01:15) for the three kinds with the normal expiry; 12:00 New York (Monday 17:00 UTC) for SessionRange
        // and LevelBreak; 60 minutes later (Monday 00:15) for Overnight.
        yield return new object[] { "Fvg", 1, 15 };
        yield return new object[] { "Choch", 1, 15 };
        yield return new object[] { "Breakout", 1, 15 };
        yield return new object[] { "SessionRange", 17, 0 };
        yield return new object[] { "Overnight", 0, 15 };
        yield return new object[] { "LevelBreak", 17, 0 };
    }

    private static DateTime Sunday(int hour, int minute, int second = 0)
    {
        return new DateTime(2026, 11, 15, hour, minute, second, DateTimeKind.Utc);
    }

    private static DateTime Monday(int hour, int minute, int second = 0)
    {
        return new DateTime(2026, 11, 16, hour, minute, second, DateTimeKind.Utc);
    }

    // The close of the last M15 bar at or before the instant.
    private static DateTime LastBarClose(DateTime utc)
    {
        long quarter = TimeSpan.FromMinutes(15.0).Ticks;
        return new DateTime(utc.Ticks - (utc.Ticks % quarter), DateTimeKind.Utc);
    }

    private static NewsService History(string history, string extraBlackouts = "")
    {
        return new NewsService(new NewsParameters { ExtraBlackouts = extraBlackouts }, Array.Empty<NewsFeed>(), new MemoryStore(), new FakeTransport(NewsTestData.Failed()), true, history);
    }

    private static Signal Own(string id, SignalKind kind, DateTime closeUtc, DateTime expiryUtc, double atrH4)
    {
        return new Signal(id, Side.Buy, 1.0863, 1.0823, 1.0943, null, closeUtc, false, atrH4)
        {
            Kind = kind,
            Level = 1.0863,
            ExpiryUtc = expiryUtc,
        };
    }

    // The signal of the kind, confirmed at the last quarter hour at or before the server time. The expiry is used by the
    // three kinds that have their own; the other three get the normal expiry from the execution layer.
    private static Signal SignalOf(string kind, DateTime now, DateTime ownExpiryUtc)
    {
        DateTime close = LastBarClose(now);
        return kind switch
        {
            "Fvg" => ExecutionData.Buy(closeUtc: close),
            "Choch" => ChochExecutionData.Buy(closeUtc: close),
            "Breakout" => ExecutionData.BreakoutBuy(closeUtc: close),
            "SessionRange" => Own("RH-20261116", SignalKind.SessionRange, close, ownExpiryUtc, 0.004),
            "Overnight" => Own("ON-20261116", SignalKind.Overnight, close, ownExpiryUtc, 0.004),
            _ => Own("LH-20261116", SignalKind.LevelBreak, close, ownExpiryUtc, 0.002),
        };
    }

    private static Rig RigFor(string kind, NewsService news, DateTime now)
    {
        return kind == "Choch"
            ? new Rig(news, now, ChochExecutionData.BuyQuote(), ChochExecutionData.Risk, ChochExecutionData.Defaults)
            : new Rig(news, now, ExecutionData.BuyQuote(), ExecutionData.RiskDefaults, null);
    }

    // ------------------------------------------------------------------ every kind of signal

    [Theory]
    [Trait("Req", "EXE-036")]
    [MemberData(nameof(Kinds))]
    public void Evaluate_EveryKind_CoverageReachesPastTheOrdersLife_TheNormalOrTheSignalsOwnExpiry(string kind, int hour, int minute)
    {
        DateTime now = Sunday(23, 15);
        Rig rig = RigFor(kind, History(TwoWeeks), now);

        PlannedOrder order = rig.OrderOf(SignalOf(kind, now, Monday(hour, minute)));

        Assert.Equal(Monday(hour, minute), order.ExpiryUtc);
        Assert.Equal(PlaceOutcome.Placed, rig.Orders.TryPlace(order).Outcome);
        Assert.Equal(Monday(hour, minute), Assert.Single(rig.Broker.GetPendingOrders()).ExpiryUtc);
        ScenarioAssert.Global(rig.Broker);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [MemberData(nameof(Kinds))]
    public void Evaluate_EveryKind_CoverageEndsBeforeTheNormalExpiry_TheOrderEndsAtTheCoverageEnd(string kind, int hour, int minute)
    {
        DateTime now = Sunday(23, 15);
        Rig rig = RigFor(kind, History(Week), now);

        PlannedOrder order = rig.OrderOf(SignalOf(kind, now, Monday(hour, minute)));

        // Monday 00:00:00 UTC, 45 minutes after the placement, whatever the kind's own rule gives.
        Assert.True(Monday(hour, minute) > CoverageEnd);
        Assert.Equal(CoverageEnd, order.ExpiryUtc);
        Assert.Equal(DateTimeKind.Utc, order.ExpiryUtc.Kind);
        Assert.Equal(PlaceOutcome.Placed, rig.Orders.TryPlace(order).Outcome);
        Assert.Equal(CoverageEnd, Assert.Single(rig.Broker.GetPendingOrders()).ExpiryUtc);

        // The expiry is the broker's: the order is there one second before it and gone at it.
        rig.Broker.AdvanceTo(Sunday(23, 59, 59));
        Assert.Single(rig.Broker.GetPendingOrders());
        rig.Broker.AdvanceTo(CoverageEnd);
        Assert.Empty(rig.Broker.GetPendingOrders());
        Assert.Empty(rig.Events.Skips);
        ScenarioAssert.Global(rig.Broker);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [MemberData(nameof(Kinds))]
    public void Evaluate_EveryKind_NoTrustedCalendar_SkippedByTheNewsCheckAsNewsCalendarUnavailable_NoOrder(string kind, int hour, int minute)
    {
        // Monday 00:00:00 UTC is the first instant the calendar of the ending week does not cover.
        Rig rig = RigFor(kind, History(Week), CoverageEnd);

        SkipRecord skip = rig.SkipOf(SignalOf(kind, CoverageEnd, Monday(hour, minute)));

        Assert.Equal(SkipReason.NewsCalendarUnavailable, skip.Reason);
        Assert.Equal("news calendar unavailable", skip.Detail);
        Assert.Equal(CoverageEnd, skip.AtUtc);
        Assert.Empty(rig.Broker.GetPendingOrders());
    }

    // ------------------------------------------------------------------ the coverage end against the normal expiry

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData(21, 0, 0, 15, 23, 0, 0)]    // normal expiry Sunday 23:00:00, one hour before the coverage end
    [InlineData(21, 59, 59, 15, 23, 59, 59)] // normal expiry one second before the coverage end
    [InlineData(22, 0, 0, 16, 0, 0, 0)]     // normal expiry equal to the coverage end: that instant
    [InlineData(22, 0, 1, 16, 0, 0, 0)]     // the coverage end is one second before the normal expiry Monday 00:00:01
    [InlineData(22, 30, 0, 16, 0, 0, 0)]    // normal expiry Monday 00:30:00
    public void Evaluate_NormalExpiryTwoHoursAfterThePlacement_TheEarlierOfItAndTheCoverageEnd(int hour, int minute, int second, int expiryDay, int expiryHour, int expiryMinute, int expirySecond)
    {
        DateTime now = Sunday(hour, minute, second);
        Rig rig = RigFor("Fvg", History(Week), now);

        PlannedOrder order = rig.OrderOf(SignalOf("Fvg", now, default));

        Assert.Equal(new DateTime(2026, 11, expiryDay, expiryHour, expiryMinute, expirySecond, DateTimeKind.Utc), order.ExpiryUtc);
        Assert.Equal(PlaceOutcome.Placed, rig.Orders.TryPlace(order).Outcome);
        Assert.Equal(order.ExpiryUtc, Assert.Single(rig.Broker.GetPendingOrders()).ExpiryUtc);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData(15, 23, 59, 59, 15, 23, 59, 59)] // the signal's expiry one second before the coverage end
    [InlineData(16, 0, 0, 0, 16, 0, 0, 0)]       // equal to the coverage end: that instant
    [InlineData(16, 0, 0, 1, 16, 0, 0, 0)]       // the coverage end is one second before it
    [InlineData(16, 17, 0, 0, 16, 0, 0, 0)]      // 12:00 New York on Monday
    public void Evaluate_TheSignalsOwnExpiry_TheEarlierOfItAndTheCoverageEnd(int day, int hour, int minute, int second, int expiryDay, int expiryHour, int expiryMinute, int expirySecond)
    {
        DateTime now = Sunday(23, 15);
        var own = new DateTime(2026, 11, day, hour, minute, second, DateTimeKind.Utc);
        Rig rig = RigFor("LevelBreak", History(Week), now);

        PlannedOrder order = rig.OrderOf(SignalOf("LevelBreak", now, own));

        Assert.Equal(new DateTime(2026, 11, expiryDay, expiryHour, expiryMinute, expirySecond, DateTimeKind.Utc), order.ExpiryUtc);
    }

    // ------------------------------------------------------------------ the coverage end against the next window

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("Fvg", 21, 30)]        // normal expiry Sunday 23:30: window, normal expiry, coverage end
    [InlineData("LevelBreak", 22, 15)] // the signal's expiry Monday 17:00: window, coverage end, the signal's expiry
    public void Evaluate_AWindowThatStartsBeforeTheCoverageEnd_TheOrderEndsAtTheWindowStart(string kind, int hour, int minute)
    {
        // A USD event on Sunday at 23:30 UTC: its window starts at 23:00, one hour before the coverage end.
        DateTime now = Sunday(hour, minute);
        Rig rig = RigFor(kind, History(Week + "2026-11-15 23:30,USD,High,Event\n"), now);

        PlannedOrder order = rig.OrderOf(SignalOf(kind, now, Monday(17, 0)));

        Assert.Equal(Sunday(23, 0), order.ExpiryUtc);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("Fvg")]        // normal expiry Monday 01:15
    [InlineData("LevelBreak")] // the signal's expiry Monday 17:00
    public void Evaluate_AManualBlackoutOnMonday_ItsWindowStartsAfterTheCoverageEnd_TheOrderEndsAtTheCoverageEnd(string kind)
    {
        // ExtraBlackouts 2026-11-16 01:00 USD: the window starts on Monday at 00:30, before the normal expiry and
        // after the coverage end. Beyond the coverage end the other windows are not known, so the order ends there.
        DateTime now = Sunday(23, 15);
        NewsService news = History(Week, "2026-11-16 01:00 USD");
        Assert.Equal(Monday(0, 30), news.CalendarAt(now).NextWindowStart(ExecutionData.Symbol, now));
        Rig rig = RigFor(kind, news, now);

        PlannedOrder order = rig.OrderOf(SignalOf(kind, now, Monday(17, 0)));

        Assert.Equal(CoverageEnd, order.ExpiryUtc);
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    [Trait("Req", "NWS-016")]
    public void Evaluate_AMondayEventInAFileAcceptedOnSunday_TheOrderEndsAtMondaysWindow()
    {
        // The Forex Factory file of the new week, downloaded on Sunday at 22:00 UTC. It is accepted because it holds an
        // event of the next news week (NWS-016; it also holds one before Monday 00:00 UTC, Sunday 16:45 New York is 21:45
        // UTC), and it covers from Sunday 00:00 UTC to Monday 2026-11-23 00:00 UTC. Its USD event on Monday at 08:30 New
        // York (13:30 UTC) is in the calendar: the window starts at 13:00 UTC, before the signal's own expiry 17:00 UTC.
        string document = ForexFactoryDocument.Of(
            ForexFactoryDocument.Low("Visitor Arrivals m/m", "NZD", "2026-11-15T16:45:00-05:00"),
            ForexFactoryDocument.High("Empire State Manufacturing Index", "USD", "2026-11-16T08:30:00-05:00"));
        NewsService news = NewsTestData.LiveService(new MemoryStore(), new FakeTransport(NewsTestData.Ok(document)));
        Assert.Contains(news.Refresh(Sunday(22, 0)).Reports, report => report.Outcome == NewsFeedOutcome.DownloadAccepted);
        DateTime now = Sunday(23, 15);
        Assert.Equal(Monday(13, 0), news.CalendarAt(now).NextWindowStart(ExecutionData.Symbol, now));
        Assert.Equal(new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc), news.CoverageEndAt(now));
        Rig rig = RigFor("LevelBreak", news, now);

        PlannedOrder order = rig.OrderOf(SignalOf("LevelBreak", now, Monday(17, 0)));

        Assert.Equal(Monday(13, 0), order.ExpiryUtc);

        // At Monday 00:00 that file still covers the time, and Monday's window still bounds the order.
        var monday = RigFor("LevelBreak", news, CoverageEnd);
        Assert.Equal(Monday(13, 0), monday.OrderOf(SignalOf("LevelBreak", CoverageEnd, Monday(17, 0))).ExpiryUtc);
    }

    // ------------------------------------------------------------------ the life of the order and the record

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("Fvg")]
    [InlineData("LevelBreak")]
    public void Evaluate_ExactlyFifteenMinutesToTheCoverageEnd_Placed(string kind)
    {
        DateTime now = Sunday(23, 45);
        Rig rig = RigFor(kind, History(Week), now);

        PlannedOrder order = rig.OrderOf(SignalOf(kind, now, Monday(17, 0)));

        Assert.Equal(CoverageEnd, order.ExpiryUtc);
        Assert.Equal(PlaceOutcome.Placed, rig.Orders.TryPlace(order).Outcome);
        Assert.Equal(CoverageEnd, Assert.Single(rig.Broker.GetPendingOrders()).ExpiryUtc);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("Fvg")]
    [InlineData("LevelBreak")]
    public void Evaluate_OneSecondLessThanFifteenMinutesToTheCoverageEnd_ExpiryTooShortAndTheRecordNamesTheCoverage(string kind)
    {
        // 23:45:01: 14 minutes and 59 seconds, 899 / 60 minutes, are left.
        DateTime now = Sunday(23, 45, 1);
        Rig rig = RigFor(kind, History(Week), now);

        SkipRecord skip = rig.SkipOf(SignalOf(kind, now, Monday(17, 0)));

        Assert.Equal(SkipReason.ExpiryTooShort, skip.Reason);
        Assert.Equal(899.0 / 60.0, skip.Measured, 9);
        Assert.Equal(15.0, skip.Limit);
        Assert.StartsWith("order life 14.98", skip.Detail, StringComparison.Ordinal);
        Assert.EndsWith(" minutes to " + CoverageText + " at 2026-11-16 00:00:00", skip.Detail, StringComparison.Ordinal);
        Assert.Equal(now, skip.AtUtc);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("Fvg", "D-20260114-0400")]
    [InlineData("Choch", "D-20260114-0400")]
    [InlineData("Breakout", "BH-20260112-2200")]
    [InlineData("SessionRange", "RH-20261116")]
    [InlineData("Overnight", "ON-20261116")]
    [InlineData("LevelBreak", "LH-20261116")]
    public void Evaluate_FourteenMinutesToTheCoverageEnd_TheExactRecord(string kind, string id)
    {
        DateTime now = Sunday(23, 46);
        Rig rig = RigFor(kind, History(Week), now);

        SkipRecord skip = rig.SkipOf(SignalOf(kind, now, Monday(17, 0)));

        Assert.Equal(new SkipRecord(ExecutionData.Symbol, id, SkipReason.ExpiryTooShort, 14.0, 15.0, "order life 14 minutes to the end of the news calendar's coverage at 2026-11-16 00:00:00", now), skip);
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void Evaluate_OneSecondBeforeTheCoverageEnd_StillExpiryTooShort_NotNewsCalendarUnavailable()
    {
        // The calendar is trusted up to, not including, Monday 00:00:00: one second of life is left.
        DateTime now = Sunday(23, 59, 59);
        Rig rig = RigFor("LevelBreak", History(Week), now);

        SkipRecord skip = rig.SkipOf(SignalOf("LevelBreak", now, Monday(17, 0)));

        Assert.Equal(SkipReason.ExpiryTooShort, skip.Reason);
        Assert.Equal(1.0 / 60.0, skip.Measured, 9);
        Assert.EndsWith(" minutes to " + CoverageText + " at 2026-11-16 00:00:00", skip.Detail, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData(Week)]
    [InlineData(TwoWeeks)]
    public void Evaluate_LessThanFifteenMinutesToAWindow_TheRecordIsTheOneOfToday(string history)
    {
        // A USD event on Sunday at 23:59 UTC: its window starts at 23:29, 14 minutes after 23:15 and before the coverage end.
        DateTime now = Sunday(23, 15);
        Rig rig = RigFor("LevelBreak", History(history + "2026-11-15 23:59,USD,High,Event\n"), now);

        SkipRecord skip = rig.SkipOf(SignalOf("LevelBreak", now, Monday(17, 0)));

        Assert.Equal(new SkipRecord(ExecutionData.Symbol, "LH-20261116", SkipReason.ExpiryTooShort, 14.0, 15.0, "order life 14 minutes to the news window at 2026-11-15 23:29:00", now), skip);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData(Week)]
    [InlineData(TwoWeeks)]
    public void Evaluate_LessThanFifteenMinutesToTheSignalsOwnExpiry_TheRecordIsTheOneOfToday(string history)
    {
        // The signal's own expiry is Sunday 23:29, 14 minutes after 23:15 and before the coverage end.
        DateTime now = Sunday(23, 15);
        Rig rig = RigFor("LevelBreak", History(history), now);

        SkipRecord skip = rig.SkipOf(SignalOf("LevelBreak", now, Sunday(23, 29)));

        Assert.Equal(new SkipRecord(ExecutionData.Symbol, "LH-20261116", SkipReason.ExpiryTooShort, 14.0, 15.0, "order life 14 minutes to the news window at 2026-11-15 23:29:00", now), skip);
        Assert.DoesNotContain(CoverageText, skip.Detail, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void Evaluate_TheCoverageEndEqualsTheSignalsOwnExpiry_LessThanFifteenMinutes_TheRecordIsTheOneOfToday()
    {
        // Both are Monday 00:00:00, 14 minutes after 23:46: the coverage end is not alone the earliest.
        DateTime now = Sunday(23, 46);
        Rig rig = RigFor("LevelBreak", History(Week), now);

        SkipRecord skip = rig.SkipOf(SignalOf("LevelBreak", now, CoverageEnd));

        Assert.Equal(new SkipRecord(ExecutionData.Symbol, "LH-20261116", SkipReason.ExpiryTooShort, 14.0, 15.0, "order life 14 minutes to the news window at 2026-11-16 00:00:00", now), skip);
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void Evaluate_TheCoverageEndEqualsTheWindowStart_LessThanFifteenMinutes_TheRecordIsTheOneOfToday()
    {
        // ExtraBlackouts 2026-11-16 00:30 USD: the window starts on Monday at 00:00:00, the instant the coverage ends.
        DateTime now = Sunday(23, 46);
        NewsService news = History(Week, "2026-11-16 00:30 USD");
        Assert.Equal(CoverageEnd, news.CalendarAt(now).NextWindowStart(ExecutionData.Symbol, now));
        Rig rig = RigFor("Fvg", news, now);

        SkipRecord skip = rig.SkipOf(SignalOf("Fvg", now, default));

        Assert.Equal(new SkipRecord(ExecutionData.Symbol, ExecutionData.BuyZone, SkipReason.ExpiryTooShort, 14.0, 15.0, "order life 14 minutes to the news window at 2026-11-16 00:00:00", now), skip);
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void Evaluate_AWindowAfterTheCoverageEnd_LessThanFifteenMinutesToTheCoverageEnd_TheRecordNamesTheCoverage()
    {
        // ExtraBlackouts 2026-11-16 00:31 USD: the window starts at 00:01:00, one minute after the coverage end.
        DateTime now = Sunday(23, 46);
        Rig rig = RigFor("Fvg", History(Week, "2026-11-16 00:31 USD"), now);

        SkipRecord skip = rig.SkipOf(SignalOf("Fvg", now, default));

        Assert.Equal(new SkipRecord(ExecutionData.Symbol, ExecutionData.BuyZone, SkipReason.ExpiryTooShort, 14.0, 15.0, "order life 14 minutes to the end of the news calendar's coverage at 2026-11-16 00:00:00", now), skip);
    }

    // ------------------------------------------------------------------ the live calendar

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData(false)]
    [InlineData(true)]
    public void Evaluate_LiveCalendarWithoutTrustedData_NewsCalendarUnavailable_NoOrder(bool refreshed)
    {
        // Never refreshed, or refreshed with a failed download: no source has data.
        DateTime now = Sunday(23, 15);
        NewsService news = NewsTestData.LiveService(new MemoryStore(), new FakeTransport(NewsTestData.Failed()));
        if (refreshed)
        {
            news.Refresh(Sunday(22, 0));
        }

        Assert.Null(news.CoverageEndAt(now));
        Rig rig = RigFor("LevelBreak", news, now);

        SkipRecord skip = rig.SkipOf(SignalOf("LevelBreak", now, Monday(17, 0)));

        Assert.Equal(SkipReason.NewsCalendarUnavailable, skip.Reason);
        Assert.Empty(rig.Broker.GetPendingOrders());
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void Evaluate_LiveCalendarOfTheEndingWeek_TheOwnersRealExport_TheOrderEndsAtMondayMidnightUtc()
    {
        // The owner's real export of the week of 2026-11-09, fetched on Saturday at 20:00 UTC: 27 hours and 15 minutes
        // old on Sunday at 23:15, so trusted (NewsMaxCacheHours 48); its last USD window ended on Friday.
        NewsService news = NewsTestData.LiveService(new MemoryStore(), new FakeTransport(NewsTestData.Ok(NewsTestData.Sample)));
        Assert.Contains(news.Refresh(new DateTime(2026, 11, 14, 20, 0, 0, DateTimeKind.Utc)).Reports, report => report.Outcome == NewsFeedOutcome.DownloadAccepted);
        DateTime now = Sunday(23, 15);
        Assert.Null(news.CalendarAt(now).NextWindowStart(ExecutionData.Symbol, now));
        Rig rig = RigFor("LevelBreak", news, now);

        PlannedOrder order = rig.OrderOf(SignalOf("LevelBreak", now, Monday(17, 0)));

        Assert.Equal(CoverageEnd, order.ExpiryUtc);
    }

    /// <summary>The pre-trade filters and the order manager of one EURUSD instance on a <see cref="FakeBroker"/>, with the news service the test gives.</summary>
    private sealed class Rig
    {
        internal Rig(NewsService news, DateTime now, SymbolInfo symbol, RiskParameters risk, ChochParameters? choch)
        {
            Broker = ExecutionHarness.DefaultBroker(symbol, now);
            Filters = new PreTradeFilters(AllDay, ExecutionData.SignalDefaults, risk, Broker, news, Events, choch: choch);
            Orders = new OrderManager(Broker, new RequestCounter(risk), Events);
        }

        internal FakeBroker Broker { get; }

        internal RecordingEvents Events { get; } = new();

        internal PreTradeFilters Filters { get; }

        internal OrderManager Orders { get; }

        /// <summary>The planned order of an evaluation that must pass; no skip may be recorded.</summary>
        internal PlannedOrder OrderOf(Signal signal)
        {
            PreTradeResult result = Evaluate(signal);
            string why = result.Skip is null ? string.Empty : result.Skip.Reason + ": " + result.Skip.Detail;
            Assert.True(result.IsAllowed, "expected an order but the signal was skipped with " + why);
            Assert.Empty(Events.Skips);
            return result.Order!;
        }

        /// <summary>The one skip of an evaluation that must be skipped: the only record, and nothing was sent to the broker.</summary>
        internal SkipRecord SkipOf(Signal signal)
        {
            PreTradeResult result = Evaluate(signal);
            Assert.False(result.IsAllowed);
            Assert.Null(result.Order);
            Assert.Same(result.Skip, Assert.Single(Events.Skips));
            Assert.Equal(0, Broker.WriteRequestCount);
            return result.Skip!;
        }

        private PreTradeResult Evaluate(Signal signal)
        {
            var context = new PreTradeContext(ExecutionData.Symbol, BotState.Running, Array.Empty<Zone>(), Orders.HasUnresolved(ExecutionData.Symbol));
            return Filters.Evaluate(signal, context);
        }
    }
}

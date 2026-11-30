using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.News;
using static ZoneFvg.Core.Tests.NewsTestData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-036 (a) and (d), spec 6.1 and 6.2: <see cref="NewsService.CoverageEndAt"/> gives the end of
/// the coverage of the news calendar at an instant, or no value. Live it is the latest coverage
/// end among the sources whose data is trusted at the instant (NWS-007, NWS-008); in a backtest
/// the coverage end of the embedded history while the history covers the instant. It reads state
/// only.
/// </summary>
/// <remarks>
/// <para>Live: the owner's real Forex Factory export, whose Monday-based UTC week is 2026-11-09
/// 00:00 to 2026-11-16 00:00. T0 is Wednesday 2026-11-11 12:00 UTC. Data fetched at T0 is trusted
/// from T0 to T0 + 48 hours (Friday 2026-11-13 12:00), both included, and its coverage ends on
/// Monday 2026-11-16 00:00, which is not covered any more.</para>
/// <para>The second source is an in-test list with a coverage chosen by the test (owner decision
/// of 2026-11-14: Forex Factory alone in production).</para>
/// <para>History: events on Tuesday 2026-11-10 and Thursday 2026-11-12, so the coverage is the
/// same week, Monday 2026-11-09 00:00 to Monday 2026-11-16 00:00.</para>
/// </remarks>
public class NewsServiceCoverageEndTests
{
    private const string SecondUrl = "https://second.invalid/calendar";
    private const string DataKey = "news.ForexFactory.data";
    private const string History = "2026-11-10 13:30,USD,High,CPI m/m\n2026-11-12 07:00,GBP,High,GDP m/m\n";
    private const string GoodEvent = "{\"timeUtc\":\"2026-11-10T13:30:00.0000000Z\",\"currency\":\"USD\",\"impact\":\"High\",\"title\":\"CPI\",\"source\":\"ForexFactory\"}";

    private static readonly DateTime T0 = SampleWednesday;
    private static readonly DateTime WeekStart = Utc(2026, 11, 9, 0, 0);
    private static readonly DateTime WeekEnd = Utc(2026, 11, 16, 0, 0);

    private static NewsService Fetched(DateTime atUtc, NewsParameters? parameters = null)
    {
        NewsService service = LiveService(new MemoryStore(), new FakeTransport(Ok(Sample)), parameters);
        Assert.Contains(service.Refresh(atUtc).Reports, report => report.Outcome == NewsFeedOutcome.DownloadAccepted);
        return service;
    }

    // Forex Factory first, then a list source "Second" that covers 2026-11-09 00:00 up to the given end.
    private static NewsService TwoFeedService(FakeTransport http, DateTime secondEnd)
    {
        var second = new ListParser("Second", new[] { Event("JPY", Utc(2026, 11, 12, 0, 0), source: "Second") }, WeekStart, secondEnd);
        return new NewsService(Parameters(), new[] { ForexFactoryFeed(), new NewsFeed(SecondUrl, second) }, new MemoryStore(), http, false, string.Empty);
    }

    private static Func<string, HttpResult> Feeds(bool forexFactoryUp, bool secondUp)
    {
        return url => url == FeedUrl
            ? (forexFactoryUp ? Ok(Sample) : Failed())
            : (secondUp ? Ok("ok") : Failed());
    }

    private static NewsService Backtest(string history)
    {
        return new NewsService(Parameters(), Array.Empty<NewsFeed>(), new MemoryStore(), new FakeTransport(Failed()), true, history);
    }

    // ------------------------------------------------------------------ live: one source

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_OneTrustedSource_ItsCoverageEndAsAUtcInstant()
    {
        NewsService service = Fetched(T0);

        DateTime? end = service.CoverageEndAt(T0);

        Assert.Equal(WeekEnd, end);
        Assert.Equal(DateTimeKind.Utc, end!.Value.Kind);
        Assert.Equal(WeekEnd, service.CoverageEndAt(T0.AddHours(1.0)));
        Assert.Equal(WeekEnd, service.CoverageEndAt(Utc(2026, 11, 13, 11, 59, 59)));
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("never refreshed")]
    [InlineData("download failed")]
    [InlineData("download rejected")]
    public void CoverageEndAt_NoData_NoValue(string why)
    {
        HttpResult response = why == "download rejected" ? Ok("<html><body>Request Denied</body></html>") : Failed();
        NewsService service = LiveService(new MemoryStore(), new FakeTransport(response));
        if (why != "never refreshed")
        {
            Assert.Equal(NewsStatus.Unavailable, service.Refresh(T0).Status);
        }

        Assert.Null(service.CoverageEndAt(T0));
        Assert.Null(service.CoverageEndAt(T0.AddHours(1.0)));
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_DataFetchedAfterTheInstant_NoValue()
    {
        NewsService service = Fetched(T0);

        Assert.Null(service.CoverageEndAt(T0.AddSeconds(-1.0)));
        Assert.Null(service.CoverageEndAt(WeekStart));
        Assert.Equal(WeekEnd, service.CoverageEndAt(T0));
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_DataOlderThanNewsMaxCacheHours_NoValue()
    {
        // Fetched Wednesday 12:00; 48 hours later is Friday 12:00, still inside the covered week.
        NewsService service = Fetched(T0);

        Assert.Equal(WeekEnd, service.CoverageEndAt(T0.AddHours(48.0).AddSeconds(-1.0)));
        Assert.Equal(WeekEnd, service.CoverageEndAt(T0.AddHours(48.0)));
        Assert.Null(service.CoverageEndAt(T0.AddHours(48.0).AddSeconds(1.0)));
        Assert.Null(service.CoverageEndAt(Utc(2026, 11, 15, 23, 59, 59)));
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_CustomNewsMaxCacheHours_IsTheLimit()
    {
        NewsService service = Fetched(T0, new NewsParameters { NewsMaxCacheHours = 24 });

        Assert.Equal(WeekEnd, service.CoverageEndAt(T0.AddHours(24.0)));
        Assert.Null(service.CoverageEndAt(T0.AddHours(24.0).AddSeconds(1.0)));
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_OneSecondBeforeTheCoverageEnd_TheValue_ExactlyAtItAndAfterIt_NoValue()
    {
        // Fetched on Sunday 2026-11-15 12:00, still in the sample's week: twelve hours old at Monday 00:00.
        NewsService service = Fetched(Utc(2026, 11, 15, 12, 0));

        Assert.Equal(WeekEnd, service.CoverageEndAt(Utc(2026, 11, 15, 23, 59, 59)));
        Assert.Null(service.CoverageEndAt(WeekEnd));
        Assert.Null(service.CoverageEndAt(WeekEnd.AddSeconds(1.0)));
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_InstantBeforeTheCoverageStart_NoValue()
    {
        // A cached document fetched at 12:00 whose coverage starts at 13:00 of the same day. No download can produce
        // it (a download is accepted only when it covers its own time, NWS-005); the cache is read as it is.
        var store = new MemoryStore();
        store.Values[DataKey] = "{\"fetchedUtc\":\"2026-11-11T12:00:00.0000000Z\",\"coverageStartUtc\":\"2026-11-11T13:00:00.0000000Z\","
            + "\"coverageEndUtc\":\"2026-11-16T00:00:00.0000000Z\",\"events\":[" + GoodEvent + "]}";
        NewsService service = LiveService(store, new FakeTransport(Failed()));
        Assert.Contains(service.Refresh(T0).Reports, report => report.Outcome == NewsFeedOutcome.CacheLoaded);

        Assert.Null(service.CoverageEndAt(T0));
        Assert.Null(service.CoverageEndAt(Utc(2026, 11, 11, 12, 59, 59)));
        Assert.Equal(WeekEnd, service.CoverageEndAt(Utc(2026, 11, 11, 13, 0)));
    }

    // ------------------------------------------------------------------ live: two sources

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData(18, 18)] // the second source ends later: its end
    [InlineData(13, 16)] // the second source ends earlier: the end of the first
    [InlineData(16, 16)] // both end at the same instant
    public void CoverageEndAt_TwoTrustedSources_TheLaterEnd(int secondEndDay, int expectedDay)
    {
        var http = new FakeTransport(Failed()) { Respond = Feeds(true, true) };
        NewsService service = TwoFeedService(http, Utc(2026, 11, secondEndDay, 0, 0));
        Assert.Equal(2, service.Refresh(T0).Reports.Count(report => report.Outcome == NewsFeedOutcome.DownloadAccepted));

        Assert.Equal(Utc(2026, 11, expectedDay, 0, 0), service.CoverageEndAt(T0));
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData(true, false, 16)]
    [InlineData(false, true, 18)]
    public void CoverageEndAt_OnlyOneOfTwoSourcesHasData_ThatSourcesEnd(bool forexFactoryUp, bool secondUp, int expectedDay)
    {
        var http = new FakeTransport(Failed()) { Respond = Feeds(forexFactoryUp, secondUp) };
        NewsService service = TwoFeedService(http, Utc(2026, 11, 18, 0, 0));
        service.Refresh(T0);

        Assert.Equal(Utc(2026, 11, expectedDay, 0, 0), service.CoverageEndAt(T0));
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_TheFirstSourcesCoverageHasEnded_TheSecondSourcesEnd()
    {
        // Both fetched on Sunday 2026-11-15 12:00. On Monday 06:00 the Forex Factory week has ended; the second
        // source, 18 hours old, covers up to Wednesday 2026-11-18 00:00.
        var http = new FakeTransport(Failed()) { Respond = Feeds(true, true) };
        NewsService service = TwoFeedService(http, Utc(2026, 11, 18, 0, 0));
        service.Refresh(Utc(2026, 11, 15, 12, 0));

        Assert.Equal(Utc(2026, 11, 18, 0, 0), service.CoverageEndAt(Utc(2026, 11, 15, 23, 59, 59)));
        Assert.Equal(Utc(2026, 11, 18, 0, 0), service.CoverageEndAt(Utc(2026, 11, 16, 6, 0)));
        Assert.Null(service.CoverageEndAt(Utc(2026, 11, 18, 0, 0)));
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_TheSecondSourcesCoverageHasEnded_TheFirstSourcesEnd()
    {
        // Both fetched at T0. The second source covers up to Friday 2026-11-13 00:00; on Friday 06:00 (42 hours old)
        // only the Forex Factory data is trusted.
        var http = new FakeTransport(Failed()) { Respond = Feeds(true, true) };
        NewsService service = TwoFeedService(http, Utc(2026, 11, 13, 0, 0));
        service.Refresh(T0);

        Assert.Equal(WeekEnd, service.CoverageEndAt(Utc(2026, 11, 12, 23, 59, 59)));
        Assert.Equal(WeekEnd, service.CoverageEndAt(Utc(2026, 11, 13, 6, 0)));
    }

    // ------------------------------------------------------------------ the embedded history

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData(8, 23, 59, 59, false)]  // one second before its start
    [InlineData(9, 0, 0, 0, true)]      // its start
    [InlineData(12, 7, 0, 0, true)]
    [InlineData(15, 23, 59, 59, true)]  // one second before its end
    [InlineData(16, 0, 0, 0, false)]    // its end
    [InlineData(16, 0, 0, 1, false)]
    [InlineData(30, 12, 0, 0, false)]   // long after it
    public void CoverageEndAt_History_ItsEndWhileItCoversTheInstant_NoValueBeforeItsStartAtItsEndAndAfterIt(int day, int hour, int minute, int second, bool covered)
    {
        NewsService service = Backtest(History);

        DateTime? end = service.CoverageEndAt(Utc(2026, 11, day, hour, minute, second));

        if (covered)
        {
            Assert.Equal(WeekEnd, end);
            Assert.Equal(DateTimeKind.Utc, end!.Value.Kind);
        }
        else
        {
            Assert.Null(end);
        }
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_HistoryOfSeveralWeeks_TheMondayAfterTheWeekOfItsLastEvent()
    {
        // The lines are not in time order: the earliest event is Wednesday 2026-03-04, the latest Wednesday 2026-11-18.
        NewsService service = Backtest("2026-11-18 13:30,USD,High,Late\n2026-03-04 13:30,USD,High,Early\n2026-06-01 13:30,USD,High,Middle\n");

        Assert.Null(service.CoverageEndAt(Utc(2026, 3, 1, 23, 59, 59)));
        Assert.Equal(Utc(2026, 11, 23, 0, 0), service.CoverageEndAt(Utc(2026, 3, 2, 0, 0)));
        Assert.Equal(Utc(2026, 11, 23, 0, 0), service.CoverageEndAt(Utc(2026, 6, 14, 22, 15)));
        Assert.Equal(Utc(2026, 11, 23, 0, 0), service.CoverageEndAt(Utc(2026, 11, 22, 23, 59, 59)));
        Assert.Null(service.CoverageEndAt(Utc(2026, 11, 23, 0, 0)));
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("2026-11-10 13:30,USD,High,CPI m/m\nbroken")]
    [InlineData("")]
    [InlineData("# only a comment\n")]
    public void CoverageEndAt_RejectedHistory_NoValue(string history)
    {
        NewsService service = Backtest(history);

        Assert.Null(service.CoverageEndAt(Utc(2026, 11, 10, 12, 0)));
        Assert.Null(service.CoverageEndAt(T0));
    }

    // ------------------------------------------------------------------ arguments and side effects

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_TimeNotUtc_Throws()
    {
        NewsService live = Fetched(T0);
        NewsService backtest = Backtest(History);

        foreach (DateTimeKind kind in new[] { DateTimeKind.Local, DateTimeKind.Unspecified })
        {
            DateTime time = DateTime.SpecifyKind(T0, kind);
            Assert.Equal("nowUtc", Assert.Throws<ArgumentException>(() => live.CoverageEndAt(time)).ParamName);
            Assert.Equal("nowUtc", Assert.Throws<ArgumentException>(() => backtest.CoverageEndAt(time)).ParamName);
        }
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_Live_ReadsStateOnly_NoFetchNoStoreAccessAndNoNewCalendar()
    {
        var store = new MemoryStore();
        var http = new FakeTransport(Ok(Sample));
        NewsService service = LiveService(store, http);
        NewsUpdate first = service.Refresh(T0);
        int calls = http.Calls;
        int gets = store.Gets;
        int sets = store.Sets;
        string cached = store.Values[DataKey];

        // Every hour of November 2026: before the fetch, while the data is trusted, after 48 hours and after the week.
        int values = 0;
        for (DateTime t = Utc(2026, 11, 1, 0, 0); t < Utc(2026, 12, 1, 0, 0); t = t.AddHours(1.0))
        {
            values += service.CoverageEndAt(t).HasValue ? 1 : 0;
        }

        // T0 to T0 + 48 hours, both included, on the hour: 49 instants.
        Assert.Equal(49, values);
        Assert.Equal(calls, http.Calls);
        Assert.Equal(gets, store.Gets);
        Assert.Equal(sets, store.Sets);
        Assert.Equal(cached, store.Values[DataKey]);
        Assert.Same(first.Calendar, service.CalendarAt(T0));
        NewsUpdate next = service.Refresh(T0.AddMinutes(1.0));
        Assert.False(next.CalendarChanged);
        Assert.Same(first.Calendar, next.Calendar);
        Assert.Empty(next.Reports);
    }

    [Fact]
    [Trait("Req", "EXE-036")]
    public void CoverageEndAt_WithoutData_DoesNotFetchOrReadTheStore()
    {
        var store = new MemoryStore();
        var http = new FakeTransport(Ok(Sample));
        NewsService live = LiveService(store, http);
        var backtestStore = new MemoryStore();
        var backtestHttp = new FakeTransport(Ok(Sample));
        var backtest = new NewsService(Parameters(), new[] { ForexFactoryFeed() }, backtestStore, backtestHttp, true, History);

        Assert.Null(live.CoverageEndAt(T0));
        Assert.Equal(WeekEnd, backtest.CoverageEndAt(T0));

        Assert.Equal(0, http.Calls);
        Assert.Equal(0, store.Gets);
        Assert.Equal(0, store.Sets);
        Assert.Equal(0, backtestHttp.Calls);
        Assert.Equal(0, backtestStore.Gets);
        Assert.Equal(0, backtestStore.Sets);
    }

    [Theory]
    [Trait("Req", "EXE-036")]
    [InlineData("live, one source")]
    [InlineData("live, two sources")]
    [InlineData("history")]
    public void CoverageEndAt_HasAValue_ExactlyWhileTheStatusIsAvailable_AndTheValueLiesAfterTheInstant(string mode)
    {
        // EXE-036 (c): without a coverage end the calendar is Unavailable (NWS-008), and the other way round.
        NewsService service;
        if (mode == "history")
        {
            service = Backtest(History);
        }
        else if (mode == "live, one source")
        {
            service = Fetched(T0);
        }
        else
        {
            var http = new FakeTransport(Failed()) { Respond = Feeds(true, true) };
            service = TwoFeedService(http, Utc(2026, 11, 13, 0, 0));
            service.Refresh(T0);
        }

        var instants = new List<DateTime>();
        for (DateTime t = Utc(2026, 11, 8, 0, 0); t <= Utc(2026, 11, 17, 0, 0); t = t.AddMinutes(15.0))
        {
            instants.Add(t);
        }

        foreach (DateTime edge in new[] { WeekStart, T0, T0.AddHours(48.0), Utc(2026, 11, 13, 0, 0), WeekEnd })
        {
            instants.Add(edge.AddSeconds(-1.0));
            instants.Add(edge.AddSeconds(1.0));
        }

        int available = 0;
        foreach (DateTime t in instants)
        {
            DateTime? end = service.CoverageEndAt(t);
            bool statusAvailable = service.StatusAt(t) == NewsStatus.Available;
            Assert.True(end.HasValue == statusAvailable, "at " + Invariant.Second(t) + " the coverage end is " + (end.HasValue ? "given" : "missing") + " while the status is " + (statusAvailable ? "Available" : "Unavailable"));
            if (end.HasValue)
            {
                available++;
                Assert.True(end.Value > t, "at " + Invariant.Second(t) + " the coverage end does not lie after the instant");
                Assert.Equal(DateTimeKind.Utc, end.Value.Kind);
            }
        }

        Assert.InRange(available, 100, instants.Count - 100);
    }
}

using Xunit;
using ZoneFvg.Core.News;
using Doc = ZoneFvg.Core.Tests.ForexFactoryDocument;
using static ZoneFvg.Core.Tests.NewsTestData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// NWS-016 (spec 6.2, row CG of v0.24): the acceptance and the coverage of a Forex Factory
/// download made on a Sunday (UTC). Every instant below was worked out by hand.
/// </summary>
/// <remarks>
/// <para>The Sunday is 2026-11-15 (New York winter time, UTC-5). Its news week, the ending week,
/// runs from Monday 2026-11-09 00:00 UTC up to, not including, Monday 2026-11-16 00:00 UTC. The
/// next news week runs from Monday 2026-11-16 00:00 UTC to Monday 2026-11-23 00:00 UTC. In the
/// export's New York time: 2026-11-15T19:00:00-05:00 is 2026-11-16 00:00:00 UTC, the start of
/// the next week; 2026-11-22T18:59:59-05:00 is 2026-11-22 23:59:59 UTC, one second before its
/// end; 2026-11-22T19:00:00-05:00 is 2026-11-23 00:00:00 UTC, its end; 2026-11-15T18:59:59-05:00
/// is 2026-11-15 23:59:59 UTC, the last second of the ending week.</para>
/// <para>An accepted Sunday download with an event of the next week covers from Sunday
/// 2026-11-15 00:00 UTC to Monday 2026-11-23 00:00 UTC. Every other accepted download covers
/// the news week of its download time.</para>
/// </remarks>
public class Nws016SundayDownloadTests
{
    private const string NextWeekStart = "2026-11-15T19:00:00-05:00";
    private const string NextWeekLastSecond = "2026-11-22T18:59:59-05:00";
    private const string NextWeekEnd = "2026-11-22T19:00:00-05:00";
    private const string EndingWeekLastSecond = "2026-11-15T18:59:59-05:00";
    private const string EndingWeekThursday = "2026-11-12T08:30:00-05:00";
    private const string NextWeekWednesday = "2026-11-18T14:00:00-05:00";

    private static readonly DateTime SundayStart = Utc(2026, 11, 15, 0, 0);
    private static readonly DateTime EndingWeekStart = Utc(2026, 11, 9, 0, 0);
    private static readonly DateTime Monday = Utc(2026, 11, 16, 0, 0);
    private static readonly DateTime MondayAfterNext = Utc(2026, 11, 23, 0, 0);

    private static NewsParseResult Parse(DateTime nowUtc, params Doc.Line[] events)
    {
        return new ForexFactoryParser().Parse(Doc.Of(events), nowUtc);
    }

    // ------------------------------------------------------------------ the download time

    [Theory]
    [Trait("Req", "NWS-016")]
    [InlineData(15, 0, 0, 0)]    // Sunday 00:00:00 UTC, the first second of the Sunday
    [InlineData(15, 0, 0, 1)]    // one second later
    [InlineData(15, 22, 0, 0)]   // Sunday evening
    [InlineData(15, 23, 59, 59)] // the last second of the Sunday
    public void Parse_OnASunday_OnlyNextWeekEvents_AcceptedFromSundayMidnightToTheMondayAfterNext(int day, int hour, int minute, int second)
    {
        NewsParseResult result = Parse(Utc(2026, 11, day, hour, minute, second), Doc.High("FOMC Statement", "USD", NextWeekWednesday));

        Assert.True(result.IsValid, result.Reason);
        Assert.Equal(SundayStart, result.CoverageStartUtc);
        Assert.Equal(MondayAfterNext, result.CoverageEndUtc);
        Assert.Equal(DateTimeKind.Utc, result.CoverageStartUtc.Kind);
        Assert.Equal("1 events, next week included", result.Reason);
        Assert.Equal(Utc(2026, 11, 18, 19, 0), Assert.Single(result.Events).TimeUtc);
    }

    [Fact]
    [Trait("Req", "NWS-016")]
    public void Parse_OnSaturdayAt235959_OnlyNextWeekEvents_RejectedAsBefore()
    {
        // Saturday 2026-11-14 23:59:59 UTC, one second before the Sunday: its week is the ending week only.
        NewsParseResult result = Parse(Utc(2026, 11, 14, 23, 59, 59), Doc.High("FOMC Statement", "USD", NextWeekWednesday));

        Assert.False(result.IsValid);
        Assert.False(result.HasMalformedEvent);
        Assert.Equal("The document has no event in the current week from 2026-11-09 00:00 UTC.", result.Reason);
        Assert.Empty(result.Events);
    }

    [Fact]
    [Trait("Req", "NWS-016")]
    public void Parse_OnMonday_OnlyEventsOfTheWeekAfter_RejectedAsBefore()
    {
        // Monday 2026-11-16 12:00 UTC: its week runs to 2026-11-23 00:00 UTC. The only event, Wednesday 2026-11-25 19:00
        // UTC, is in the week after: a Monday knows no next week.
        NewsParseResult result = Parse(Utc(2026, 11, 16, 12, 0), Doc.High("FOMC Statement", "USD", "2026-11-25T14:00:00-05:00"));

        Assert.False(result.IsValid);
        Assert.Equal("The document has no event in the current week from 2026-11-16 00:00 UTC.", result.Reason);
    }

    [Fact]
    [Trait("Req", "NWS-016")]
    public void Parse_OnMonday_EventsOfItsWeek_CoverThatWeekOnly()
    {
        // The same new-week file downloaded on Monday 00:00:00 UTC: the event is in the current week, coverage to 2026-11-23.
        NewsParseResult result = Parse(Monday, Doc.High("FOMC Statement", "USD", NextWeekWednesday));

        Assert.True(result.IsValid, result.Reason);
        Assert.Equal(Monday, result.CoverageStartUtc);
        Assert.Equal(MondayAfterNext, result.CoverageEndUtc);
        Assert.Equal("1 events", result.Reason);
    }

    // ------------------------------------------------------------------ the bounds of the next week

    [Theory]
    [Trait("Req", "NWS-016")]
    [InlineData(NextWeekStart)]
    [InlineData(NextWeekLastSecond)]
    public void Parse_OnASunday_AnEventAtTheStartOrOneSecondBeforeTheEndOfTheNextWeek_Accepted(string date)
    {
        NewsParseResult result = Parse(Utc(2026, 11, 15, 22, 0), Doc.Low("Event", "NZD", date));

        Assert.True(result.IsValid, result.Reason);
        Assert.Equal(SundayStart, result.CoverageStartUtc);
        Assert.Equal(MondayAfterNext, result.CoverageEndUtc);
    }

    [Fact]
    [Trait("Req", "NWS-016")]
    public void Parse_OnASunday_AnEventAtTheEndOfTheNextWeekOnly_RejectedNamingBothWeeks()
    {
        // 2026-11-23 00:00:00 UTC is the end, exclusive, of the next week: no event in the ending week and none in the next.
        NewsParseResult result = Parse(Utc(2026, 11, 15, 22, 0), Doc.Low("Event", "NZD", NextWeekEnd));

        Assert.False(result.IsValid);
        Assert.Equal("The document has no event in the current week from 2026-11-09 00:00 UTC nor in the next week from 2026-11-16 00:00 UTC.", result.Reason);
    }

    [Fact]
    [Trait("Req", "NWS-016")]
    public void Parse_OnASunday_AnEventOneSecondBeforeTheNextWeekOnly_TheEndingWeekAsBefore()
    {
        // 2026-11-15 23:59:59 UTC lies in the ending week: the old path, coverage 2026-11-09 to 2026-11-16.
        NewsParseResult result = Parse(Utc(2026, 11, 15, 22, 0), Doc.Low("Event", "NZD", EndingWeekLastSecond));

        Assert.True(result.IsValid, result.Reason);
        Assert.Equal(EndingWeekStart, result.CoverageStartUtc);
        Assert.Equal(Monday, result.CoverageEndUtc);
        Assert.Equal("1 events", result.Reason);
    }

    [Fact]
    [Trait("Req", "NWS-016")]
    public void Parse_OnASunday_EventsOfBothWeeks_TheNextWeekDecides()
    {
        NewsParseResult result = Parse(
            Utc(2026, 11, 15, 22, 0),
            Doc.High("CPI m/m", "USD", EndingWeekThursday),
            Doc.High("FOMC Statement", "USD", NextWeekWednesday));

        Assert.True(result.IsValid, result.Reason);
        Assert.Equal(SundayStart, result.CoverageStartUtc);
        Assert.Equal(MondayAfterNext, result.CoverageEndUtc);
        Assert.Equal(2, result.Events.Count);
        Assert.Equal("2 events, next week included", result.Reason);
    }

    [Fact]
    [Trait("Req", "NWS-016")]
    public void Parse_TheOwnersRealSampleOnSunday20261108_TheNextWeekIsIncluded()
    {
        // The sample's events run from Sunday 2026-11-08 22:30 UTC to 2026-11-14 11:00 UTC: on Sunday 2026-11-08 the
        // events from Monday 2026-11-09 on are of the next week, so it covers 2026-11-08 00:00 to 2026-11-16 00:00 UTC.
        NewsParseResult result = new ForexFactoryParser().Parse(Sample, Utc(2026, 11, 8, 23, 0));

        Assert.True(result.IsValid, result.Reason);
        Assert.Equal(Utc(2026, 11, 8, 0, 0), result.CoverageStartUtc);
        Assert.Equal(Monday, result.CoverageEndUtc);
        Assert.Equal("106 events, next week included", result.Reason);
    }

    // ------------------------------------------------------------------ the news service

    [Fact]
    [Trait("Req", "NWS-016")]
    public void Refresh_OnASunday_TheNewWeekFile_TrustedPastMondayMidnight_WithItsWindows()
    {
        // Downloaded on Sunday 22:00 UTC; trusted for 48 hours (NewsMaxCacheHours), to Tuesday 22:00 UTC. A red USD event on
        // Monday 08:30 New York = 13:30 UTC: its window starts at 13:00 UTC.
        NewsService news = LiveService(new MemoryStore(), new FakeTransport(Ok(Doc.Of(
            Doc.High("Empire State Manufacturing Index", "USD", "2026-11-16T08:30:00-05:00"),
            Doc.High("FOMC Statement", "USD", NextWeekWednesday)))));

        Assert.Contains(news.Refresh(Utc(2026, 11, 15, 22, 0)).Reports, report => report.Outcome == NewsFeedOutcome.DownloadAccepted);

        Assert.Equal(MondayAfterNext, news.CoverageEndAt(Utc(2026, 11, 15, 23, 15)));
        Assert.Equal(MondayAfterNext, news.CoverageEndAt(Monday));
        Assert.Equal(NewsStatus.Available, news.StatusAt(Monday));
        Assert.Equal(Utc(2026, 11, 16, 13, 0), news.CalendarAt(Utc(2026, 11, 15, 23, 15)).NextWindowStart("XAUUSD", Utc(2026, 11, 15, 23, 15)));
    }

    [Fact]
    [Trait("Req", "NWS-016")]
    public void Refresh_OnASunday_AFileOfNeitherWeek_RejectedAndTheEndingWeekKept()
    {
        // The ending week's file, downloaded on Saturday 20:00 UTC, then on Sunday 22:00 a file whose only event is on
        // Monday 2026-11-23 00:00 UTC: rejected; the ending week's data stays, to Monday 00:00 UTC.
        var http = new FakeTransport(Ok(Doc.Of(Doc.High("CPI m/m", "USD", EndingWeekThursday))));
        NewsService news = LiveService(new MemoryStore(), http);
        Assert.Contains(news.Refresh(Utc(2026, 11, 14, 20, 0)).Reports, report => report.Outcome == NewsFeedOutcome.DownloadAccepted);
        http.Respond = _ => Ok(Doc.Of(Doc.Low("Event", "NZD", NextWeekEnd)));

        NewsFeedReport report = Assert.Single(news.Refresh(Utc(2026, 11, 15, 22, 0)).Reports, r => r.Source == ForexFactoryParser.SourceName);

        Assert.Equal(NewsFeedOutcome.DownloadRejected, report.Outcome);
        Assert.Equal(Monday, news.CoverageEndAt(Utc(2026, 11, 15, 23, 15)));
        Assert.Null(news.CoverageEndAt(Monday));
    }
}

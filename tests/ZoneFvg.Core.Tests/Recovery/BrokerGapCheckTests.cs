using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Recovery;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// REC-022: the pure comparison of a live gap with the broker's newest closed bars. Open times
/// only; the previous bar opens 05:45 and the arriving bar 06:15 UTC on 2026-03-04 unless stated.
/// </summary>
public class BrokerGapCheckTests
{
    private static readonly DateTime Previous = new(2026, 3, 4, 5, 45, 0, DateTimeKind.Utc);
    private static readonly DateTime Arriving = Previous.AddMinutes(30.0);

    private static Bar M15(DateTime open)
    {
        return BarBuilder.One(TimeFrame.M15, open, 1.0, 1.0, 1.0, 1.0);
    }

    private static List<Bar?> List(params int[] minutesAfterPrevious)
    {
        return minutesAfterPrevious.Select(minutes => (Bar?)M15(Previous.AddMinutes(minutes))).ToList();
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void Decide_BothBarsAndNoneBetween_Confirmed()
    {
        Assert.Equal(BrokerGapAnswer.Confirmed, BrokerGapCheck.Decide(List(-30, -15, 0, 30), Previous, Arriving));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void Decide_ListOutOfOrder_DecidedLikeTheOrderedList()
    {
        Assert.Equal(BrokerGapAnswer.Confirmed, BrokerGapCheck.Decide(List(30, -15, 0, -30), Previous, Arriving));
        Assert.Equal(BrokerGapAnswer.HasBars, BrokerGapCheck.Decide(List(30, 15, 0), Previous, Arriving));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void Decide_ArrivingBarTwice_DecidedLikeOnce()
    {
        Assert.Equal(BrokerGapAnswer.Confirmed, BrokerGapCheck.Decide(List(0, 30, 30), Previous, Arriving));
        Assert.Equal(BrokerGapAnswer.HasBars, BrokerGapCheck.Decide(List(0, 15, 30, 30), Previous, Arriving));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void Decide_ABarOneMinuteAfterThePreviousOrOneMinuteBeforeTheArriving_HasBars()
    {
        Assert.Equal(BrokerGapAnswer.HasBars, BrokerGapCheck.Decide(List(0, 1, 30), Previous, Arriving));
        Assert.Equal(BrokerGapAnswer.HasBars, BrokerGapCheck.Decide(List(0, 29, 30), Previous, Arriving));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void Decide_ArrivingBarMissing_BarNotFoundBeforeTheOtherQuestions()
    {
        Assert.Equal(BrokerGapAnswer.BarNotFound, BrokerGapCheck.Decide(List(0, 15, 45), Previous, Arriving));
        Assert.Equal(BrokerGapAnswer.BarNotFound, BrokerGapCheck.Decide(List(45, 60), Previous, Arriving));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void Decide_PreviousBarMissing_EarlierBarMissingBeforeHasBars()
    {
        Assert.Equal(BrokerGapAnswer.EarlierBarMissing, BrokerGapCheck.Decide(List(15, 30, 45), Previous, Arriving));
        Assert.Equal(BrokerGapAnswer.EarlierBarMissing, BrokerGapCheck.Decide(List(-15, 30), Previous, Arriving));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void Decide_NoListOrAMissingEntry_Unreadable()
    {
        Assert.Equal(BrokerGapAnswer.Unreadable, BrokerGapCheck.Decide(null, Previous, Arriving));
        var withNull = List(0, 30);
        withNull.Add(null);
        Assert.Equal(BrokerGapAnswer.Unreadable, BrokerGapCheck.Decide(withNull, Previous, Arriving));
        Assert.Equal(BrokerGapAnswer.BarNotFound, BrokerGapCheck.Decide(List(), Previous, Arriving));
    }

    [Theory]
    [Trait("Req", "REC-022")]
    [InlineData(BrokerGapAnswer.Confirmed, "confirmed")]
    [InlineData(BrokerGapAnswer.Unreadable, "unreadable")]
    [InlineData(BrokerGapAnswer.BarNotFound, "bar-not-found")]
    [InlineData(BrokerGapAnswer.EarlierBarMissing, "earlier-bar-missing")]
    [InlineData(BrokerGapAnswer.HasBars, "has-bars")]
    public void Text_EachAnswer_TheFieldValue(BrokerGapAnswer answer, string text)
    {
        Assert.Equal(text, BrokerGapCheck.Text(answer));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void Text_UnknownAnswer_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BrokerGapCheck.Text((BrokerGapAnswer)99));
    }

    [Fact]
    [Trait("Req", "REC-022")]
    public void BarsRead_IsEight()
    {
        Assert.Equal(8, BrokerGapCheck.BarsRead);
    }
}

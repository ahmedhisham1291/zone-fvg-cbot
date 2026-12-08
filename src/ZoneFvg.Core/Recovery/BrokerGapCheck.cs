using System;
using System.Collections.Generic;
using ZoneFvg.Core.Domain;

namespace ZoneFvg.Core.Recovery;

/// <summary>
/// The answer of the broker's series to a live gap (REC-022, spec v0.25 row CL).
/// </summary>
public enum BrokerGapAnswer
{
    /// <summary>The list holds the arriving bar and the bar processed last, and no bar between them: the gap is accepted.</summary>
    Confirmed,

    /// <summary>The read threw, or gave no list or a list with a missing entry (<c>broker=unreadable</c>).</summary>
    Unreadable,

    /// <summary>No bar of the list has the open time of the arriving bar (<c>broker=bar-not-found</c>).</summary>
    BarNotFound,

    /// <summary>No bar of the list has the open time of the bar processed last (<c>broker=earlier-bar-missing</c>).</summary>
    EarlierBarMissing,

    /// <summary>A bar of the list opens strictly between the two: the bot missed a bar the broker has (<c>broker=has-bars</c>).</summary>
    HasBars,
}

/// <summary>
/// The pure comparison of REC-022 (spec v0.25 row CL): does the broker's series confirm that no bar
/// exists between the bar processed last and the arriving bar? Only open times are compared; the
/// order of the list and a bar that it holds twice do not matter.
/// </summary>
public static class BrokerGapCheck
{
    /// <summary>The number of newest closed bars read from the bar history port for the check (REC-022).</summary>
    public const int BarsRead = 8;

    /// <summary>
    /// Decides a live gap from the broker's newest closed bars (REC-022). The questions are asked in
    /// this order: is the list readable, is the arriving bar in it, is the bar processed last in it,
    /// is any bar strictly between the two.
    /// </summary>
    /// <param name="bars">The bars read from the history port; null when the read gave no list.</param>
    /// <param name="previousOpenUtc">Open time of the bar processed last in the series.</param>
    /// <param name="arrivingOpenUtc">Open time of the arriving bar.</param>
    /// <returns>The answer.</returns>
    public static BrokerGapAnswer Decide(IReadOnlyList<Bar?>? bars, DateTime previousOpenUtc, DateTime arrivingOpenUtc)
    {
        if (bars == null)
        {
            return BrokerGapAnswer.Unreadable;
        }

        bool arriving = false;
        bool previous = false;
        bool between = false;
        foreach (Bar? bar in bars)
        {
            if (bar == null)
            {
                return BrokerGapAnswer.Unreadable;
            }

            DateTime open = bar.OpenTimeUtc;
            arriving |= open == arrivingOpenUtc;
            previous |= open == previousOpenUtc;
            between |= open > previousOpenUtc && open < arrivingOpenUtc;
        }

        if (!arriving)
        {
            return BrokerGapAnswer.BarNotFound;
        }

        if (!previous)
        {
            return BrokerGapAnswer.EarlierBarMissing;
        }

        return between ? BrokerGapAnswer.HasBars : BrokerGapAnswer.Confirmed;
    }

    /// <summary>The value of the field <c>broker=</c> of the gap line (REC-022).</summary>
    /// <param name="answer">The answer.</param>
    /// <returns>confirmed, unreadable, bar-not-found, earlier-bar-missing or has-bars.</returns>
    public static string Text(BrokerGapAnswer answer)
    {
        switch (answer)
        {
            case BrokerGapAnswer.Confirmed:
                return "confirmed";
            case BrokerGapAnswer.Unreadable:
                return "unreadable";
            case BrokerGapAnswer.BarNotFound:
                return "bar-not-found";
            case BrokerGapAnswer.EarlierBarMissing:
                return "earlier-bar-missing";
            case BrokerGapAnswer.HasBars:
                return "has-bars";
            default:
                throw new ArgumentOutOfRangeException(nameof(answer), "Unknown answer.");
        }
    }
}

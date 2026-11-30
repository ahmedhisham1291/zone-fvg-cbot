using System;
using ZoneFvg.Core.Domain;

namespace ZoneFvg.Core.Execution;

/// <summary>What the five-hour exit of EXE-035 did with one examined LevelBreak position.</summary>
public enum LevelStaleOutcome
{
    /// <summary>The position was at or beyond its entry and stays; it is not examined again (EXE-035).</summary>
    Kept,

    /// <summary>The position was on the losing side of its entry and was closed at market (EXE-035).</summary>
    Closed,

    /// <summary>The close was not accepted; it was alerted as a failed timed exit and is not tried again by this rule (EXE-035).</summary>
    CloseFailed,

    /// <summary>The quote or the entry price could not be used (missing, not finite or not positive); nothing was closed (EXE-035).</summary>
    PriceUnusable,
}

/// <summary>
/// One position examined by the five-hour exit of EXE-035 (spec 3.11, row BY), with the values the
/// journal line shows. A data record.
/// </summary>
/// <param name="Id">Broker position id.</param>
/// <param name="Side">Direction of the position: a buy is compared by the bid, a sell by the ask.</param>
/// <param name="EntryTimeUtc">The broker's entry time of the position.</param>
/// <param name="EntryPrice">The broker's entry price of the position.</param>
/// <param name="Quote">The bid (buy) or the ask (sell) read from the broker at the bar.</param>
/// <param name="Outcome">What was done.</param>
public sealed record LevelStaleCheck(long Id, Side Side, DateTime EntryTimeUtc, double EntryPrice, double Quote, LevelStaleOutcome Outcome);

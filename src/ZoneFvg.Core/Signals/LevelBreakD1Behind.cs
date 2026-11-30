using System;
using System.Collections.Generic;
using ZoneFvg.Core.Domain;

namespace ZoneFvg.Core.Signals;

/// <summary>
/// A D1 series that is behind at a LevelBreak evaluation (spec 3.11, row CJ of v0.24, SIG-046):
/// a stored M15 bar opens at or after the close of the last closed D1 bar and before q, the
/// latest of that close plus a whole number of 24-hour periods that is not after the open time of
/// the evaluation bar. Data only; <see cref="Find"/> computes it.
/// </summary>
/// <param name="TradingDate">The date that names the trading day of the evaluation bar (SIG-030), at 00:00.</param>
/// <param name="D1CloseUtc">c: the close time of the last closed D1 bar, its open time plus 24 hours.</param>
/// <param name="M15OpenUtc">The open time of the first stored M15 bar at or after c; it opens before q.</param>
public sealed record LevelBreakD1Behind(DateTime TradingDate, DateTime D1CloseUtc, DateTime M15OpenUtc)
{
    private static readonly TimeSpan Day = TimeSpan.FromHours(24.0);

    /// <summary>
    /// The test of SIG-046 (a) for one evaluation bar: with c the open time of the last stored D1
    /// bar plus 24 hours and q = c + n x 24 hours for the largest whole n with q not after the
    /// open time of <paramref name="evaluationBar"/> (q = c when that bar opens less than 24 hours
    /// after c; no bar opens at or after c and before q when that bar opens before c), the series is behind when a bar of <paramref name="m15"/> opens at
    /// or after c and before q. It reads no clock and no calendar, and does not depend on the hour
    /// at which D1 bars open.
    /// </summary>
    /// <param name="d1">The stored closed D1 bars, oldest first.</param>
    /// <param name="m15">The stored closed M15 bars, oldest first, in increasing open time.</param>
    /// <param name="evaluationBar">The evaluation bar of the trading day.</param>
    /// <returns>The finding when the series is behind; null when it is up to date or has no D1 bar.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static LevelBreakD1Behind? Find(IReadOnlyList<Bar> d1, IReadOnlyList<Bar> m15, Bar evaluationBar)
    {
        ArgumentNullException.ThrowIfNull(d1);
        ArgumentNullException.ThrowIfNull(m15);
        ArgumentNullException.ThrowIfNull(evaluationBar);
        if (d1.Count == 0)
        {
            return null;
        }

        DateTime c = d1[d1.Count - 1].OpenTimeUtc + Day;
        long periods = (evaluationBar.OpenTimeUtc - c).Ticks / Day.Ticks;
        DateTime q = c + TimeSpan.FromTicks(periods * Day.Ticks);
        int first = FirstAtOrAfter(m15, c);
        if (first == m15.Count || m15[first].OpenTimeUtc >= q)
        {
            return null;
        }

        return new LevelBreakD1Behind(NewYorkClock.TradingDate(evaluationBar.OpenTimeUtc), c, m15[first].OpenTimeUtc);
    }

    // The index of the first bar that opens at or after the instant, or the count when none does (binary search).
    private static int FirstAtOrAfter(IReadOnlyList<Bar> bars, DateTime utc)
    {
        int low = 0;
        int high = bars.Count;
        while (low < high)
        {
            int middle = low + ((high - low) / 2);
            if (bars[middle].OpenTimeUtc < utc)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }
}

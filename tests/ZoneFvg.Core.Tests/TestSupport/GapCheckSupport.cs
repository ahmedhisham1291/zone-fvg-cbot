using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Recovery;
using Night = ZoneFvg.Core.Tests.OvernightBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// A bar history port for the REC-022 scenarios: forwards to a <see cref="MemoryBarHistory"/>,
/// records every read, and can make the reads of the live gap check (those that ask for
/// <see cref="BrokerGapCheck.BarsRead"/> bars; recovery asks for hundreds) throw or give a broken
/// answer.
/// </summary>
public sealed class CountingBarHistory : IBarHistory
{
    private readonly MemoryBarHistory _inner;

    public CountingBarHistory(MemoryBarHistory inner)
    {
        _inner = inner;
    }

    /// <summary>Every <see cref="ClosedBars"/> call, in order.</summary>
    public List<(TimeFrame TimeFrame, int Count)> Reads { get; } = new();

    /// <summary>Every <see cref="RequestMore"/> call, in order.</summary>
    public List<(TimeFrame TimeFrame, int Count)> MoreRequests { get; } = new();

    /// <summary>When set, the next gap-check read throws it (once).</summary>
    public Exception? GapReadFault { get; set; }

    /// <summary>When set, the next gap-check read returns its result instead of the real bars (once); it may return null.</summary>
    public Func<IReadOnlyList<Bar>, IReadOnlyList<Bar>?>? GapReadAnswer { get; set; }

    /// <summary>Number of reads of <see cref="BrokerGapCheck.BarsRead"/> bars.</summary>
    public int GapReads => Reads.Count(read => read.Count == BrokerGapCheck.BarsRead);

    public IReadOnlyList<Bar> ClosedBars(TimeFrame timeFrame, int count)
    {
        Reads.Add((timeFrame, count));
        if (count != BrokerGapCheck.BarsRead)
        {
            return _inner.ClosedBars(timeFrame, count);
        }

        if (GapReadFault != null)
        {
            Exception fault = GapReadFault;
            GapReadFault = null;
            throw fault;
        }

        IReadOnlyList<Bar> bars = _inner.ClosedBars(timeFrame, count);
        if (GapReadAnswer != null)
        {
            Func<IReadOnlyList<Bar>, IReadOnlyList<Bar>?> answer = GapReadAnswer;
            GapReadAnswer = null;
            return answer(bars)!;
        }

        return bars;
    }

    public void RequestMore(TimeFrame timeFrame, int count)
    {
        MoreRequests.Add((timeFrame, count));
        _inner.RequestMore(timeFrame, count);
    }
}

/// <summary>
/// Gold bars with the daily break as the owner's log of 2026-12-07 shows it (REC-022): the bars of
/// <see cref="OvernightBotData"/> (and so of <see cref="LevelBreakBotData"/>), moved to the given
/// trading date, with no M15 bar in the given spans.
/// </summary>
/// <remarks>
/// <para>For trading date T (UTC midnight): D1 bars at 00:00 UTC every day from T - 300 days up
/// to T + 7 days, close 2650 - 0.05 x (bars after this one), high close + 20, low close - 20
/// (rising: Overnight bias Long, LevelBreak direction long, ATR(D1) 40). H4 bars from T - 90
/// days to T + 8 days at (2650, 2662, 2638, 2650): ATR(H4) 24. M15 bars from T - 40 days to
/// T + 8 days at (2650, 2651.5, 2648.5, 2650): ATR(M15) 3. Weekends are not left out; only the
/// spans given are.</para>
/// <para>Overnight: buy stop 2650.39, stop 2610.39, target 2850.39, 25 ounces, expiry one hour after
/// the evaluation bar's close (as <see cref="OvernightBotData"/>). LevelBreak: the last D1 bar
/// opens at T + 7 days, so the D1 bar that opened at T - 2 days, the last closed one at the
/// evaluation, has 9 bars after it: close 2649.55, high 2669.55, the level high. Buy stop
/// 2669.55 + 0.30 = 2669.85, stop 2669.55 - 48 = 2621.55, target 2669.55 + 96 = 2765.55,
/// 12 ounces, the same levels as <see cref="LevelBreakBotData"/> for 11 March 2026.</para>
/// </remarks>
public static class GoldBreakData
{
    public static DateTime Utc(int year, int month, int day, int hour, int minute)
    {
        return Night.Utc(year, month, day, hour, minute);
    }

    /// <summary>The bars of the remarks; no M15 bar opens from the first to the last open time of each span (both included).</summary>
    public static BarSet Bars(DateTime tradingDate, params (DateTime FirstOpen, DateTime LastOpen)[] noM15Bars)
    {
        DateTime t = DateTime.SpecifyKind(tradingDate.Date, DateTimeKind.Utc);
        DateTime d1Start = t.AddDays(-300.0);
        DateTime end = t.AddDays(8.0);
        int d1Count = (int)(end - d1Start).TotalDays;
        var d1 = new List<Bar>();
        for (int i = 0; i < d1Count; i++)
        {
            double close = 2650.0 - (0.05 * (d1Count - 1 - i));
            d1.Add(BarBuilder.One(TimeFrame.D1, d1Start.AddDays(i), close, close + 20.0, close - 20.0, close));
        }

        var h4 = new List<Bar>();
        for (DateTime open = t.AddDays(-90.0); open < end; open = open.AddHours(4.0))
        {
            h4.Add(BarBuilder.One(TimeFrame.H4, open, 2650.0, 2662.0, 2638.0, 2650.0));
        }

        var m15 = new List<Bar>();
        for (DateTime open = t.AddDays(-40.0); open < end; open = open.AddMinutes(15.0))
        {
            if (!noM15Bars.Any(span => open >= span.FirstOpen && open <= span.LastOpen))
            {
                m15.Add(BarBuilder.One(TimeFrame.M15, open, 2650.0, 2651.5, 2648.5, 2650.0));
            }
        }

        return new BarSet(d1, h4, m15);
    }
}

using ZoneFvg.Core.Domain;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// The example XAUUSD bars of <see cref="OvernightBotData"/> and <see cref="LevelBreakBotData"/>
/// laid around a weekend that the test chooses, for the scenarios of the LevelBreak order of the
/// Monday trading day (EXE-036). Every value below was worked out by hand from the bars; none is
/// read from the code under test.
/// </summary>
/// <remarks>
/// <para>D1 bars open at 00:00 UTC every day, weekends included, from 290 days before the Saturday
/// to 4 days after it: close 2650 + 0.05 x (days after the Saturday, negative before it), high
/// close + 20, low close - 20. The closes rise, so D1 EMA(20) is above D1 EMA(50) and the
/// direction is long, and the highest high of the last 20 closed D1 bars is the high of the last
/// one. At 18:15 New York on the Sunday the last closed D1 bar is the Saturday's, so the level
/// high of the Monday trading day is 2670.00; one evening later it is the Sunday's bar, so the
/// level high of the Tuesday trading day is 2670.05.</para>
/// <para>With <c>falling</c> every D1 price p becomes 5300 - p (high and low swap): the direction
/// is short, the level low of the Monday trading day is 2630.00 and of the Tuesday 2629.95.</para>
/// <para>H4 bars from 60 days before the Saturday: open and close 2650, high 2662, low 2638, so
/// ATR(H4) is 24, the stop 48 from the entry and the target 96. M15 bars from 30 days before the
/// Saturday: open and close 2650, high 2651.5, low 2648.5. Both end with the D1 bars, five days
/// after the Saturday at 00:00 UTC, and are their own mirror image.</para>
/// <para>The buy of the Monday trading day: signal entry 2670.00, stop 2622.00, target 2766.00;
/// the order adds the spread 0.30 to the entry: a buy stop at 2670.30 with 48.30 of risk per
/// ounce. The sell: signal entry 2630.00, stop 2678.00, target 2534.00; the order adds the spread
/// to the stop: 2678.30, again 48.30 per ounce. With 0.6% of 100,000 the volume is 600 / 48.30 =
/// 12.4, so 12 ounces and 579.60 at risk. The Tuesday orders are 0.05 further in the direction
/// of the trend: a buy stop at 2670.35 (stop 2622.05, target 2766.05) or a sell stop at 2629.95
/// (stop 2678.25, target 2533.95).</para>
/// </remarks>
public static class LevelBreakWeekData
{
    private const int D1DaysBefore = 290;

    private const int DaysAfter = 4;

    private const int H4DaysBefore = 60;

    private const int M15DaysBefore = 30;

    /// <summary>The bars of the remarks around the Saturday (00:00 UTC of that day), rising or, with <paramref name="falling"/>, falling.</summary>
    public static BarSet Bars(DateTime saturday, bool falling = false)
    {
        DateTime end = saturday.AddDays(DaysAfter + 1.0);
        var d1 = new List<Bar>();
        for (int day = -D1DaysBefore; day <= DaysAfter; day++)
        {
            double close = 2650.0 + (0.05 * day);
            DateTime open = saturday.AddDays(day);
            d1.Add(falling
                ? BarBuilder.One(TimeFrame.D1, open, LevelBreakBotData.Mirror - close, LevelBreakBotData.Mirror - (close - 20.0), LevelBreakBotData.Mirror - (close + 20.0), LevelBreakBotData.Mirror - close)
                : BarBuilder.One(TimeFrame.D1, open, close, close + 20.0, close - 20.0, close));
        }

        var h4 = new List<Bar>();
        for (DateTime open = saturday.AddDays(-H4DaysBefore); open < end; open = open.AddHours(4.0))
        {
            h4.Add(BarBuilder.One(TimeFrame.H4, open, 2650.0, 2662.0, 2638.0, 2650.0));
        }

        var m15 = new List<Bar>();
        for (DateTime open = saturday.AddDays(-M15DaysBefore); open < end; open = open.AddMinutes(15.0))
        {
            m15.Add(BarBuilder.One(TimeFrame.M15, open, 2650.0, 2651.5, 2648.5, 2650.0));
        }

        return new BarSet(d1, h4, m15);
    }
}

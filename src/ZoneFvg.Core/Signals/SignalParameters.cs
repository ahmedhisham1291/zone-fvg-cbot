using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Indicators;
using static ZoneFvg.Core.Domain.Invariant;

namespace ZoneFvg.Core.Signals;

/// <summary>
/// The signal-layer parameters of spec section 7 with their documented defaults. Instances are
/// immutable; use a <c>with</c> expression to derive a changed copy.
/// </summary>
/// <remarks>
/// Parameters of spec section 7 that need broker data (spread, pips, sessions, risk, news)
/// belong to the execution, risk and news layers and are not held here.
/// </remarks>
public sealed record SignalParameters
{
    /// <summary>
    /// Largest value <see cref="Validate"/> accepts for a parameter that counts bars. The cap keeps
    /// the warm-up requirement (SIG-020) and the bar buffers bounded and free of overflow.
    /// </summary>
    public const int MaxBarCount = 10000;

    /// <summary>Trend filter timeframe (SIG-005). Fixed: only D1 is supported.</summary>
    public TimeFrame BiasTimeFrame { get; init; } = TimeFrame.D1;

    /// <summary>Zone timeframe (SIG-006 onward). Fixed: only H4 is supported.</summary>
    public TimeFrame ZoneTimeFrame { get; init; } = TimeFrame.H4;

    /// <summary>Period of the D1 trend EMA (SIG-005). Default 50.</summary>
    public int BiasEmaPeriod { get; init; } = 50;

    /// <summary>Period of every ATR value (SIG-003). Default 14.</summary>
    public int AtrPeriod { get; init; } = 14;

    /// <summary>Bars required on each side of a swing (SIG-006). Default 3.</summary>
    public int SwingStrength { get; init; } = 3;

    /// <summary>Minimum net move of an impulse leg, in multiples of ATR(H4) (SIG-007). Default 2.0.</summary>
    public double ImpulseAtrMult { get; init; } = 2.0;

    /// <summary>Largest number of bars in an impulse leg (SIG-007). Default 3.</summary>
    public int MaxImpulseBars { get; init; } = 3;

    /// <summary>Largest number of bars in a base (SIG-009). Default 3.</summary>
    public int MaxBaseBars { get; init; } = 3;

    /// <summary>Whether an impulse leg must break structure (SIG-008). Default true.</summary>
    public bool RequireBos { get; init; } = true;

    /// <summary>Smallest zone height, in multiples of ATR(H4) (SIG-011). Default 0.2.</summary>
    public double MinZoneAtr { get; init; } = 0.2;

    /// <summary>Largest zone height, in multiples of ATR(H4) (SIG-011). Default 1.5.</summary>
    public double MaxZoneAtr { get; init; } = 1.5;

    /// <summary>Number of closed H4 bars after which a zone expires (SIG-014). Default 120.</summary>
    public int MaxZoneAgeBars { get; init; } = 120;

    /// <summary>Number of M15 bars allowed for the fair value gap after a touch (SIG-014, SIG-016). Default 16.</summary>
    public int ConfirmWindowBars { get; init; } = 16;

    /// <summary>Smallest fair value gap height, in multiples of ATR(M15) (SIG-016). Default 0.25.</summary>
    public double MinFvgAtr { get; init; } = 0.25;

    /// <summary>Entry depth into the gap in percent, 0 to 100 (SIG-017). Default 50.</summary>
    public double EntryLevelPct { get; init; } = 50.0;

    /// <summary>Stop buffer, in multiples of ATR(M15) (SIG-017). Default 0.1.</summary>
    public double StopBufferAtr { get; init; } = 0.1;

    /// <summary>Target distance in multiples of the stop distance (SIG-017). Default 2.0.</summary>
    public double RewardRisk { get; init; } = 2.0;

    /// <summary>
    /// Checks every value and throws for the first one that is out of range, in the order the
    /// parameters are declared. The message names the parameter, its allowed range and the
    /// rejected value in invariant formatting.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of range. The exception's parameter name is the name of the parameter.</exception>
    public void Validate()
    {
        RequireTimeFrame(BiasTimeFrame, TimeFrame.D1, nameof(BiasTimeFrame));
        RequireTimeFrame(ZoneTimeFrame, TimeFrame.H4, nameof(ZoneTimeFrame));
        RequireBarCount(BiasEmaPeriod, nameof(BiasEmaPeriod));
        RequireBarCount(AtrPeriod, nameof(AtrPeriod));
        RequireBarCount(SwingStrength, nameof(SwingStrength));
        RequirePositive(ImpulseAtrMult, nameof(ImpulseAtrMult));
        RequireBarCount(MaxImpulseBars, nameof(MaxImpulseBars));
        RequireBarCount(MaxBaseBars, nameof(MaxBaseBars));
        RequirePositive(MinZoneAtr, nameof(MinZoneAtr));
        RequirePositive(MaxZoneAtr, nameof(MaxZoneAtr));
        if (MaxZoneAtr < MinZoneAtr)
        {
            throw OutOfRange(nameof(MaxZoneAtr), "must not be below MinZoneAtr (" + Text(MinZoneAtr) + ")", Text(MaxZoneAtr));
        }

        RequireBarCount(MaxZoneAgeBars, nameof(MaxZoneAgeBars));
        RequireBarCount(ConfirmWindowBars, nameof(ConfirmWindowBars));
        RequirePositive(MinFvgAtr, nameof(MinFvgAtr));
        if (!double.IsFinite(EntryLevelPct) || EntryLevelPct < 0.0 || EntryLevelPct > 100.0)
        {
            throw OutOfRange(nameof(EntryLevelPct), "must be between 0 and 100", Text(EntryLevelPct));
        }

        if (!double.IsFinite(StopBufferAtr) || StopBufferAtr < 0.0)
        {
            throw OutOfRange(nameof(StopBufferAtr), "must be a finite number that is not negative", Text(StopBufferAtr));
        }

        RequirePositive(RewardRisk, nameof(RewardRisk));
    }

    private static void RequireTimeFrame(TimeFrame value, TimeFrame required, string name)
    {
        if (value != required)
        {
            throw OutOfRange(name, "must be " + required, value.ToString());
        }
    }

    private static void RequireBarCount(int value, string name)
    {
        if (value < 1 || value > MaxBarCount)
        {
            throw OutOfRange(name, "must be between 1 and " + Text(MaxBarCount), Text(value));
        }
    }

    private static void RequirePositive(double value, string name)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw OutOfRange(name, "must be a finite number greater than zero", Text(value));
        }
    }

    private static ArgumentOutOfRangeException OutOfRange(string name, string rule, string actual)
    {
        return new ArgumentOutOfRangeException(name, name + " " + rule + " but was " + actual + ".");
    }
}

/// <summary>
/// Computes the number of closed bars each timeframe needs before the signal layer is ready
/// (SIG-020). The requirement is derived from the parameters only.
/// </summary>
public static class WarmupCalculator
{
    /// <summary>Number of M15 bars in one H4 bar (240 minutes / 15 minutes).</summary>
    public const int M15BarsPerH4Bar = 16;

    /// <summary>
    /// Number of M15 bars in the longest trading day of SessionRange mode (SIG-030, SIG-034): 100,
    /// the 25 hours of the trading day in which summer time ends.
    /// </summary>
    public const int M15BarsPerTradingDay = 100;

    /// <summary>
    /// Bars needed per timeframe (SIG-020):
    /// D1 = 4 x BiasEmaPeriod + 1;
    /// H4 = MaxZoneAgeBars + swing lookback (100) + 2 x SwingStrength + MaxImpulseBars + MaxBaseBars + AtrPeriod + 2;
    /// M15 = (MaxZoneAgeBars + 1) x 16 + ConfirmWindowBars + AtrPeriod + 2.
    /// With the default parameters this is 201 D1, 248 H4 and 1968 M15 bars.
    /// </summary>
    /// <param name="parameters">The signal parameters. They are validated first.</param>
    /// <returns>
    /// The requirement for D1, H4 and M15 as a read-only dictionary. It always enumerates in the
    /// order D1, H4, M15, so nothing can come to depend on an unspecified iteration order.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range.</exception>
    public static IReadOnlyDictionary<TimeFrame, int> For(SignalParameters parameters)
    {
        return For(parameters, null);
    }

    /// <summary>
    /// Bars needed per timeframe (SIG-020, SIG-028) as <see cref="For(SignalParameters)"/>, except
    /// that in Breakout mode with the trend filter on (TrendSlowEmaPeriod greater than zero) the D1
    /// requirement covers the slow EMA: D1 = 4 x the larger of BiasEmaPeriod and
    /// TrendSlowEmaPeriod + 1. With null breakout parameters (ZoneFvg mode) or the filter off the
    /// result equals <see cref="For(SignalParameters)"/>. With BiasEmaPeriod 50 and
    /// TrendSlowEmaPeriod 200 the D1 requirement is 801 bars.
    /// </summary>
    /// <param name="parameters">The signal parameters. They are validated first.</param>
    /// <param name="breakout">The breakout parameters, or null in ZoneFvg mode. They are validated next.</param>
    /// <returns>The requirement for D1, H4 and M15 as a read-only dictionary that enumerates D1, H4, M15.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range.</exception>
    public static IReadOnlyDictionary<TimeFrame, int> For(SignalParameters parameters, BreakoutParameters? breakout)
    {
        return For(parameters, breakout, null);
    }

    /// <summary>
    /// Bars needed per timeframe (SIG-020, SIG-028, SIG-034) as
    /// <see cref="For(SignalParameters, BreakoutParameters)"/>, except that in SessionRange mode
    /// (session range parameters set) each requirement also covers what that mode needs: D1 at
    /// least the bias window and ATR(D1), AtrPeriod + 1 bars; H4 at least ATR(H4), AtrPeriod + 1
    /// bars; M15 at least one trading day, <see cref="M15BarsPerTradingDay"/> bars. With the
    /// default parameters the result equals <see cref="For(SignalParameters)"/>: 201 D1, 248 H4
    /// and 1968 M15 bars.
    /// </summary>
    /// <param name="parameters">The signal parameters. They are validated first.</param>
    /// <param name="breakout">The breakout parameters, or null outside Breakout mode. They are validated next.</param>
    /// <param name="sessionRange">The session range parameters, or null outside SessionRange mode. They are validated next.</param>
    /// <returns>The requirement for D1, H4 and M15 as a read-only dictionary that enumerates D1, H4, M15.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> is null.</exception>
    /// <exception cref="ArgumentException">Breakout and session range parameters are both set: one mode per instance.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range.</exception>
    public static IReadOnlyDictionary<TimeFrame, int> For(SignalParameters parameters, BreakoutParameters? breakout, SessionRangeParameters? sessionRange)
    {
        return For(parameters, breakout, sessionRange, null);
    }

    /// <summary>
    /// Bars needed per timeframe (SIG-020, SIG-028, SIG-034, SIG-041) as
    /// <see cref="For(SignalParameters, BreakoutParameters, SessionRangeParameters)"/>, except that
    /// with Choch parameters (the Choch entry model of ZoneFvg mode) the M15 requirement has
    /// ChochWindowBars in place of ConfirmWindowBars and also covers the 100-bar M15 swing lookback
    /// and the swing strength before the first bar of a zone's life: M15 = (MaxZoneAgeBars + 1) x 16
    /// + ChochWindowBars + 100 + SwingStrength + AtrPeriod + 2. With the default parameters this is
    /// 201 D1, 248 H4 and 2087 M15 bars.
    /// </summary>
    /// <param name="parameters">The signal parameters. They are validated first.</param>
    /// <param name="breakout">The breakout parameters, or null outside Breakout mode. They are validated next.</param>
    /// <param name="sessionRange">The session range parameters, or null outside SessionRange mode. They are validated next.</param>
    /// <param name="choch">The Choch parameters, or null outside the Choch model. They are validated next.</param>
    /// <returns>The requirement for D1, H4 and M15 as a read-only dictionary that enumerates D1, H4, M15.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> is null.</exception>
    /// <exception cref="ArgumentException">More than one of breakout, session range and Choch parameters is set.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range.</exception>
    public static IReadOnlyDictionary<TimeFrame, int> For(SignalParameters parameters, BreakoutParameters? breakout, SessionRangeParameters? sessionRange, ChochParameters? choch)
    {
        return For(parameters, breakout, sessionRange, choch, null);
    }

    /// <summary>
    /// Bars needed per timeframe (SIG-020, SIG-043) as
    /// <see cref="For(SignalParameters, BreakoutParameters, SessionRangeParameters, ChochParameters)"/>,
    /// except that in Overnight mode (Overnight parameters set) each requirement also covers what
    /// that mode needs, as in SessionRange mode: D1 at least AtrPeriod + 1 bars, H4 at least
    /// AtrPeriod + 1 bars, M15 at least one trading day, <see cref="M15BarsPerTradingDay"/> bars.
    /// With the default parameters the result equals <see cref="For(SignalParameters)"/>.
    /// </summary>
    /// <param name="parameters">The signal parameters. They are validated first.</param>
    /// <param name="breakout">The breakout parameters, or null outside Breakout mode. They are validated next.</param>
    /// <param name="sessionRange">The session range parameters, or null outside SessionRange mode. They are validated next.</param>
    /// <param name="choch">The Choch parameters, or null outside the Choch model. They are validated next.</param>
    /// <param name="overnight">The Overnight parameters, or null outside Overnight mode. They are validated next.</param>
    /// <returns>The requirement for D1, H4 and M15 as a read-only dictionary that enumerates D1, H4, M15.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> is null.</exception>
    /// <exception cref="ArgumentException">More than one of breakout, session range, Choch and Overnight parameters is set.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range.</exception>
    public static IReadOnlyDictionary<TimeFrame, int> For(SignalParameters parameters, BreakoutParameters? breakout, SessionRangeParameters? sessionRange, ChochParameters? choch, OvernightParameters? overnight)
    {
        return For(parameters, breakout, sessionRange, choch, overnight, null);
    }

    /// <summary>
    /// Bars needed per timeframe (SIG-020, SIG-044) as
    /// <see cref="For(SignalParameters, BreakoutParameters, SessionRangeParameters, ChochParameters, OvernightParameters)"/>,
    /// except that in LevelBreak mode (LevelBreak parameters set) each requirement also covers what
    /// that mode needs: D1 at least LevelLookbackDays bars, the bars of the levels, besides the
    /// windows of the two EMAs of the direction; H4 at least AtrPeriod + 1 bars; M15 at least one
    /// trading day, <see cref="M15BarsPerTradingDay"/> bars. With the default parameters the result
    /// equals <see cref="For(SignalParameters)"/>: 201 D1, 248 H4 and 1968 M15 bars.
    /// </summary>
    /// <param name="parameters">The signal parameters. They are validated first.</param>
    /// <param name="breakout">The breakout parameters, or null outside Breakout mode. They are validated next.</param>
    /// <param name="sessionRange">The session range parameters, or null outside SessionRange mode. They are validated next.</param>
    /// <param name="choch">The Choch parameters, or null outside the Choch model. They are validated next.</param>
    /// <param name="overnight">The Overnight parameters, or null outside Overnight mode. They are validated next.</param>
    /// <param name="levelBreak">The LevelBreak parameters, or null outside LevelBreak mode. They are validated last, with BiasEmaPeriod (<see cref="LevelBreakParameters.Validate(int)"/>).</param>
    /// <returns>The requirement for D1, H4 and M15 as a read-only dictionary that enumerates D1, H4, M15.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> is null.</exception>
    /// <exception cref="ArgumentException">More than one of breakout, session range, Choch, Overnight and LevelBreak parameters is set.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of range.</exception>
    public static IReadOnlyDictionary<TimeFrame, int> For(SignalParameters parameters, BreakoutParameters? breakout, SessionRangeParameters? sessionRange, ChochParameters? choch, OvernightParameters? overnight, LevelBreakParameters? levelBreak)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        parameters.Validate();
        breakout?.Validate();
        sessionRange?.Validate();
        choch?.Validate();
        overnight?.Validate();
        levelBreak?.Validate(parameters.BiasEmaPeriod);
        if (breakout is not null && sessionRange is not null)
        {
            throw new ArgumentException("Breakout and session range parameters must not both be set: one entry mode per instance (SIG-034).", nameof(sessionRange));
        }

        if (overnight is not null && (breakout is not null || sessionRange is not null || choch is not null))
        {
            throw new ArgumentException("Overnight parameters must not be set together with breakout, session range or Choch parameters: one entry mode per instance (SIG-043).", nameof(overnight));
        }

        if (choch is not null && (breakout is not null || sessionRange is not null))
        {
            throw new ArgumentException("Choch parameters belong to ZoneFvg mode and must not be set together with breakout or session range parameters (SIG-035).", nameof(choch));
        }

        if (levelBreak is not null && (breakout is not null || sessionRange is not null || choch is not null || overnight is not null))
        {
            throw new ArgumentException("LevelBreak parameters must not be set together with breakout, session range, Choch or Overnight parameters: one entry mode per instance (SIG-044).", nameof(levelBreak));
        }

        int emaPeriod = Math.Max(parameters.BiasEmaPeriod, breakout?.TrendSlowEmaPeriod ?? 0);
        int d1 = (Ema.WindowMultiple * emaPeriod) + 1;
        int h4 = parameters.MaxZoneAgeBars + SwingDetector.LookbackBars + (2 * parameters.SwingStrength) + parameters.MaxImpulseBars + parameters.MaxBaseBars + parameters.AtrPeriod + 2;
        int m15 = ((parameters.MaxZoneAgeBars + 1) * M15BarsPerH4Bar) + parameters.ConfirmWindowBars + parameters.AtrPeriod + 2;
        if (sessionRange is not null || overnight is not null)
        {
            // SIG-034, SIG-043: one trading day of M15 bars besides what the bias and the two ATRs need.
            d1 = Math.Max(d1, parameters.AtrPeriod + 1);
            h4 = Math.Max(h4, parameters.AtrPeriod + 1);
            m15 = Math.Max(m15, M15BarsPerTradingDay);
        }

        if (levelBreak is not null)
        {
            // SIG-044: the D1 bars of the levels besides the windows of the two EMAs (the fast one is below BiasEmaPeriod),
            // ATR(H4), and one trading day of M15 bars.
            d1 = Math.Max(d1, levelBreak.LevelLookbackDays);
            h4 = Math.Max(h4, parameters.AtrPeriod + 1);
            m15 = Math.Max(m15, M15BarsPerTradingDay);
        }

        if (choch is not null)
        {
            // SIG-041: the Choch window replaces the gap window, and every decision from the first bar of a
            // zone's life on reads the M15 swings of the 100 + SwingStrength bars that end at its bar, so the
            // swing lookback comes on top of the zone's life, as the ATR window does in the Fvg model.
            m15 = ((parameters.MaxZoneAgeBars + 1) * M15BarsPerH4Bar) + choch.ChochWindowBars + SwingDetector.LookbackBars + parameters.SwingStrength + parameters.AtrPeriod + 2;
        }

        // Sorted by descending enum value, which is D1, H4, M15: a defined enumeration order.
        var bars = new SortedDictionary<TimeFrame, int>(Comparer<TimeFrame>.Create((left, right) => ((int)right).CompareTo((int)left)))
        {
            [TimeFrame.D1] = d1,
            [TimeFrame.H4] = h4,
            [TimeFrame.M15] = m15,
        };
        return new ReadOnlyDictionary<TimeFrame, int>(bars);
    }
}

using System;
using ZoneFvg.Core.Domain;
using static ZoneFvg.Core.Domain.Invariant;

namespace ZoneFvg.Core.Signals;

/// <summary>
/// The parameters of the LevelBreak entry mode (spec section 3.11 and 7, SIG-044) with their
/// documented defaults. The three times are New York times of day, read in the order of the
/// trading day (SIG-030). The property names are the cBot's and the spec's, so a refusal names
/// the parameter as cTrader shows it. Instances are immutable; use a <c>with</c> expression to
/// derive a changed copy.
/// </summary>
public sealed record LevelBreakParameters
{
    /// <summary>Smallest value of <see cref="LevelLookbackDays"/> (SIG-044).</summary>
    public const int MinLookbackDays = 2;

    /// <summary>Largest value of <see cref="LevelLookbackDays"/> (SIG-044).</summary>
    public const int MaxLookbackDays = 100;

    /// <summary>Smallest value of <see cref="LevelTrendFastEma"/> (SIG-044).</summary>
    public const int MinTrendFastEma = 2;

    /// <summary>Largest value of <see cref="LevelStopAtr"/> (SIG-044).</summary>
    public const double MaxStopAtr = 10.0;

    /// <summary>Largest value of <see cref="LevelStaleHours"/> (EXE-035).</summary>
    public const double MaxStaleHours = 24.0;

    /// <summary>
    /// SIG-044: the number of closed D1 bars whose highest high and lowest low are the level high
    /// and the level low. From <see cref="MinLookbackDays"/> to <see cref="MaxLookbackDays"/>.
    /// Default 20.
    /// </summary>
    public int LevelLookbackDays { get; init; } = 20;

    /// <summary>
    /// SIG-044: period of the fast D1 EMA of the direction. Long when D1 EMA(this) is above D1
    /// EMA(BiasEmaPeriod) on the last closed D1 bar, short when below, no setup when equal. At
    /// least <see cref="MinTrendFastEma"/>; that it is below BiasEmaPeriod is checked by
    /// <see cref="Validate(int)"/>, which is given that value. Default 20.
    /// </summary>
    public int LevelTrendFastEma { get; init; } = 20;

    /// <summary>
    /// SIG-044: the evaluation bar is the first closed M15 bar of the trading day whose close time
    /// is at or after this New York time of day. Default 18:15.
    /// </summary>
    public TimeSpan LevelStartNy { get; init; } = new TimeSpan(18, 15, 0);

    /// <summary>
    /// SIG-044: the evaluation bar must close before this New York time of day, and the day's
    /// order ends at it. Default 12:00.
    /// </summary>
    public TimeSpan LevelLastEntryNy { get; init; } = TimeSpan.FromHours(12.0);

    /// <summary>SIG-044, EXE-034: an open LevelBreak position is closed at this New York time of day. Default 16:30.</summary>
    public TimeSpan LevelExitNy { get; init; } = new TimeSpan(16, 30, 0);

    /// <summary>
    /// SIG-044: stop distance from the entry, in ATR(H4). Finite, greater than zero and at most
    /// <see cref="MaxStopAtr"/>. Default 2.0.
    /// </summary>
    public double LevelStopAtr { get; init; } = 2.0;

    /// <summary>
    /// EXE-035 (spec 3.11 "Five-hour exit", row BY of v0.22): hours after the broker's entry time at
    /// which an open LevelBreak position on the losing side of its entry is closed, checked at one
    /// live M15 bar only. Finite, from 0 to <see cref="MaxStaleHours"/>. 0, the core default,
    /// switches the rule off, so every existing decision and hash is unchanged.
    /// </summary>
    public double LevelStaleHours { get; init; }

    /// <summary>
    /// Checks every value that can be checked without BiasEmaPeriod and throws for the first one
    /// that is out of range, in this order (SIG-044): LevelLookbackDays from
    /// <see cref="MinLookbackDays"/> to <see cref="MaxLookbackDays"/>; LevelTrendFastEma at least
    /// <see cref="MinTrendFastEma"/>; LevelStartNy, LevelLastEntryNy and LevelExitNy each a time of
    /// day from 00:00 up to but not including 24:00; then, in the order of the trading day
    /// (SIG-030), LevelStartNy before LevelLastEntryNy and LevelLastEntryNy before LevelExitNy;
    /// LevelStopAtr finite, greater than zero and at most <see cref="MaxStopAtr"/>; LevelStaleHours
    /// finite and from 0 to <see cref="MaxStaleHours"/> (EXE-035). The message
    /// names the parameter, its rule and the rejected value in invariant formatting.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of range. The exception's parameter name is the name of the parameter.</exception>
    public void Validate()
    {
        if (LevelLookbackDays < MinLookbackDays || LevelLookbackDays > MaxLookbackDays)
        {
            throw OutOfRange(nameof(LevelLookbackDays), "must be from " + Text(MinLookbackDays) + " to " + Text(MaxLookbackDays), Text(LevelLookbackDays));
        }

        if (LevelTrendFastEma < MinTrendFastEma)
        {
            throw OutOfRange(nameof(LevelTrendFastEma), "must be at least " + Text(MinTrendFastEma), Text(LevelTrendFastEma));
        }

        RequireTimeOfDay(LevelStartNy, nameof(LevelStartNy));
        RequireTimeOfDay(LevelLastEntryNy, nameof(LevelLastEntryNy));
        RequireTimeOfDay(LevelExitNy, nameof(LevelExitNy));

        TimeSpan start = NewYorkClock.PlaceInTradingDay(LevelStartNy);
        TimeSpan lastEntry = NewYorkClock.PlaceInTradingDay(LevelLastEntryNy);
        TimeSpan exit = NewYorkClock.PlaceInTradingDay(LevelExitNy);
        if (lastEntry <= start)
        {
            throw OutOfRange(nameof(LevelLastEntryNy), "must be after LevelStartNy (" + Text(LevelStartNy) + ") in the order of the trading day", Text(LevelLastEntryNy));
        }

        if (exit <= lastEntry)
        {
            throw OutOfRange(nameof(LevelExitNy), "must be after LevelLastEntryNy (" + Text(LevelLastEntryNy) + ") in the order of the trading day", Text(LevelExitNy));
        }

        if (!double.IsFinite(LevelStopAtr) || LevelStopAtr <= 0.0 || LevelStopAtr > MaxStopAtr)
        {
            throw OutOfRange(nameof(LevelStopAtr), "must be a finite number greater than zero and at most " + Text(MaxStopAtr), Text(LevelStopAtr));
        }

        if (!double.IsFinite(LevelStaleHours) || LevelStaleHours < 0.0 || LevelStaleHours > MaxStaleHours)
        {
            throw OutOfRange(nameof(LevelStaleHours), "must be a finite number from 0 (off) to " + Text(MaxStaleHours), Text(LevelStaleHours));
        }
    }

    /// <summary>
    /// <see cref="Validate()"/>, and then the one rule that needs BiasEmaPeriod (SIG-044):
    /// LevelTrendFastEma must be below it, so from <see cref="MinTrendFastEma"/> to BiasEmaPeriod
    /// minus 1. Called where both values are known and the mode is LevelBreak: by
    /// <c>BotParameters.Validate</c>, by the warm-up calculation and so by the signal engine.
    /// </summary>
    /// <param name="biasEmaPeriod">BiasEmaPeriod of the signal parameters, the period of the slow D1 EMA of the direction.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of range. The exception's parameter name is the name of the parameter.</exception>
    public void Validate(int biasEmaPeriod)
    {
        Validate();
        if (LevelTrendFastEma >= biasEmaPeriod)
        {
            throw OutOfRange(nameof(LevelTrendFastEma), "must be below BiasEmaPeriod (" + Text(biasEmaPeriod) + ")", Text(LevelTrendFastEma));
        }
    }

    private static void RequireTimeOfDay(TimeSpan value, string name)
    {
        if (value < TimeSpan.Zero || value >= TimeSpan.FromHours(24.0))
        {
            throw OutOfRange(name, "must be a time of day from 00:00 up to but not including 24:00", Text(value));
        }
    }

    private static ArgumentOutOfRangeException OutOfRange(string name, string rule, string actual)
    {
        return new ArgumentOutOfRangeException(name, name + " " + rule + " but was " + actual + ".");
    }
}

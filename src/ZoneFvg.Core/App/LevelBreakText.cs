using System;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.App;

/// <summary>
/// The six cBot parameters of the LevelBreak mode (PLT-023, SIG-044, spec 3.11 and 7), turned into
/// <see cref="LevelBreakParameters"/> and checked with <see cref="LevelBreakParameters.Validate()"/>.
/// The adapter calls <see cref="Build"/> at start in every mode. The cBot names and the core names
/// are the same, so a refusal names the parameter as cTrader shows it. That LevelTrendFastEma is
/// below BiasEmaPeriod is checked in LevelBreak mode, by <see cref="BotParameters.Validate"/>.
/// Pure: no clock, no culture other than the invariant one.
/// </summary>
public static class LevelBreakText
{
    /// <summary>
    /// Parses the three New York times (each <c>HH:mm</c>, invariant culture, with the reader of
    /// <see cref="OvernightText"/>) in the order LevelStartNy, LevelLastEntryNy, LevelExitNy, takes
    /// the three numbers as they are and checks the result with
    /// <see cref="LevelBreakParameters.Validate()"/> (PLT-023).
    /// </summary>
    /// <param name="levelLookbackDays">LevelLookbackDays.</param>
    /// <param name="levelTrendFastEma">LevelTrendFastEma.</param>
    /// <param name="levelStartNy">The text of LevelStartNy, for example <c>18:15</c>.</param>
    /// <param name="levelLastEntryNy">The text of LevelLastEntryNy, for example <c>12:00</c>.</param>
    /// <param name="levelExitNy">The text of LevelExitNy, for example <c>16:30</c>.</param>
    /// <param name="levelStopAtr">LevelStopAtr.</param>
    /// <returns>The checked parameters.</returns>
    /// <exception cref="ArgumentException">A text is not a time of day written as <c>HH:mm</c>, or a value is out of range; the parameter name of the exception is the cBot's.</exception>
    public static LevelBreakParameters Build(int levelLookbackDays, int levelTrendFastEma, string? levelStartNy, string? levelLastEntryNy, string? levelExitNy, double levelStopAtr)
    {
        var parameters = new LevelBreakParameters
        {
            LevelLookbackDays = levelLookbackDays,
            LevelTrendFastEma = levelTrendFastEma,
            LevelStartNy = OvernightText.TimeOfDay(nameof(LevelBreakParameters.LevelStartNy), levelStartNy),
            LevelLastEntryNy = OvernightText.TimeOfDay(nameof(LevelBreakParameters.LevelLastEntryNy), levelLastEntryNy),
            LevelExitNy = OvernightText.TimeOfDay(nameof(LevelBreakParameters.LevelExitNy), levelExitNy),
            LevelStopAtr = levelStopAtr,
        };
        parameters.Validate();
        return parameters;
    }

    /// <summary>
    /// The cBot parameter LevelStaleHours (PLT-024, EXE-035, spec 3.11 and row BY of v0.22) added to
    /// parameters made by <see cref="Build"/> and checked with <see cref="LevelBreakParameters.Validate()"/>:
    /// finite and from 0 (off) to 24. The adapter calls it at start in every mode. A refusal names
    /// LevelStaleHours, the same name in the core and in the cBot.
    /// </summary>
    /// <param name="parameters">The checked parameters.</param>
    /// <param name="levelStaleHours">The value of LevelStaleHours.</param>
    /// <returns>A copy with LevelStaleHours set, checked.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A value is out of range; the parameter name of the exception is the cBot's.</exception>
    public static LevelBreakParameters WithStaleHours(LevelBreakParameters parameters, double levelStaleHours)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        LevelBreakParameters result = parameters with { LevelStaleHours = levelStaleHours };
        result.Validate();
        return result;
    }
}

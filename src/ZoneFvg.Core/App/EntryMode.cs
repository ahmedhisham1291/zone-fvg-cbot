namespace ZoneFvg.Core.App;

/// <summary>
/// The entry mode of one bot instance (spec v0.10 decision E, REC-017), fixed at start and read
/// from <see cref="BotParameters.Mode"/>.
/// </summary>
public enum EntryMode
{
    /// <summary>Zones and fair value gaps (spec 3.2 to 3.5): <see cref="BotParameters.Breakout"/> is null.</summary>
    ZoneFvg,

    /// <summary>Breakout of the reference day's range (spec 3.7): <see cref="BotParameters.Breakout"/> is set.</summary>
    Breakout,

    /// <summary>Break of the session range (spec 3.8, SIG-034): <see cref="BotParameters.SessionRange"/> is set.</summary>
    SessionRange,

    /// <summary>A buy of gold after the daily reopening, closed by a timed exit (spec 3.10, SIG-043): <see cref="BotParameters.Overnight"/> is set.</summary>
    Overnight,

    /// <summary>A break of the highest high or the lowest low of the last days, closed by a timed exit (spec 3.11, SIG-044): <see cref="BotParameters.LevelBreak"/> is set.</summary>
    LevelBreak,
}

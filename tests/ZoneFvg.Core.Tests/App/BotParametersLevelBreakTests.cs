using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-044: <see cref="BotParameters.LevelBreak"/> selects LevelBreak mode; its values are checked
/// at start by <see cref="BotParameters.Validate"/> (and so by the <see cref="BotCore"/>
/// constructor), with LevelTrendFastEma below BiasEmaPeriod, and it is refused together with
/// breakout, session range, Overnight or Choch parameters: one mode per instance.
/// </summary>
public class BotParametersLevelBreakTests
{
    [Fact]
    [Trait("Req", "SIG-044")]
    public void Mode_LevelBreakSet_IsLevelBreak_OtherwiseUnchanged()
    {
        Assert.Null(new BotParameters().LevelBreak);
        Assert.Equal(EntryMode.LevelBreak, LevelBreakBotData.Parameters().Mode);
        Assert.Equal(EntryMode.ZoneFvg, (LevelBreakBotData.Parameters() with { LevelBreak = null }).Mode);
        Assert.Equal(EntryMode.Overnight, OvernightBotData.Parameters().Mode);
        Assert.Equal(EntryMode.SessionRange, SessionRangeBotData.Parameters().Mode);
        Assert.Equal(EntryMode.Breakout, BreakoutRecoveryData.Parameters().Mode);
        Assert.Equal(EntryMode.ZoneFvg, RecoveryData.Parameters().Mode);
        Assert.Equal(4, (int)EntryMode.LevelBreak);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Validate_DefaultLevelBreak_AcceptedLiveAndInABacktest_AndByTheConstructor()
    {
        LevelBreakBotData.Parameters().Validate(isBacktest: true);
        LevelBreakBotData.Parameters().Validate(isBacktest: false);
        var h = new BotHarness();

        Assert.NotNull(h.NewCore(LevelBreakBotData.Parameters()));
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData("Breakout")]
    [InlineData("SessionRange")]
    [InlineData("Overnight")]
    public void Validate_LevelBreakWithAnotherModesParameters_RefusedWithTheNameLevelBreak(string other)
    {
        // The default execution session (07:00 to 17:00) is the breakout window, so the breakout values themselves are valid.
        BotParameters level = RecoveryData.Parameters() with { LevelBreak = new LevelBreakParameters() };
        BotParameters both = other switch
        {
            "Breakout" => level with { Breakout = new BreakoutParameters() },
            "SessionRange" => level with { SessionRange = new SessionRangeParameters() },
            _ => level with { Overnight = new OvernightParameters() },
        };

        ArgumentException error = Assert.Throws<ArgumentException>(() => both.Validate(isBacktest: true));

        Assert.Equal(nameof(BotParameters.LevelBreak), error.ParamName);
        Assert.Contains(other + " and LevelBreak must not both be set: one entry mode per instance (SIG-044).", error.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => new BotHarness().NewCore(both));
        Assert.Null(Record.Exception(() => level.Validate(isBacktest: true)));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Validate_LevelBreakWithChoch_RefusedAsForTheOtherModes()
    {
        BotParameters both = LevelBreakBotData.Parameters() with { Choch = new ChochParameters() };

        ArgumentException error = Assert.Throws<ArgumentException>(() => both.Validate(isBacktest: true));

        Assert.Equal(nameof(BotParameters.Choch), error.ParamName);
        Assert.Contains("EntryModel Choch needs EntryMode ZoneFvg, but EntryMode is LevelBreak", error.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => new BotHarness().NewCore(both));
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData("LevelLookbackDays")]
    [InlineData("LevelTrendFastEma")]
    [InlineData("LevelStartNy")]
    [InlineData("LevelLastEntryNy")]
    [InlineData("LevelExitNy")]
    [InlineData("LevelStopAtr")]
    public void Validate_LevelValueOutOfRange_RefusedWithItsName(string name)
    {
        LevelBreakParameters bad = name switch
        {
            "LevelLookbackDays" => new LevelBreakParameters { LevelLookbackDays = 101 },
            "LevelTrendFastEma" => new LevelBreakParameters { LevelTrendFastEma = 1 },
            "LevelStartNy" => new LevelBreakParameters { LevelStartNy = TimeSpan.FromHours(24.0) },
            "LevelLastEntryNy" => new LevelBreakParameters { LevelLastEntryNy = new TimeSpan(18, 0, 0) },
            "LevelExitNy" => new LevelBreakParameters { LevelExitNy = new TimeSpan(11, 0, 0) },
            _ => new LevelBreakParameters { LevelStopAtr = 10.5 },
        };
        BotParameters parameters = LevelBreakBotData.Parameters() with { LevelBreak = bad };

        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate(isBacktest: true));

        Assert.Equal(name, error.ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => new BotHarness().NewCore(parameters));
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(50, 50, false)]
    [InlineData(51, 50, false)]
    [InlineData(49, 50, true)]
    [InlineData(2, 50, true)]
    [InlineData(20, 20, false)]
    [InlineData(20, 21, true)]
    public void Validate_LevelTrendFastEma_MustBeBelowBiasEmaPeriodInLevelBreakMode(int fast, int biasEmaPeriod, bool accepted)
    {
        BotParameters parameters = LevelBreakBotData.Parameters();
        parameters = parameters with { Signal = parameters.Signal with { BiasEmaPeriod = biasEmaPeriod }, LevelBreak = new LevelBreakParameters { LevelTrendFastEma = fast } };

        if (accepted)
        {
            Assert.Null(Record.Exception(() => parameters.Validate(isBacktest: true)));
            return;
        }

        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate(isBacktest: true));
        Assert.Equal("LevelTrendFastEma", error.ParamName);
        Assert.Contains("LevelTrendFastEma must be below BiasEmaPeriod (", error.Message, StringComparison.Ordinal);
    }
}

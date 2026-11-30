using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Recovery;
using ZoneFvg.Core.Risk;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-044 in recovery: the LevelBreak parameters are validated (with LevelTrendFastEma below
/// BiasEmaPeriod), refused together with the parameters of any other mode (one entry mode per
/// instance), and with the default signal parameters recovery reads the spec 8.3 load (300 D1, 500
/// H4, 3,000 M15 bars), which covers the warm-up of 201, 248 and 1968 bars.
/// </summary>
public class RecoveryLevelBreakTests
{
    private static RecoveryService NewService(
        LevelBreakParameters? levelBreak,
        BreakoutParameters? breakout = null,
        SessionRangeParameters? sessionRange = null,
        ChochParameters? choch = null,
        OvernightParameters? overnight = null,
        SignalParameters? signal = null)
    {
        var broker = new FakeBroker(SessionRangeBotData.Utc(2026, 3, 4, 6, 0), ExecutionData.Account(), SessionRangeBotData.Quote());
        var risk = RecoveryData.Parameters().Risk;
        return new RecoveryService(
            RecoveryData.Symbol,
            signal ?? new SignalParameters(),
            new ExecutionParameters(),
            risk,
            true,
            broker,
            new MemoryStore(),
            new RecordingTradeEvents(),
            new RequestCounter(risk),
            new RecordingEvents(),
            _ => BotState.Running,
            breakout: breakout,
            sessionRange: sessionRange,
            choch: choch,
            overnight: overnight,
            levelBreak: levelBreak);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void LoadCount_LevelBreakDefaults_TheSpecLoad()
    {
        RecoveryService service = NewService(new LevelBreakParameters());

        Assert.Equal(300, service.LoadCount(TimeFrame.D1));
        Assert.Equal(500, service.LoadCount(TimeFrame.H4));
        Assert.Equal(3000, service.LoadCount(TimeFrame.M15));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Constructor_LevelBreakWithBreakout_RefusedNamingLevelBreak()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() => NewService(new LevelBreakParameters(), breakout: new BreakoutParameters()));

        Assert.Equal("levelBreak", error.ParamName);
        Assert.StartsWith("LevelBreak parameters must not be set together with breakout, session range, Choch or Overnight parameters: one entry mode per instance (SIG-044).", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Constructor_LevelBreakWithSessionRange_RefusedNamingLevelBreak()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() => NewService(new LevelBreakParameters(), sessionRange: new SessionRangeParameters()));

        Assert.Equal("levelBreak", error.ParamName);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Constructor_LevelBreakWithChoch_RefusedNamingLevelBreak()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() => NewService(new LevelBreakParameters(), choch: new ChochParameters()));

        Assert.Equal("levelBreak", error.ParamName);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Constructor_LevelBreakWithOvernight_RefusedNamingLevelBreak()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() => NewService(new LevelBreakParameters(), overnight: new OvernightParameters()));

        Assert.Equal("levelBreak", error.ParamName);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Constructor_LevelBreakAlone_AcceptedAndTheOtherModesAloneStillAccepted()
    {
        Assert.Null(Record.Exception(() => NewService(new LevelBreakParameters())));
        Assert.Null(Record.Exception(() => NewService(null, overnight: new OvernightParameters())));
        Assert.Null(Record.Exception(() => NewService(null, sessionRange: new SessionRangeParameters())));
        Assert.Null(Record.Exception(() => NewService(null)));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Constructor_InvalidLevelBreakParameters_RefusedNamingTheParameter()
    {
        var lookback = Assert.Throws<ArgumentOutOfRangeException>(() => NewService(new LevelBreakParameters { LevelLookbackDays = 1 }));
        var stop = Assert.Throws<ArgumentOutOfRangeException>(() => NewService(new LevelBreakParameters { LevelStopAtr = 0.0 }));

        Assert.Equal("LevelLookbackDays", lookback.ParamName);
        Assert.Equal("LevelStopAtr", stop.ParamName);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Constructor_LevelTrendFastEmaNotBelowBiasEmaPeriod_Refused_OneBelowAccepted()
    {
        var atThePeriod = Assert.Throws<ArgumentOutOfRangeException>(() => NewService(new LevelBreakParameters { LevelTrendFastEma = 50 }));
        var withASmallerPeriod = Assert.Throws<ArgumentOutOfRangeException>(() => NewService(new LevelBreakParameters(), signal: new SignalParameters { BiasEmaPeriod = 20 }));

        Assert.Equal("LevelTrendFastEma", atThePeriod.ParamName);
        Assert.Equal("LevelTrendFastEma", withASmallerPeriod.ParamName);
        Assert.Null(Record.Exception(() => NewService(new LevelBreakParameters { LevelTrendFastEma = 49 })));
        Assert.Null(Record.Exception(() => NewService(new LevelBreakParameters(), signal: new SignalParameters { BiasEmaPeriod = 21 })));
    }
}

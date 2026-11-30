using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// PLT-023, row BS of spec v0.21: the automatic MinStopPips of the Gold profile is 5.00 USD of
/// price (8.00 until v0.20), so 5, 50 and 500 pips at a pip of 1, 0.1 and 0.01; a value set by
/// hand is accepted from 0.50 to 50 USD, both ends included (EXE-031); in the hash text an
/// automatic value reads <c>auto:5USD</c> (EXE-032). The other values of the Gold profile and the
/// currency-pair profile are what they were. A gold tick is 0.01 USD, so "one tick either side" of
/// the two ends is 0.49 and 0.51, 49.99 and 50.01 USD. Every expected number, message and text is
/// written by hand from spec 7.1; the hashes were computed outside the code under test with
/// Python's hashlib (the script is shown in the pull request of WP46).
/// </summary>
public class Plt023GoldMinStopTests
{
    private const string Head =
        "BiasTimeFrame=D1;ZoneTimeFrame=H4;BiasEmaPeriod=50;AtrPeriod=14;SwingStrength=3;ImpulseAtrMult=2;"
        + "MaxImpulseBars=3;MaxBaseBars=3;RequireBos=true;MinZoneAtr=0.2;MaxZoneAtr=1.5;MaxZoneAgeBars=120;"
        + "ConfirmWindowBars=16;MinFvgAtr=0.25;EntryLevelPct=50;StopBufferAtr=0.1;RewardRisk=2;"
        + "SessionStartUtc=07:00:00;SessionEndUtc=17:00:00;FridayNoEntryUtc=12:00:00;FridayCloseUtc=20:00:00;";

    private const string Tail = "MaxStopAtr=2;CostToRiskMax=0.1;MinFvgSpreadMult=3;MinRoomR=1.5;EntryExpiryBars=8;";

    private static SymbolProfileResult Gold(double pip, double minStop = 0.0)
    {
        return SymbolProfile.Resolve("XAUUSD", "XAU", "USD", pip, 0.0, 0.0, minStop, 0.0, 0.0);
    }

    private static ExecutionParameters Execution(SymbolProfileResult profile)
    {
        return new ExecutionParameters { MaxSpreadPips = profile.MaxSpreadPips, MinStopPips = profile.MinStopPips };
    }

    // ------------------------------------------------------------------ the automatic value

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0, 5.0)]
    [InlineData(0.1, 50.0)]
    [InlineData(0.01, 500.0)]
    public void Resolve_GoldAutomatic_MinStopIs5UsdOfPrice(double pip, double pips)
    {
        SymbolProfileResult result = Gold(pip);

        Assert.Equal(SymbolProfileKind.Gold, result.Profile);
        Assert.True(result.MinStopPipsAuto);
        Assert.Equal(pips, result.MinStopPips);
        Assert.Equal(5.00, result.MinStopPips * pip, 9);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void ProfileValues_OnlyGoldsMinStopChanged()
    {
        Assert.Equal(5.0, SymbolProfileValues.Of(SymbolProfileKind.Gold, SymbolProfileValues.MinStopPips));
        Assert.Equal(0.4, SymbolProfileValues.Of(SymbolProfileKind.Gold, SymbolProfileValues.MaxSpreadPips));
        Assert.Equal(3.0, SymbolProfileValues.Of(SymbolProfileKind.Gold, SymbolProfileValues.ChochMinStopPips));
        Assert.Equal(1000.0, SymbolProfileValues.Of(SymbolProfileKind.Gold, SymbolProfileValues.MaxVolumeUnits));
        Assert.Equal(12.0, SymbolProfileValues.Of(SymbolProfileKind.Fx, SymbolProfileValues.MinStopPips));
        Assert.Equal(1.5, SymbolProfileValues.Of(SymbolProfileKind.Fx, SymbolProfileValues.MaxSpreadPips));
        Assert.Equal(5.0, SymbolProfileValues.Of(SymbolProfileKind.Fx, SymbolProfileValues.ChochMinStopPips));
        Assert.Equal(3000000.0, SymbolProfileValues.Of(SymbolProfileKind.Fx, SymbolProfileValues.MaxVolumeUnits));
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0, 0.4, 3.0)]
    [InlineData(0.1, 4.0, 30.0)]
    [InlineData(0.01, 40.0, 300.0)]
    public void Resolve_GoldAutomatic_TheOtherValuesAreWhatTheyWere(double pip, double spread, double chochStop)
    {
        SymbolProfileResult result = Gold(pip);

        Assert.Equal(spread, result.MaxSpreadPips);
        Assert.Equal(chochStop, result.ChochMinStopPips);
        Assert.Equal(1000.0, result.MaxVolumeUnits);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Resolve_CurrencyPairAutomatic_MinStopStays12Pips()
    {
        SymbolProfileResult result = SymbolProfile.Resolve("EURUSD", "EUR", "USD", 0.0001, 0.0, 0.0, 0.0, 0.0, 0.0);

        Assert.Equal(12.0, result.MinStopPips);
        Assert.Equal("auto:12pips", result.HashText(SymbolProfileValues.MinStopPips));
    }

    // ------------------------------------------------------------------ a value set by hand: 0.50 to 50 USD

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0, 0.5)]
    [InlineData(1.0, 0.51)]
    [InlineData(1.0, 5.0)]
    [InlineData(1.0, 8.0)]
    [InlineData(1.0, 49.99)]
    [InlineData(1.0, 50.0)]
    [InlineData(0.1, 5.0)]
    [InlineData(0.1, 5.1)]
    [InlineData(0.1, 499.9)]
    [InlineData(0.1, 500.0)]
    [InlineData(0.01, 50.0)]
    [InlineData(0.01, 51.0)]
    [InlineData(0.01, 800.0)]
    [InlineData(0.01, 4999.0)]
    [InlineData(0.01, 5000.0)]
    public void Resolve_GoldMinStopByHand_From050To50Usd_UsedAsGiven(double pip, double value)
    {
        SymbolProfileResult result = Gold(pip, value);

        Assert.Equal(value, result.MinStopPips);
        Assert.False(result.MinStopPipsAuto);
        Assert.Null(result.HashText(SymbolProfileValues.MinStopPips));
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0, 0.49)]
    [InlineData(1.0, 50.01)]
    [InlineData(0.1, 4.9)]
    [InlineData(0.1, 500.1)]
    [InlineData(0.01, 49.0)]
    [InlineData(0.01, 5001.0)]
    [InlineData(0.01, 8.0)]
    public void Resolve_GoldMinStopByHand_OneTickOutsideTheRange_RefusedNamingMinStopPips(double pip, double value)
    {
        var exception = Assert.Throws<ArgumentException>(() => Gold(pip, value));

        Assert.Equal("MinStopPips", exception.ParamName);
        Assert.StartsWith("MinStopPips " + value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " is ", exception.Message, StringComparison.Ordinal);
        Assert.Contains("; accepted for gold: 0.5 to 50 USD; set 0 for the automatic value ", exception.Message, StringComparison.Ordinal);
        Assert.Contains(" (5 USD).", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Resolve_GoldMinStopByHand_TheWholeMessageAtTheTwoEnds()
    {
        var below = Assert.Throws<ArgumentException>(() => Gold(1.0, 0.49));
        var above = Assert.Throws<ArgumentException>(() => Gold(1.0, 50.01));
        var hundredth = Assert.Throws<ArgumentException>(() => Gold(0.01, 5001.0));

        Assert.StartsWith(
            "MinStopPips 0.49 is 0.49 USD of price for XAUUSD at its pip size 1; accepted for gold: 0.5 to 50 USD; set 0 for the automatic value 5 (5 USD).",
            below.Message,
            StringComparison.Ordinal);
        Assert.StartsWith(
            "MinStopPips 50.01 is 50.01 USD of price for XAUUSD at its pip size 1; accepted for gold: 0.5 to 50 USD; set 0 for the automatic value 5 (5 USD).",
            above.Message,
            StringComparison.Ordinal);
        Assert.StartsWith(
            "MinStopPips 5001 is 50.01 USD of price for XAUUSD at its pip size 0.01; accepted for gold: 0.5 to 50 USD; set 0 for the automatic value 500 (5 USD).",
            hundredth.Message,
            StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ the hash text

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0)]
    [InlineData(0.1)]
    [InlineData(0.01)]
    public void HashText_GoldAutomaticMinStop_ReadsAuto5Usd(double pip)
    {
        SymbolProfileResult profile = Gold(pip);

        Assert.Equal("auto:5USD", profile.HashText(SymbolProfileValues.MinStopPips));
        Assert.Equal("auto:0.4USD", profile.HashText(SymbolProfileValues.MaxSpreadPips));
        Assert.Equal("auto:3USD", profile.HashText(SymbolProfileValues.ChochMinStopPips));
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0)]
    [InlineData(0.01)]
    public void Canonical_GoldAutomatic_WritesAuto5UsdAndHashes62e25c0bAtEveryPipSize(double pip)
    {
        SymbolProfileResult profile = Gold(pip);

        string text = ParameterHash.Canonical(new SignalParameters(), Execution(profile), null, null, null, profile);

        Assert.Equal(Head + "MaxSpreadPips=auto:0.4USD;MinStopPips=auto:5USD;" + Tail, text);
        Assert.DoesNotContain("auto:8USD", text, StringComparison.Ordinal);
        Assert.Equal("62e25c0b", ParameterHash.Compute(new SignalParameters(), Execution(profile), null, null, null, profile));
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Canonical_GoldMinStopSetByHandTo8Usd_WritesTheNumberAndDiffersFromTheAutomaticHash()
    {
        SymbolProfileResult byHand = Gold(0.01, 800.0);

        string text = ParameterHash.Canonical(new SignalParameters(), Execution(byHand), null, null, null, byHand);

        Assert.Equal(Head + "MaxSpreadPips=auto:0.4USD;MinStopPips=800;" + Tail, text);
        Assert.NotEqual("62e25c0b", ParameterHash.Compute(new SignalParameters(), Execution(byHand), null, null, null, byHand));
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Compute_ConfigurationsWithoutGoldsAutomaticMinStop_KeepTheirPinnedHashes()
    {
        SymbolProfileResult forex = SymbolProfile.Resolve("EURUSD", "EUR", "USD", 0.0001, 0.0, 0.0, 0.0, 0.0, 0.0);
        var allDay = new ExecutionParameters { SessionStartUtc = TimeSpan.Zero, SessionEndUtc = TimeSpan.FromHours(24.0), MaxSpreadPips = forex.MaxSpreadPips, MinStopPips = forex.MinStopPips };

        Assert.Equal("f681dff2", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters()));
        Assert.Equal("119a3864", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), new BreakoutParameters(), null));
        Assert.Equal("3f0f30a3", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), null, new SessionRangeParameters()));
        Assert.Equal("88051907", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), null, null, new ChochParameters()));
        Assert.Equal("c13379a6", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), overnight: new OvernightParameters()));
        Assert.Equal("3280d399", ParameterHash.Compute(new SignalParameters(), allDay, null, new SessionRangeParameters { RangeTrendFastEma = 20 }, null, forex));
        Assert.Equal("76489619", OvernightBotData.Hash);
        Assert.Equal("3f0f30a3", SessionRangeBotData.Hash);
    }
}

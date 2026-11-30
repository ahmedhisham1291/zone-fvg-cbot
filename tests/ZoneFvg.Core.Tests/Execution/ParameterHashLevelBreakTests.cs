using System.Reflection;
using Xunit;
using Xunit.Sdk;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-044: in LevelBreak mode the parameter hash appends the six Level values after every other
/// field, in the order of the requirement and with no field for the mode, as in Overnight mode; in
/// the other modes nothing is appended. Every expected hash was computed outside the code under
/// test with Python's hashlib (SHA-256 of the UTF-8 text, first eight hex characters), with the
/// same script that reproduces f681dff2, 119a3864, 3f0f30a3, 88051907, c13379a6 and 76489619.
/// </summary>
public class ParameterHashLevelBreakTests
{
    private const string CanonicalDefaults =
        "BiasTimeFrame=D1;ZoneTimeFrame=H4;BiasEmaPeriod=50;AtrPeriod=14;SwingStrength=3;ImpulseAtrMult=2;"
        + "MaxImpulseBars=3;MaxBaseBars=3;RequireBos=true;MinZoneAtr=0.2;MaxZoneAtr=1.5;MaxZoneAgeBars=120;"
        + "ConfirmWindowBars=16;MinFvgAtr=0.25;EntryLevelPct=50;StopBufferAtr=0.1;RewardRisk=2;"
        + "SessionStartUtc=07:00:00;SessionEndUtc=17:00:00;FridayNoEntryUtc=12:00:00;FridayCloseUtc=20:00:00;"
        + "MaxSpreadPips=1.5;MinStopPips=12;MaxStopAtr=2;CostToRiskMax=0.1;MinFvgSpreadMult=3;MinRoomR=1.5;EntryExpiryBars=8;";

    private const string LevelPart =
        "LevelLookbackDays=20;LevelTrendFastEma=20;LevelStartNy=18:15:00;LevelLastEntryNy=12:00:00;LevelExitNy=16:30:00;LevelStopAtr=2;";

    private static IEnumerable<PropertyInfo> Properties()
    {
        return typeof(LevelBreakParameters).GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name, StringComparer.Ordinal);
    }

    public static IEnumerable<object[]> LevelProperties()
    {
        return Properties().Select(property => new object[] { property.Name });
    }

    private static object Changed(PropertyInfo property, object value)
    {
        return value switch
        {
            int i => i + 1,
            double d => d + 0.125,
            TimeSpan t => t + TimeSpan.FromMinutes(15.0),
            _ => throw new XunitException("No change rule for " + property.Name + ": add one to this test."),
        };
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Canonical_WithDefaultLevelBreakParameters_AppendsTheLevelPartAndHashesDdf2d4bb()
    {
        string text = ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), levelBreak: new LevelBreakParameters());

        Assert.Equal(CanonicalDefaults + LevelPart, text);
        Assert.Equal("ddf2d4bb", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), levelBreak: new LevelBreakParameters()));
        Assert.Equal("ddf2d4bb", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), null, null, null, null, null, new LevelBreakParameters()));
        Assert.DoesNotContain("EntryMode", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Compute_LevelLookbackDays21_HashesE6cc39cd()
    {
        Assert.Equal("e6cc39cd", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), levelBreak: new LevelBreakParameters { LevelLookbackDays = 21 }));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Compute_TheScenarioParameters_Hash38e48ae7()
    {
        Assert.Equal(LevelBreakBotData.Hash, ParameterHash.Compute(new SignalParameters(), LevelBreakBotData.Execution(), levelBreak: new LevelBreakParameters()));
        Assert.Equal("38e48ae7", LevelBreakBotData.Hash);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Compute_WithoutLevelBreak_EveryOtherModeKeepsItsPinnedHash()
    {
        Assert.Equal("f681dff2", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters()));
        Assert.Equal("f681dff2", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), levelBreak: null));
        Assert.Equal("119a3864", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), new BreakoutParameters()));
        Assert.Equal("3f0f30a3", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), null, new SessionRangeParameters()));
        Assert.Equal("88051907", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), null, null, new ChochParameters()));
        Assert.Equal("c13379a6", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), overnight: new OvernightParameters()));
        Assert.Equal("76489619", ParameterHash.Compute(new SignalParameters(), OvernightBotData.Execution(), overnight: new OvernightParameters()));
        Assert.Equal(CanonicalDefaults, ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters()));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Canonical_HasOneEntryPerLevelParameter_InTheOrderOfTheRequirement()
    {
        // The default text (LevelStaleHours 0, off) keeps exactly the six names of SIG-044, in the order of the requirement.
        string defaultText = ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), levelBreak: new LevelBreakParameters());
        Assert.Equal(CanonicalDefaults + LevelPart, defaultText);
        string[] defaultOrder = LevelPart.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(entry => entry.Substring(0, entry.IndexOf('='))).ToArray();
        Assert.Equal(new[] { "LevelLookbackDays", "LevelTrendFastEma", "LevelStartNy", "LevelLastEntryNy", "LevelExitNy", "LevelStopAtr" }, defaultOrder);

        // WP47 (EXE-035): LevelStaleHours is written after LevelStopAtr only when it is above 0, so the entries are read
        // from the text with LevelStaleHours 5; the default text keeps the six of SIG-044.
        string text = ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), levelBreak: new LevelBreakParameters { LevelStaleHours = 5.0 });
        Assert.StartsWith(CanonicalDefaults + LevelPart, text, StringComparison.Ordinal);
        string[] inOrder = (LevelPart + text.Substring(CanonicalDefaults.Length + LevelPart.Length)).Split(';', StringSplitOptions.RemoveEmptyEntries).Select(entry => entry.Substring(0, entry.IndexOf('='))).ToArray();

        Assert.Equal(new[] { "LevelLookbackDays", "LevelTrendFastEma", "LevelStartNy", "LevelLastEntryNy", "LevelExitNy", "LevelStopAtr", "LevelStaleHours" }, inOrder);
        Assert.Equal(Properties().Select(p => p.Name).ToArray(), inOrder.OrderBy(n => n, StringComparer.Ordinal).ToArray());
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [MemberData(nameof(LevelProperties))]
    public void Canonical_EveryLevelParameterChanged_ChangesTheTextAndTheHash(string name)
    {
        var defaults = new LevelBreakParameters();
        PropertyInfo property = typeof(LevelBreakParameters).GetProperty(name)!;
        LevelBreakParameters changed = defaults with { };
        property.SetValue(changed, Changed(property, property.GetValue(defaults)!));

        Assert.NotEqual(ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), levelBreak: defaults), ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), levelBreak: changed));
        Assert.NotEqual("ddf2d4bb", ParameterHash.Compute(new SignalParameters(), new ExecutionParameters(), levelBreak: changed));
        Assert.Contains(";" + name + "=", ParameterHash.Canonical(new SignalParameters(), new ExecutionParameters(), levelBreak: changed), StringComparison.Ordinal);
    }
}

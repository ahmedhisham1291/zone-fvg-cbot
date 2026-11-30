using System.Text.RegularExpressions;
using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Signals;
using Files = ZoneFvg.Core.Tests.Plt023ParameterFilesTests;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// PLT-024 (spec v0.22 rows BX to CC, 15.9): the two drawdown rules in the cBot and the files of the
/// FTMO 2-Step account. What can be checked without cTrader is checked here: the two declarations
/// and their use in <c>BuildParameters</c> in the cBot source; the two new lines in every file
/// under <c>deploy/params</c>; the three Challenge files and the three funded files against their
/// Instant files, line by line in both directions; and every gold file, run through the core's own
/// functions as the cBot's <c>BuildParameters</c> does (<see cref="Plt023ParameterFilesTests.FromFile"/>),
/// accepted with its pinned hash at a pip of 1 and of 0.01. The hashes were computed outside the
/// code under test with Python's hashlib (the script and its output are in the pull request of WP47).
/// </summary>
public class Plt024DrawdownFilesTests
{
    private const string ConfirmDeclaration = "[Parameter(\"RangeTrendConfirm\", DefaultValue = true, Group = \"Entry mode\")]";
    private const string StaleDeclaration = "[Parameter(\"LevelStaleHours\", DefaultValue = 5.0, Group = \"LevelBreak\")]";

    /// <summary>Every file under deploy/params: the nine of row BU and the four new ones of rows CA and CB.</summary>
    private static readonly string[] AllFiles =
    {
        "audusd", "eurusd", "gbpusd", "usdjpy", "xauusd", "xauusd-overnight", "xauusd-levelbreak",
        "xauusd-challenge2step", "xauusd-overnight-challenge2step", "xauusd-levelbreak-challenge2step",
        "xauusd-funded2step", "xauusd-overnight-funded2step", "xauusd-levelbreak-funded2step",
    };

    /// <summary>The four account lines of row BN that both 2-Step stages carry (rows CA and CB), each as Instant line and stage line.</summary>
    private static readonly string[] AccountLines =
    {
        "InitialCapital=100000.0", "InitialCapital=200000.0",
        "FtmoDailyLossPercent=3.0", "FtmoDailyLossPercent=5.0",
        "FtmoMaxLossMode=TrailingBalance", "FtmoMaxLossMode=Static",
        "FtmoGuardBufferPercent=0.5", "FtmoGuardBufferPercent=1.0",
    };

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (Directory.Exists(Path.Combine(folder.FullName, "src", "ZoneFvg.Bot")) && Directory.Exists(Path.Combine(folder.FullName, "deploy", "params")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException("src/ZoneFvg.Bot and deploy/params were not found above " + AppContext.BaseDirectory);
    }

    private static string BotSource()
    {
        return File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "ZoneFvg.Bot", "ZoneFvgBot.cs"));
    }

    private static string[] ParameterFile(string name)
    {
        return File.ReadAllLines(Path.Combine(RepositoryRoot(), "deploy", "params", name + ".cbotset.example"));
    }

    private static int Once(string source, string text)
    {
        int at = source.IndexOf(text, StringComparison.Ordinal);
        Assert.True(at > 0, text);
        Assert.Equal(at, source.LastIndexOf(text, StringComparison.Ordinal));
        return at;
    }

    private static string BuildParametersBody(string source)
    {
        int start = Once(source, "private BotParameters BuildParameters(");
        int end = source.IndexOf("private SignalParameters BuildSignal(", StringComparison.Ordinal);
        Assert.True(end > start);
        return source.Substring(start, end - start);
    }

    // ------------------------------------------------------------------ the cBot source

    [Fact]
    [Trait("Req", "PLT-024")]
    public void Bot_RangeTrendConfirm_DeclaredOnceWithDefaultTrueDirectlyAfterRangeTrendFastEma()
    {
        string source = BotSource();
        int fast = Once(source, "[Parameter(\"RangeTrendFastEma\", DefaultValue = 20, Group = \"Entry mode\")]");
        int confirm = Once(source, ConfirmDeclaration);
        int next = Once(source, "[Parameter(\"NightEntryNy\"");

        Assert.True(fast < confirm && confirm < next);
        Assert.DoesNotContain("[Parameter(", source.Substring(fast + 1, confirm - fast - 1), StringComparison.Ordinal);
        Assert.DoesNotContain("[Parameter(", source.Substring(confirm + 1, next - confirm - 1), StringComparison.Ordinal);
        Once(source, "public bool RangeTrendConfirm { get; set; }");
        Assert.Single(source.Split("[Parameter(\"RangeTrendConfirm\"", StringSplitOptions.None).Skip(1));
        string summary = source.Substring(source.LastIndexOf("/// <summary>", confirm, StringComparison.Ordinal), confirm - source.LastIndexOf("/// <summary>", confirm, StringComparison.Ordinal));
        Assert.StartsWith("/// <summary>SessionRange: ", summary, StringComparison.Ordinal);
        Assert.Contains("PLT-024", summary, StringComparison.Ordinal);
        Assert.Contains("SIG-045", summary, StringComparison.Ordinal);
        Assert.Contains("row BX", summary, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "PLT-024")]
    public void Bot_LevelStaleHours_DeclaredOnceWithDefault5DirectlyAfterLevelStopAtr()
    {
        string source = BotSource();
        int stop = Once(source, "[Parameter(\"LevelStopAtr\", DefaultValue = 2.0, Group = \"LevelBreak\")]");
        int stale = Once(source, StaleDeclaration);
        int next = Once(source, "[Parameter(\"EntryModel\"");

        Assert.True(stop < stale && stale < next);
        Assert.DoesNotContain("[Parameter(", source.Substring(stop + 1, stale - stop - 1), StringComparison.Ordinal);
        Assert.DoesNotContain("[Parameter(", source.Substring(stale + 1, next - stale - 1), StringComparison.Ordinal);
        Once(source, "public double LevelStaleHours { get; set; }");
        Assert.Single(source.Split("[Parameter(\"LevelStaleHours\"", StringSplitOptions.None).Skip(1));
        string summary = source.Substring(source.LastIndexOf("/// <summary>", stale, StringComparison.Ordinal), stale - source.LastIndexOf("/// <summary>", stale, StringComparison.Ordinal));
        Assert.StartsWith("/// <summary>LevelBreak: ", summary, StringComparison.Ordinal);
        Assert.Contains("PLT-024", summary, StringComparison.Ordinal);
        Assert.Contains("EXE-035", summary, StringComparison.Ordinal);
        Assert.Contains("row BY", summary, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "PLT-024")]
    public void Bot_BuildParameters_ChecksBothInEveryModeAndPassesThemInTheirModes()
    {
        string build = BuildParametersBody(BotSource());
        const string range = "SessionRangeParameters sessionRange = SessionRangeText.Build(RangeStartNy, RangeEndNy, RangeLastEntryNy, RangeExitNy, RangeMinWidthAtr, RangeStopAtr, RangeTrendFastEma);";
        const string confirm = "sessionRange = SessionRangeText.WithConfirm(sessionRange, RangeTrendConfirm);";
        const string level = "LevelBreakParameters levelBreak = LevelBreakText.Build(LevelLookbackDays, LevelTrendFastEma, LevelStartNy, LevelLastEntryNy, LevelExitNy, LevelStopAtr);";
        const string stale = "levelBreak = LevelBreakText.WithStaleHours(levelBreak, LevelStaleHours);";

        int rangeAt = Once(build, range);
        int confirmAt = Once(build, confirm);
        int levelAt = Once(build, level);
        int staleAt = Once(build, stale);
        int result = Once(build, "return new BotParameters");

        // Each value is added right after its group is built, before the parameters are put together, and nothing
        // before it branches on the mode: it is checked in every mode.
        Assert.True(rangeAt < confirmAt && confirmAt < levelAt && levelAt < staleAt && staleAt < result);
        Assert.True(build.IndexOf("OvernightText.Build(", StringComparison.Ordinal) > confirmAt);
        string before = build.Substring(0, staleAt);
        Assert.DoesNotContain("if (", before, StringComparison.Ordinal);
        Assert.DoesNotContain("switch", before, StringComparison.Ordinal);
        Assert.DoesNotContain("return", before, StringComparison.Ordinal);
        Assert.Contains("SessionRange = mode == CoreEntryMode.SessionRange ? sessionRange : null,", build, StringComparison.Ordinal);
        Assert.Contains("LevelBreak = mode == CoreEntryMode.LevelBreak ? levelBreak : null,", build, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ the cBot defaults through the core

    /// <summary>The cBot's declared default of every parameter, read from its source.</summary>
    private static Dictionary<string, string> CbotDefaults()
    {
        var defaults = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(BotSource(), "\\[Parameter\\(\"(\\w+)\", DefaultValue = (\"[^\"]*\"|[^,\"]+), Group = "))
        {
            defaults.Add(match.Groups[1].Value, match.Groups[2].Value.Trim('"'));
        }

        return defaults;
    }

    [Theory]
    [Trait("Req", "PLT-024")]
    [InlineData("xauusd", "SessionRange")]
    [InlineData("xauusd-levelbreak", "LevelBreak")]
    public void Defaults_TheGoldFilesCarryTheCbotDefaultForEveryValueApartFromTheModeAndThePlaceholders(string name, string mode)
    {
        Dictionary<string, string> defaults = CbotDefaults();

        foreach (string line in ParameterFile(name))
        {
            string key = line.Substring(0, line.IndexOf('='));
            string value = line.Substring(key.Length + 1);
            if (value.StartsWith("CHANGE_ME_", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.True(defaults.TryGetValue(key, out string? declared), key);
            Assert.Equal(key == "EntryMode" ? mode : declared, value);
        }

        Assert.Equal("true", defaults["RangeTrendConfirm"]);
        Assert.Equal("5.0", defaults["LevelStaleHours"]);
        Assert.Equal("20", defaults["RangeTrendFastEma"]);
    }

    [Theory]
    [Trait("Req", "PLT-024")]
    [InlineData(1.0)]
    [InlineData(0.01)]
    public void Defaults_SessionRangeOnGold_AcceptedWithTheConfirmationOnAndTheHashCe28e5f0(double pip)
    {
        BotParameters parameters = Files.FromFile("xauusd", "XAUUSD", "XAU", "USD", pip);

        Assert.Equal(EntryMode.SessionRange, parameters.Mode);
        Assert.Equal(new SessionRangeParameters { RangeTrendFastEma = 20, RangeTrendConfirm = true }, parameters.SessionRange);
        Assert.Null(parameters.LevelBreak);
        Assert.Equal("ce28e5f0", Files.HashOf(parameters));
    }

    [Theory]
    [Trait("Req", "PLT-024")]
    [InlineData(1.0)]
    [InlineData(0.01)]
    public void Defaults_LevelBreakOnGold_AcceptedWithFiveHoursAndTheHash305b6342(double pip)
    {
        BotParameters parameters = Files.FromFile("xauusd-levelbreak", "XAUUSD", "XAU", "USD", pip);

        Assert.Equal(EntryMode.LevelBreak, parameters.Mode);
        Assert.Equal(new LevelBreakParameters { LevelStaleHours = 5.0 }, parameters.LevelBreak);
        Assert.Null(parameters.SessionRange);
        Assert.Equal("305b6342", Files.HashOf(parameters));
    }

    [Fact]
    [Trait("Req", "PLT-024")]
    public void Defaults_RangeTrendConfirmTrueWithRangeTrendFastEmaZero_RefusedNamingItInSessionRangeModeOnly()
    {
        BotParameters gold = Files.FromFile("xauusd", "XAUUSD", "XAU", "USD", 0.01);
        BotParameters zero = gold with { SessionRange = gold.SessionRange! with { RangeTrendFastEma = 0 } };

        var exception = Assert.Throws<ArgumentException>(() => zero.Validate(true));
        Assert.Equal("RangeTrendConfirm", exception.ParamName);

        // The cBot builds the range values in every mode: alone they are in range, so the other modes are not refused.
        SessionRangeParameters built = SessionRangeText.WithConfirm(SessionRangeText.Build("19:00", "03:00", "12:00", "16:30", 0.5, 1.0, 0), true);
        Assert.True(built.RangeTrendConfirm);
        BotParameters level = Files.FromFile("xauusd-levelbreak", "XAUUSD", "XAU", "USD", 0.01);
        level.Validate(true);
        Assert.Null(level.SessionRange);

        // With RangeTrendConfirm false the value 0 is accepted, as in v0.16.
        (gold with { SessionRange = gold.SessionRange! with { RangeTrendFastEma = 0, RangeTrendConfirm = false } }).Validate(true);
    }

    [Theory]
    [Trait("Req", "PLT-024")]
    [InlineData(-1.0)]
    [InlineData(24.5)]
    [InlineData(double.NaN)]
    public void Defaults_ABadLevelStaleHours_RefusedNamingItAsTheCbotDoesInEveryMode(double hours)
    {
        LevelBreakParameters built = LevelBreakText.Build(20, 20, "18:15", "12:00", "16:30", 2.0);

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => LevelBreakText.WithStaleHours(built, hours));

        Assert.Equal("LevelStaleHours", exception.ParamName);
        Assert.StartsWith("LevelStaleHours must be ", exception.Message, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ the two lines in every file

    [Fact]
    [Trait("Req", "PLT-024")]
    public void ParameterFiles_The13FilesAreThere()
    {
        string[] names = Directory.GetFiles(Path.Combine(RepositoryRoot(), "deploy", "params")).Select(path => Path.GetFileName(path)).OrderBy(n => n, StringComparer.Ordinal).ToArray();

        Assert.Equal(AllFiles.Select(name => name + ".cbotset.example").OrderBy(n => n, StringComparer.Ordinal).ToArray(), names);
    }

    [Fact]
    [Trait("Req", "PLT-024")]
    public void ParameterFiles_EachNewLineOnceInEveryFile_InTheCbotsOrder()
    {
        foreach (string name in AllFiles)
        {
            string[] lines = ParameterFile(name);

            Assert.Single(lines, l => l.StartsWith("RangeTrendConfirm=", StringComparison.Ordinal));
            Assert.Single(lines, l => l.StartsWith("LevelStaleHours=", StringComparison.Ordinal));
            int confirm = Array.IndexOf(lines, "RangeTrendConfirm=true");
            int stale = Array.IndexOf(lines, "LevelStaleHours=5.0");
            Assert.Equal("RangeTrendFastEma=20", lines[confirm - 1]);
            Assert.Equal("NightEntryNy=18:15", lines[confirm + 1]);
            Assert.Equal("LevelStopAtr=2.0", lines[stale - 1]);
            Assert.Equal("EntryModel=Fvg", lines[stale + 1]);
            Assert.Equal(12, confirm);
            Assert.Equal(26, stale);
            Assert.Equal(109, lines.Length);
        }
    }

    [Fact]
    [Trait("Req", "PLT-024")]
    public void ParameterFiles_TheInstantAndCurrencyPairFiles_ChangedOnlyByTheTwoLines()
    {
        // Without the two lines every file is the file of v0.21: the four pairs and the gold file equal apart from the
        // heartbeat, and their 107 other lines in the cBot's order (Plt023ParameterFilesTests checks every key).
        string[] Without(string name) => ParameterFile(name).Where(l => l != "RangeTrendConfirm=true" && l != "LevelStaleHours=5.0").ToArray();

        foreach (string name in new[] { "audusd", "eurusd", "gbpusd", "usdjpy", "xauusd", "xauusd-overnight", "xauusd-levelbreak" })
        {
            Assert.Equal(107, Without(name).Length);
            Assert.Contains("RiskPercent=" + (name == "xauusd-overnight" ? "0.5" : "0.6"), Without(name));
            Assert.Contains("DailyLossLimitPercent=2.0", Without(name));
            Assert.Contains("MonthlyLossLimitPercent=2.0", Without(name));
            Assert.Contains("DrawdownBrakePercent=0.0", Without(name));
            Assert.Contains("DrawdownBrakeFactor=0.5", Without(name));
            Assert.Contains("InitialCapital=100000.0", Without(name));
        }
    }

    // ------------------------------------------------------------------ the six stage files (rows CA and CB)

    public static IEnumerable<object[]> StageFiles()
    {
        // instant, stage file, the lines that differ from the Instant file as pairs (Instant line, stage line), in file order
        string[] Challenge(string instantRisk, string risk) => new[]
        {
            instantRisk, risk,
            "DrawdownBrakePercent=0.0", "DrawdownBrakePercent=4.0",
            "DrawdownBrakeFactor=0.5", "DrawdownBrakeFactor=0.25",
            "DailyLossLimitPercent=2.0", "DailyLossLimitPercent=2.5",
        }.Concat(AccountLines).ToArray();

        string[] Funded(string instantRisk, string risk) =>
            (instantRisk == risk ? Array.Empty<string>() : new[] { instantRisk, risk }).Concat(AccountLines).ToArray();

        yield return new object[] { "xauusd", "xauusd-challenge2step", Challenge("RiskPercent=0.6", "RiskPercent=1.25") };
        yield return new object[] { "xauusd-levelbreak", "xauusd-levelbreak-challenge2step", Challenge("RiskPercent=0.6", "RiskPercent=0.5") };
        yield return new object[] { "xauusd-overnight", "xauusd-overnight-challenge2step", Challenge("RiskPercent=0.5", "RiskPercent=1.0") };
        yield return new object[] { "xauusd", "xauusd-funded2step", Funded("RiskPercent=0.6", "RiskPercent=0.7") };
        yield return new object[] { "xauusd-levelbreak", "xauusd-levelbreak-funded2step", Funded("RiskPercent=0.6", "RiskPercent=0.7") };
        yield return new object[] { "xauusd-overnight", "xauusd-overnight-funded2step", Funded("RiskPercent=0.5", "RiskPercent=0.5") };
    }

    [Theory]
    [Trait("Req", "PLT-024")]
    [MemberData(nameof(StageFiles))]
    public void StageFiles_DifferFromTheirInstantFileExactlyByTheListedLines(string instantName, string stageName, string[] pairs)
    {
        string[] instant = ParameterFile(instantName);
        string[] stage = ParameterFile(stageName);

        // No other difference: line by line, in the same order and the same keys.
        Assert.Equal(instant.Length, stage.Length);
        string[] differences = instant.Zip(stage).Where(pair => pair.First != pair.Second).SelectMany(pair => new[] { pair.First, pair.Second }).ToArray();
        Assert.Equal(pairs, differences);
        Assert.Equal(instant.Select(l => l.Substring(0, l.IndexOf('='))).ToArray(), stage.Select(l => l.Substring(0, l.IndexOf('='))).ToArray());

        // Every listed difference present, once.
        for (int i = 0; i < pairs.Length; i += 2)
        {
            string from = pairs[i];
            string to = pairs[i + 1];
            Assert.Single(instant, l => l == from);
            Assert.Single(stage, l => l == to);
            Assert.DoesNotContain(from, stage);
        }
    }

    [Theory]
    [Trait("Req", "PLT-024")]
    [InlineData("xauusd-challenge2step", "EntryMode=SessionRange", "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd")]
    [InlineData("xauusd-levelbreak-challenge2step", "EntryMode=LevelBreak", "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd_levelbreak")]
    [InlineData("xauusd-overnight-challenge2step", "EntryMode=Overnight", "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd_overnight")]
    [InlineData("xauusd-funded2step", "EntryMode=SessionRange", "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd")]
    [InlineData("xauusd-levelbreak-funded2step", "EntryMode=LevelBreak", "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd_levelbreak")]
    [InlineData("xauusd-overnight-funded2step", "EntryMode=Overnight", "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd_overnight")]
    public void StageFiles_ModeHeartbeatAndRiskEpochPlaceholder(string name, string mode, string heartbeat)
    {
        string[] lines = ParameterFile(name);

        Assert.Equal(mode, lines[0]);
        Assert.Single(lines, l => l == heartbeat);
        Assert.Single(lines, l => l == "RiskEpochDate=CHANGE_ME_yyyy-MM-dd");
        Assert.Single(lines, l => l == "MaxDrawdownPercent=8.0");
        Assert.Single(lines, l => l == "FtmoMaxLossPercent=10.0");
        Assert.Single(lines, l => l == "LadderEnabled=false");
    }

    // ------------------------------------------------------------------ the nine gold files through the core

    [Theory]
    [Trait("Req", "PLT-024")]
    [InlineData("xauusd", EntryMode.SessionRange, 0.6, 2.0, 2.0, 0.0, 0.5, 100000.0, "ce28e5f0")]
    [InlineData("xauusd-levelbreak", EntryMode.LevelBreak, 0.6, 2.0, 2.0, 0.0, 0.5, 100000.0, "305b6342")]
    [InlineData("xauusd-overnight", EntryMode.Overnight, 0.5, 2.0, 2.0, 0.0, 0.5, 100000.0, "caac2d93")]
    [InlineData("xauusd-challenge2step", EntryMode.SessionRange, 1.25, 2.5, 2.0, 4.0, 0.25, 200000.0, "ce28e5f0")]
    [InlineData("xauusd-levelbreak-challenge2step", EntryMode.LevelBreak, 0.5, 2.5, 2.0, 4.0, 0.25, 200000.0, "305b6342")]
    [InlineData("xauusd-overnight-challenge2step", EntryMode.Overnight, 1.0, 2.5, 2.0, 4.0, 0.25, 200000.0, "caac2d93")]
    [InlineData("xauusd-funded2step", EntryMode.SessionRange, 0.7, 2.0, 2.0, 0.0, 0.5, 200000.0, "ce28e5f0")]
    [InlineData("xauusd-levelbreak-funded2step", EntryMode.LevelBreak, 0.7, 2.0, 2.0, 0.0, 0.5, 200000.0, "305b6342")]
    [InlineData("xauusd-overnight-funded2step", EntryMode.Overnight, 0.5, 2.0, 2.0, 0.0, 0.5, 200000.0, "caac2d93")]
    public void GoldFiles_ThroughTheCore_AcceptedAtBothPipSizesWithTheirValuesAndThePinnedHash(string name, EntryMode mode, double risk, double daily, double monthly, double brake, double factor, double capital, string hash)
    {
        foreach (double pip in new[] { 1.0, 0.01 })
        {
            BotParameters parameters = Files.FromFile(name, "XAUUSD", "XAU", "USD", pip);

            Assert.Equal(mode, parameters.Mode);
            Assert.Equal(risk, parameters.Risk.RiskPercent);
            Assert.Equal(daily, parameters.Risk.DailyLossLimitPercent);
            Assert.Equal(monthly, parameters.Risk.MonthlyLossLimitPercent);
            Assert.Equal(brake, parameters.Risk.DrawdownBrakePercent);
            Assert.Equal(factor, parameters.Risk.DrawdownBrakeFactor);
            Assert.Equal(8.0, parameters.Risk.MaxDrawdownPercent);
            Assert.Equal(capital, parameters.Risk.InitialCapital);
            Assert.False(parameters.Risk.LadderEnabled);
            Assert.Equal(mode == EntryMode.SessionRange, parameters.SessionRange?.RangeTrendConfirm == true);
            Assert.Equal(mode == EntryMode.LevelBreak ? 5.0 : (double?)null, parameters.LevelBreak?.LevelStaleHours);
            Assert.Equal(hash, Files.HashOf(parameters));
        }
    }

    [Fact]
    [Trait("Req", "PLT-024")]
    public void ChallengeFiles_TheThreeRisksTogether_2Point75PercentWithTheDailyBudgetOf2Point5()
    {
        // Row CA: 1.25 + 0.5 + 1.0. The daily budget counts every open position and pending order of the account before
        // every order (RSK-006), so the third order of a day that would pass 2.5% is skipped; no value is changed here.
        double together = new[] { "xauusd-challenge2step", "xauusd-levelbreak-challenge2step", "xauusd-overnight-challenge2step" }
            .Sum(name => Files.FromFile(name, "XAUUSD", "XAU", "USD", 0.01).Risk.RiskPercent);

        Assert.Equal(2.75, together, 9);
    }
}

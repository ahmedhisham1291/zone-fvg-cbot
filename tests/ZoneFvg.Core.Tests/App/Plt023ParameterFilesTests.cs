using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Risk;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// PLT-023, rows BT and BU of spec v0.21: the parameter files under <c>deploy/params</c>. Every file
/// carries the six Level lines after the Night lines, in the cBot's order; the gold file and the
/// four currency-pair files risk 0.6%, the Overnight file 0.5%; the new
/// <c>xauusd-levelbreak.cbotset.example</c> equals the gold file except <c>EntryMode</c> and its
/// heartbeat line; the two 2-Step Challenge files gained only the Level lines (WP47, PLT-024: and
/// the two new lines and the values of row CA); and every file,
/// read line by line and run through the core's own functions as the cBot's
/// <c>BuildParameters</c> does, is accepted and gives its pinned parameter hash. The parameter
/// hashes and the two file checksums were computed outside the code under test with Python's
/// hashlib (the scripts are shown in the pull request of WP46).
/// </summary>
public class Plt023ParameterFilesTests
{
    private static readonly string[] LevelNames =
    {
        "LevelLookbackDays", "LevelTrendFastEma", "LevelStartNy", "LevelLastEntryNy", "LevelExitNy", "LevelStopAtr",
    };

    private static readonly string[] LevelLines =
    {
        "LevelLookbackDays=20", "LevelTrendFastEma=20", "LevelStartNy=18:15", "LevelLastEntryNy=12:00", "LevelExitNy=16:30", "LevelStopAtr=2.0",
    };

    /// <summary>The nine files of row BU.</summary>
    private static readonly string[] AllFiles =
    {
        "audusd", "eurusd", "gbpusd", "usdjpy", "xauusd", "xauusd-overnight", "xauusd-levelbreak", "xauusd-challenge2step", "xauusd-overnight-challenge2step",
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

    private static string Key(string line)
    {
        int at = line.IndexOf('=');
        Assert.True(at > 0, line);
        return line.Substring(0, at);
    }

    private static Dictionary<string, string> Values(string name)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in ParameterFile(name))
        {
            string key = Key(line);
            Assert.True(values.TryAdd(key, line.Substring(key.Length + 1)), name + ": " + key + " is there twice");
        }

        return values;
    }

    // ------------------------------------------------------------------ the list of files

    [Fact]
    [Trait("Req", "PLT-023")]
    [Trait("Req", "PLT-024")]
    public void ParameterFiles_TheNineFilesOfRowBuAreThere_AndTheLevelBreakFilesOfRowsCaAndCb()
    {
        // WP47 (PLT-024, rows CA and CB): the LevelBreak Challenge file that row BU did not make is there now, with the
        // LevelBreak file of the funded stage; the files themselves are tested in Plt024DrawdownFilesTests.
        string folder = Path.Combine(RepositoryRoot(), "deploy", "params");
        string[] names = Directory.GetFiles(folder).Select(path => Path.GetFileName(path)).ToArray();

        foreach (string name in AllFiles)
        {
            Assert.Contains(name + ".cbotset.example", names);
        }

        Assert.Single(names, name => name == "xauusd-levelbreak-challenge2step.cbotset.example");
        Assert.Equal(
            new[] { "xauusd-levelbreak-challenge2step.cbotset.example", "xauusd-levelbreak-funded2step.cbotset.example", "xauusd-levelbreak.cbotset.example" },
            names.Where(name => name.Contains("levelbreak", StringComparison.OrdinalIgnoreCase)).OrderBy(name => name, StringComparer.Ordinal).ToArray());
    }

    // ------------------------------------------------------------------ the Level lines

    [Fact]
    [Trait("Req", "PLT-023")]
    public void ParameterFiles_EveryFileCarriesEachLevelLineOnceInTheCbotsOrderAfterTheNightLines()
    {
        foreach (string name in AllFiles)
        {
            string[] lines = ParameterFile(name);
            // WP47 (PLT-024): RangeTrendConfirm before the Night lines moves them one line down (18 until v0.21), and
            // LevelStaleHours follows the six Level lines; EntryModel comes after it. 109 lines (107 until v0.21).
            int night = Array.IndexOf(lines, "NightOrderMinutes=60");
            Assert.Equal(19, night);
            for (int i = 0; i < LevelLines.Length; i++)
            {
                Assert.Single(lines, l => l == LevelLines[i]);
                Assert.Single(lines, l => l.StartsWith(LevelNames[i] + "=", StringComparison.Ordinal));
                Assert.Equal(LevelLines[i], lines[night + 1 + i]);
            }

            Assert.Equal("LevelStaleHours=5.0", lines[night + 1 + LevelLines.Length]);
            Assert.Equal("EntryModel=Fvg", lines[night + 2 + LevelLines.Length]);
            Assert.Equal(7, lines.Count(l => l.StartsWith("Level", StringComparison.Ordinal)));
            Assert.Equal(7, lines.Count(l => l.StartsWith("Night", StringComparison.Ordinal)));
            Assert.Equal(109, lines.Length);
        }
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void ParameterFiles_TheLevelLinesCarryTheCbotsDefaultsInTheOrderOfItsDeclarations()
    {
        string source = BotSource();
        string[] defaults = { "20", "20", "\"18:15\"", "\"12:00\"", "\"16:30\"", "2.0" };
        int previous = -1;
        for (int i = 0; i < LevelNames.Length; i++)
        {
            string declaration = "[Parameter(\"" + LevelNames[i] + "\", DefaultValue = " + defaults[i] + ", Group = \"LevelBreak\")]";
            int at = source.IndexOf(declaration, StringComparison.Ordinal);
            Assert.True(at > previous, declaration);
            previous = at;

            // The file writes the default as the cBot declares it, a text without its quotation marks.
            Assert.Equal(LevelNames[i] + "=" + defaults[i].Trim('"'), LevelLines[i]);
        }
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void ParameterFiles_EveryKeyIsACbotParameterOnceAndInTheOrderOfTheDeclarations()
    {
        string source = BotSource();
        foreach (string name in AllFiles)
        {
            string[] lines = ParameterFile(name);
            Assert.Equal(lines.Length, Values(name).Count);
            int previous = -1;
            foreach (string line in lines)
            {
                string declaration = "[Parameter(\"" + Key(line) + "\", DefaultValue = ";
                int at = source.IndexOf(declaration, StringComparison.Ordinal);
                Assert.True(at > 0, name + ": " + line + " is not a parameter of the cBot");
                Assert.Equal(at, source.LastIndexOf(declaration, StringComparison.Ordinal));
                Assert.True(at > previous, name + ": " + line + " is out of the cBot's order");
                previous = at;
            }
        }
    }

    // ------------------------------------------------------------------ the risk lines (row BT)

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData("xauusd", "RiskPercent=0.6", "DrawdownBrakePercent=0.0")]
    [InlineData("xauusd-levelbreak", "RiskPercent=0.6", "DrawdownBrakePercent=0.0")]
    [InlineData("xauusd-overnight", "RiskPercent=0.5", "DrawdownBrakePercent=0.0")]
    [InlineData("audusd", "RiskPercent=0.6", "DrawdownBrakePercent=0.0")]
    [InlineData("eurusd", "RiskPercent=0.6", "DrawdownBrakePercent=0.0")]
    [InlineData("gbpusd", "RiskPercent=0.6", "DrawdownBrakePercent=0.0")]
    [InlineData("usdjpy", "RiskPercent=0.6", "DrawdownBrakePercent=0.0")]
    [InlineData("xauusd-challenge2step", "RiskPercent=1.25", "DrawdownBrakePercent=4.0")] // row CA: the risk of row BN, the brake on
    [InlineData("xauusd-overnight-challenge2step", "RiskPercent=1.0", "DrawdownBrakePercent=4.0")] // row CA: 1.25 until v0.21
    public void ParameterFiles_TheRiskLine_IsTheOneOfRowBt(string name, string risk, string brake)
    {
        string[] lines = ParameterFile(name);

        Assert.Single(lines, l => l.StartsWith("RiskPercent=", StringComparison.Ordinal));
        Assert.Single(lines, l => l == risk);
        Assert.Equal("MaxSpreadPips=0.0", lines[Array.IndexOf(lines, risk) - 1]);
        Assert.Equal(brake, lines[Array.IndexOf(lines, risk) + 1]);
        Assert.Single(lines, l => l == "LadderEnabled=false");
        Assert.Single(lines, l => l == "SizingPlan=Ladder");
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void ParameterFiles_TheThreeGoldInstances_RiskTogether17PercentInsideTheDailyBudgetOf2()
    {
        // Row BQ: 0.6 + 0.6 + 0.5 = 1.7% of initial capital at most, inside the 2% daily budget that counts every
        // open position and pending order of the account; the caps that would stop a second position are off.
        double together = 0.0;
        foreach (string name in new[] { "xauusd", "xauusd-levelbreak", "xauusd-overnight" })
        {
            Dictionary<string, string> values = Values(name);
            together += double.Parse(values["RiskPercent"], NumberStyles.Float, CultureInfo.InvariantCulture);
            Assert.Equal("2.0", values["DailyLossLimitPercent"]);
            Assert.Equal("2.0", values["MonthlyLossLimitPercent"]);
            Assert.Equal("8.0", values["MaxDrawdownPercent"]);
            Assert.Equal("100000.0", values["InitialCapital"]);
            Assert.Equal("2", values["MaxEntriesPerSymbolPerDay"]);
            Assert.Equal("6", values["MaxEntriesPerDay"]);
            Assert.Equal("false", values["OpenRiskCapEnabled"]);
            Assert.Equal("false", values["CurrencyCapEnabled"]);
            Assert.Equal("0.0", values["MinStopPips"]);
        }

        Assert.Equal(1.7, together, 9);
        Assert.True(together < 2.0);
    }

    // ------------------------------------------------------------------ the new file and the files that differ by design

    [Fact]
    [Trait("Req", "PLT-023")]
    public void ParameterFiles_TheLevelBreakFileDiffersFromTheGoldFileOnlyInModeAndHeartbeat()
    {
        string[] gold = ParameterFile("xauusd");
        string[] level = ParameterFile("xauusd-levelbreak");

        Assert.Equal(gold.Length, level.Length);
        (string Gold, string Level)[] differences = gold.Zip(level).Where(pair => pair.First != pair.Second).Select(pair => (pair.First, pair.Second)).ToArray();
        Assert.Equal(
            new[]
            {
                ("EntryMode=SessionRange", "EntryMode=LevelBreak"),
                ("HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd", "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd_levelbreak"),
            },
            differences);
        Assert.Equal("EntryMode=LevelBreak", level[0]);
        Assert.Single(level, l => l == "EntryModel=Fvg");
        Assert.Single(level, l => l.StartsWith("EntryMode=", StringComparison.Ordinal));
        Assert.Single(level, l => l.StartsWith("HeartbeatUrl=", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void ParameterFiles_TheThreeGoldFilesHaveThreeDifferentHeartbeatAddresses()
    {
        string[] heartbeats = new[] { "xauusd", "xauusd-overnight", "xauusd-levelbreak" }
            .Select(name => Assert.Single(ParameterFile(name), l => l.StartsWith("HeartbeatUrl=", StringComparison.Ordinal)))
            .ToArray();

        Assert.Equal(
            new[]
            {
                "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd",
                "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd_overnight",
                "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd_levelbreak",
            },
            heartbeats);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void ParameterFiles_TheOvernightFileDiffersFromTheGoldFileOnlyInModeRiskAndHeartbeat()
    {
        string[] gold = ParameterFile("xauusd");
        string[] night = ParameterFile("xauusd-overnight");

        Assert.Equal(gold.Length, night.Length);
        string[] differences = night.Where((line, i) => line != gold[i]).ToArray();
        Assert.Equal(new[] { "EntryMode=Overnight", "RiskPercent=0.5", "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_xauusd_overnight" }, differences);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void ParameterFiles_TheGoldFileAndTheFourCurrencyPairFiles_EqualApartFromTheHeartbeat()
    {
        string[] Without(string name) => ParameterFile(name).Where(l => !l.StartsWith("HeartbeatUrl=", StringComparison.Ordinal)).ToArray();

        string[] gold = Without("xauusd");
        foreach (string name in new[] { "audusd", "eurusd", "gbpusd", "usdjpy" })
        {
            Assert.Equal(gold, Without(name));
            Assert.Single(ParameterFile(name), l => l == "HeartbeatUrl=CHANGE_ME_heartbeat_address_for_" + name);
        }
    }

    // ------------------------------------------------------------------ the 2-Step Challenge files (row BU)

    private static string Sha256OfLines(IEnumerable<string> lines)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n")));
        return string.Concat(SHA256.HashData(bytes).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [Trait("Req", "PLT-024")]
    [InlineData("xauusd-challenge2step", "RiskPercent=1.25", "a01c7137203a63ec28b55eae4acac028e8f430c5aa59dd904fa1389f28ca80e6")]
    [InlineData("xauusd-overnight-challenge2step", "RiskPercent=1.0", "ab286c8791880e225e55fd28462f6ddc3a1e9ba26e558214310af86549a763bb")]
    public void ChallengeFiles_DifferFromTheirStateBeforeOnlyByTheLevelLinesTheTwoLinesOfWp47AndTheValuesOfRowCa(string name, string riskNow, string sha256Before)
    {
        // The checksum is that of the file at the commit before WP46 (lines ended by a line feed, UTF-8). WP46 added the
        // six Level lines; WP47 (PLT-024) added RangeTrendConfirm and LevelStaleHours and set the values of row CA, each
        // of which is mapped back here to its value before: 1.25 risk, no monthly limit, a 2% daily budget, no brake.
        var before = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [riskNow] = "RiskPercent=1.25",
            ["MonthlyLossLimitPercent=2.0"] = "MonthlyLossLimitPercent=0.0",
            ["DailyLossLimitPercent=2.5"] = "DailyLossLimitPercent=2.0",
            ["DrawdownBrakePercent=4.0"] = "DrawdownBrakePercent=0.0",
            ["DrawdownBrakeFactor=0.25"] = "DrawdownBrakeFactor=0.5",
        };
        string[] lines = ParameterFile(name);
        string[] without = lines
            .Where(line => !LevelLines.Contains(line) && line != "RangeTrendConfirm=true" && line != "LevelStaleHours=5.0")
            .Select(line => before.TryGetValue(line, out string? old) ? old : line)
            .ToArray();

        Assert.Equal(109, lines.Length);
        Assert.Equal(101, without.Length);
        Assert.All(before.Keys, line => Assert.Single(lines, l => l == line));
        Assert.Equal(sha256Before, Sha256OfLines(without));
        Assert.NotEqual(sha256Before, Sha256OfLines(lines));
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [Trait("Req", "PLT-024")]
    [InlineData("xauusd", "xauusd-challenge2step", "RiskPercent=0.6", "RiskPercent=1.25")]
    [InlineData("xauusd-overnight", "xauusd-overnight-challenge2step", "RiskPercent=0.5", "RiskPercent=1.0")]
    [InlineData("xauusd-levelbreak", "xauusd-levelbreak-challenge2step", "RiskPercent=0.6", "RiskPercent=0.5")]
    public void ChallengeFiles_DifferFromTheirInstantFileByTheValuesOfRowCa(string instantName, string challengeName, string instantRisk, string challengeRisk)
    {
        // Row CA (WP47) replaces the risk values of row BN: the monthly limit is 2% as in the Instant file (0% before), the
        // daily budget 2.5%, the brake 4% with a quarter of the risk; the account values of row BN stay.
        string[] instant = ParameterFile(instantName);
        string[] challenge = ParameterFile(challengeName);

        Assert.Equal(instant.Length, challenge.Length);
        (string Instant, string Challenge)[] differences = instant.Zip(challenge).Where(pair => pair.First != pair.Second).Select(pair => (pair.First, pair.Second)).ToArray();
        Assert.Equal(
            new[]
            {
                (instantRisk, challengeRisk),
                ("DrawdownBrakePercent=0.0", "DrawdownBrakePercent=4.0"),
                ("DrawdownBrakeFactor=0.5", "DrawdownBrakeFactor=0.25"),
                ("DailyLossLimitPercent=2.0", "DailyLossLimitPercent=2.5"),
                ("InitialCapital=100000.0", "InitialCapital=200000.0"),
                ("FtmoDailyLossPercent=3.0", "FtmoDailyLossPercent=5.0"),
                ("FtmoMaxLossMode=TrailingBalance", "FtmoMaxLossMode=Static"),
                ("FtmoGuardBufferPercent=0.5", "FtmoGuardBufferPercent=1.0"),
            },
            differences);
    }

    // ------------------------------------------------------------------ the files through the core, as the cBot builds its parameters

    // WP47 (PLT-024): internal so that Plt024DrawdownFilesTests reads the new files the same way; it reads the two new
    // lines as the cBot's BuildParameters does.
    internal static BotParameters FromFile(string name, string symbol, string baseAsset, string quote, double pip)
    {
        Dictionary<string, string> v = Values(name);
        double Number(string key) => double.Parse(v[key], NumberStyles.Float, CultureInfo.InvariantCulture);
        int Whole(string key) => int.Parse(v[key], NumberStyles.None, CultureInfo.InvariantCulture);
        bool Flag(string key) => v[key] switch
        {
            "true" => true,
            "false" => false,
            _ => throw new FormatException(key + " is neither true nor false"),
        };
        TimeSpan Time(string key) => TimeSpan.ParseExact(v[key], @"hh\:mm", CultureInfo.InvariantCulture);

        EntryMode mode = Enum.Parse<EntryMode>(v["EntryMode"]);
        SymbolProfileResult profile = SymbolProfile.Resolve(symbol, baseAsset, quote, pip, 0.0, Number("MaxSpreadPips"), Number("MinStopPips"), Number("ChochMinStopPips"), Number("MaxVolumeUnits"));
        var signal = new SignalParameters
        {
            BiasTimeFrame = Enum.Parse<TimeFrame>(v["BiasTimeFrame"]),
            ZoneTimeFrame = Enum.Parse<TimeFrame>(v["ZoneTimeFrame"]),
            BiasEmaPeriod = Whole("BiasEmaPeriod"),
            AtrPeriod = Whole("AtrPeriod"),
            SwingStrength = Whole("SwingStrength"),
            ImpulseAtrMult = Number("ImpulseAtrMult"),
            MaxImpulseBars = Whole("MaxImpulseBars"),
            MaxBaseBars = Whole("MaxBaseBars"),
            RequireBos = Flag("RequireBos"),
            MinZoneAtr = Number("MinZoneAtr"),
            MaxZoneAtr = Number("MaxZoneAtr"),
            MaxZoneAgeBars = Whole("MaxZoneAgeBars"),
            ConfirmWindowBars = Whole("ConfirmWindowBars"),
            MinFvgAtr = Number("MinFvgAtr"),
            EntryLevelPct = Number("EntryLevelPct"),
            StopBufferAtr = Number("StopBufferAtr"),
            RewardRisk = Number("RewardRisk"),
        };
        var execution = new ExecutionParameters
        {
            SessionStartUtc = ChochText.SessionStartUtc(v["SessionStartUtc"]),
            SessionEndUtc = ChochText.SessionEndUtc(v["SessionEndUtc"]),
            FridayNoEntryUtc = Time("FridayNoEntryUtc"),
            FridayCloseUtc = Time("FridayCloseUtc"),
            MaxSpreadPips = profile.MaxSpreadPips,
            MinStopPips = profile.MinStopPips,
            MaxStopAtr = Number("MaxStopAtr"),
            CostToRiskMax = Number("CostToRiskMax"),
            MinFvgSpreadMult = Number("MinFvgSpreadMult"),
            MinRoomR = Number("MinRoomR"),
            EntryExpiryBars = Whole("EntryExpiryBars"),
        };
        SessionRangeParameters sessionRange = SessionRangeText.Build(v["RangeStartNy"], v["RangeEndNy"], v["RangeLastEntryNy"], v["RangeExitNy"], Number("RangeMinWidthAtr"), Number("RangeStopAtr"), Whole("RangeTrendFastEma"));
        sessionRange = SessionRangeText.WithConfirm(sessionRange, Flag("RangeTrendConfirm"));
        OvernightParameters overnight = OvernightText.Build(v["NightEntryNy"], v["NightLatestNy"], v["NightExitNy"], Number("NightEntryBufferAtr"), Number("NightStopAtr"), Number("NightTargetR"), Whole("NightOrderMinutes"));
        LevelBreakParameters levelBreak = LevelBreakText.Build(Whole("LevelLookbackDays"), Whole("LevelTrendFastEma"), v["LevelStartNy"], v["LevelLastEntryNy"], v["LevelExitNy"], Number("LevelStopAtr"));
        levelBreak = LevelBreakText.WithStaleHours(levelBreak, Number("LevelStaleHours"));
        ChochParameters? choch = ChochText.Build(v["EntryModel"], mode, Flag("RequireSweep"), Whole("ChochWindowBars"), Flag("ChochUseBias"), Flag("ChochStopAtDistal"), Number("ChochTargetBufferAtr"), profile.ChochMinStopPips, Number("MinRewardRisk"));

        var parameters = new BotParameters
        {
            Symbol = symbol,
            Signal = signal,
            Execution = execution,
            SessionRange = mode == EntryMode.SessionRange ? sessionRange : null,
            Overnight = mode == EntryMode.Overnight ? overnight : null,
            LevelBreak = mode == EntryMode.LevelBreak ? levelBreak : null,
            Choch = choch,
            Risk = new RiskParameters
            {
                RiskEpochDate = RiskData.Epoch,
                RiskPercent = Number("RiskPercent"),
                DrawdownBrakePercent = Number("DrawdownBrakePercent"),
                DrawdownBrakeFactor = Number("DrawdownBrakeFactor"),
                MaxOpenRiskPercent = Number("MaxOpenRiskPercent"),
                MaxPositionsPerCurrency = Whole("MaxPositionsPerCurrency"),
                DailyLossLimitPercent = Number("DailyLossLimitPercent"),
                MonthlyLossLimitPercent = Number("MonthlyLossLimitPercent"),
                MaxDrawdownPercent = Number("MaxDrawdownPercent"),
                InitialCapital = Number("InitialCapital"),
                FtmoDailyLossPercent = Number("FtmoDailyLossPercent"),
                FtmoMaxLossPercent = Number("FtmoMaxLossPercent"),
                FtmoMaxLossMode = FtmoInstantText.MaxLossMode(v["FtmoMaxLossMode"]),
                FtmoGuardBufferPercent = Number("FtmoGuardBufferPercent"),
                ConsistencyMaxPercent = Number("ConsistencyMaxPercent"),
                RewardPeriodStartDate = FtmoInstantText.RewardPeriodStart(v["RewardPeriodStartDate"]),
                MaxEntriesPerSymbolPerDay = Whole("MaxEntriesPerSymbolPerDay"),
                MaxEntriesPerDay = Whole("MaxEntriesPerDay"),
                MaxRequestsPerHour = Whole("MaxRequestsPerHour"),
                MaxRequestsPerDay = Whole("MaxRequestsPerDay"),
                MaxErrorsPerHour = Whole("MaxErrorsPerHour"),
                MaxVolumeUnits = profile.MaxVolumeUnits,
                LadderEnabled = Flag("LadderEnabled"),
                SizingPlan = SizingPlanText.Parse(v["SizingPlan"]),
                RecoveryRunLossPercent = Number("RecoveryRunLossPercent"),
                RecoveryMaxRiskPercent = Number("RecoveryMaxRiskPercent"),
                SanityCapEnabled = Flag("SanityCapEnabled"),
                SanityCapPercent = Number("SanityCapPercent"),
                OpenRiskCapEnabled = Flag("OpenRiskCapEnabled"),
                CurrencyCapEnabled = Flag("CurrencyCapEnabled"),
            },
            SymbolProfile = profile,
        };
        parameters.Validate(isBacktest: true);
        return parameters;
    }

    internal static string HashOf(BotParameters parameters)
    {
        return ParameterHash.Compute(parameters.Signal, parameters.Execution, parameters.Breakout, parameters.SessionRange, parameters.Choch, parameters.SymbolProfile, parameters.Overnight, parameters.LevelBreak);
    }

    // WP47 (PLT-024): the hashes of the SessionRange and the LevelBreak files carry RangeTrendConfirm=true and
    // LevelStaleHours=5 (1707751a and 6c676875 until v0.21; computed with hashlib, script in the pull request of WP47);
    // the Overnight hash does not change. The Challenge files take the values of row CA.
    [Theory]
    [Trait("Req", "PLT-023")]
    [Trait("Req", "PLT-024")]
    [InlineData("xauusd", 1.0, EntryMode.SessionRange, 0.6, 0.0, "ce28e5f0")]
    [InlineData("xauusd", 0.01, EntryMode.SessionRange, 0.6, 0.0, "ce28e5f0")]
    [InlineData("xauusd-overnight", 1.0, EntryMode.Overnight, 0.5, 0.0, "caac2d93")]
    [InlineData("xauusd-overnight", 0.01, EntryMode.Overnight, 0.5, 0.0, "caac2d93")]
    [InlineData("xauusd-levelbreak", 1.0, EntryMode.LevelBreak, 0.6, 0.0, "305b6342")]
    [InlineData("xauusd-levelbreak", 0.01, EntryMode.LevelBreak, 0.6, 0.0, "305b6342")]
    [InlineData("xauusd-challenge2step", 1.0, EntryMode.SessionRange, 1.25, 4.0, "ce28e5f0")]
    [InlineData("xauusd-challenge2step", 0.01, EntryMode.SessionRange, 1.25, 4.0, "ce28e5f0")]
    [InlineData("xauusd-overnight-challenge2step", 1.0, EntryMode.Overnight, 1.0, 4.0, "caac2d93")]
    [InlineData("xauusd-overnight-challenge2step", 0.01, EntryMode.Overnight, 1.0, 4.0, "caac2d93")]
    public void GoldFiles_ThroughTheCore_AcceptedWithTheModeTheRiskAndThePinnedHash(string name, double pip, EntryMode mode, double riskPercent, double brake, string hash)
    {
        BotParameters parameters = FromFile(name, "XAUUSD", "XAU", "USD", pip);

        Assert.Equal(mode, parameters.Mode);
        Assert.Equal(riskPercent, parameters.Risk.RiskPercent);
        Assert.False(parameters.Risk.LadderEnabled);
        Assert.Equal(brake, parameters.Risk.DrawdownBrakePercent);
        Assert.Null(parameters.Choch);
        Assert.Equal(SymbolProfileKind.Gold, parameters.SymbolProfile!.Profile);
        Assert.True(parameters.SymbolProfile.MinStopPipsAuto);
        Assert.Equal(5.0, parameters.Execution.MinStopPips * pip, 9);
        Assert.Equal(0.4, parameters.Execution.MaxSpreadPips * pip, 9);
        Assert.Equal(1000.0, parameters.Risk.MaxVolumeUnits);
        Assert.Equal(hash, HashOf(parameters));
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData("audusd", "AUDUSD", "AUD", "USD", 0.0001)]
    [InlineData("eurusd", "EURUSD", "EUR", "USD", 0.0001)]
    [InlineData("gbpusd", "GBPUSD", "GBP", "USD", 0.0001)]
    [InlineData("usdjpy", "USDJPY", "USD", "JPY", 0.01)]
    [Trait("Req", "PLT-024")]
    public void CurrencyPairFiles_ThroughTheCore_AcceptedWithSessionRange06AndTheHashEa7a63b5(string name, string symbol, string baseAsset, string quote, double pip)
    {
        BotParameters parameters = FromFile(name, symbol, baseAsset, quote, pip);

        Assert.Equal(EntryMode.SessionRange, parameters.Mode);
        Assert.Equal(0.6, parameters.Risk.RiskPercent);
        Assert.Equal(SymbolProfileKind.Fx, parameters.SymbolProfile!.Profile);
        Assert.Equal(12.0, parameters.Execution.MinStopPips);
        // WP47 (PLT-024): with RangeTrendConfirm=true (3280d399 until v0.21).
        Assert.True(parameters.SessionRange!.RangeTrendConfirm);
        Assert.Equal("ea7a63b5", HashOf(parameters));
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void LevelBreakFile_ThroughTheCore_CarriesTheLevelDefaultsAndNoOtherMode()
    {
        BotParameters parameters = FromFile("xauusd-levelbreak", "XAUUSD", "XAU", "USD", 0.01);

        // WP47 (PLT-024): the file carries LevelStaleHours=5.0; every other Level value is the core default.
        Assert.Equal(new LevelBreakParameters { LevelStaleHours = 5.0 }, parameters.LevelBreak);
        Assert.Null(parameters.SessionRange);
        Assert.Null(parameters.Overnight);
        Assert.Null(parameters.Breakout);
        Assert.Equal(2.0, parameters.Signal.RewardRisk);
        Assert.Equal(50, parameters.Signal.BiasEmaPeriod);
        Assert.Equal(TimeSpan.Zero, parameters.Execution.SessionStartUtc);
        Assert.Equal(TimeSpan.FromHours(24.0), parameters.Execution.SessionEndUtc);
        Assert.Equal(TimeSpan.FromHours(12.0), parameters.Execution.FridayNoEntryUtc);
        Assert.Equal(TimeSpan.FromHours(20.0), parameters.Execution.FridayCloseUtc);
        Assert.Equal(2.0, parameters.Risk.DailyLossLimitPercent);
        Assert.Equal(2.0, parameters.Risk.MonthlyLossLimitPercent);
        Assert.Equal(2, parameters.Risk.MaxEntriesPerSymbolPerDay);
        Assert.Equal(6, parameters.Risk.MaxEntriesPerDay);
        Assert.False(parameters.Risk.OpenRiskCapEnabled);
        Assert.False(parameters.Risk.CurrencyCapEnabled);
    }
}

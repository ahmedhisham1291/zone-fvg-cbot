using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Risk;
using ZoneFvg.Core.Signals;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// PLT-023: LevelBreak in the cBot and the risk default 0.6 (spec v0.21, rows BO, BS and BT). What
/// can be checked without cTrader is checked here: the cBot's parameter declarations and
/// <c>BuildParameters</c> in its source, the six texts and numbers read by the core
/// (<see cref="LevelBreakText"/>), the cBot's default values run through the core's own functions
/// in the cBot's order, the core's start line with gold's automatic profile, and the smallest stop
/// of 5 USD in the execution layer. The pinned hashes were computed outside the code under test
/// with Python's hashlib (the script is shown in the pull request of WP46). The parameter files
/// are in <see cref="Plt023ParameterFilesTests"/>.
/// </summary>
public class Plt023CbotLevelBreakTests
{
    /// <summary>The six Level fields of the canonical text with the defaults, written by hand (SIG-044).</summary>
    private const string LevelPart = "LevelLookbackDays=20;LevelTrendFastEma=20;LevelStartNy=18:15:00;LevelLastEntryNy=12:00:00;LevelExitNy=16:30:00;LevelStopAtr=2;";

    private const string RangeId = "RH-20260114";

    /// <summary>Tuesday 2026-03-10 12:00 UTC, before the evaluation of the trading day Wednesday 2026-03-11.</summary>
    private static readonly DateTime Start = Data.Utc(2026, 3, 10, 12, 0);

    /// <summary>18:15 New York of the evening before 2026-03-11 (summer time): 22:15 UTC.</summary>
    private static readonly DateTime Placement = Data.Utc(2026, 3, 10, 22, 15);

    private static readonly string[] LevelDeclarations =
    {
        "[Parameter(\"LevelLookbackDays\", DefaultValue = 20, Group = \"LevelBreak\")]",
        "[Parameter(\"LevelTrendFastEma\", DefaultValue = 20, Group = \"LevelBreak\")]",
        "[Parameter(\"LevelStartNy\", DefaultValue = \"18:15\", Group = \"LevelBreak\")]",
        "[Parameter(\"LevelLastEntryNy\", DefaultValue = \"12:00\", Group = \"LevelBreak\")]",
        "[Parameter(\"LevelExitNy\", DefaultValue = \"16:30\", Group = \"LevelBreak\")]",
        "[Parameter(\"LevelStopAtr\", DefaultValue = 2.0, Group = \"LevelBreak\")]",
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
    [Trait("Req", "PLT-023")]
    public void Bot_TheSixLevelParameters_DeclaredOnceInOrderBetweenNightOrderMinutesAndEntryModel()
    {
        string source = BotSource();
        int previous = Once(source, "[Parameter(\"NightOrderMinutes\", DefaultValue = 60, Group = \"Overnight\")]");
        foreach (string declaration in LevelDeclarations)
        {
            int at = Once(source, declaration);
            Assert.True(at > previous, declaration);
            Assert.DoesNotContain("[Parameter(", source.Substring(previous + 1, at - previous - 1), StringComparison.Ordinal);
            previous = at;
        }

        // WP47 (PLT-024): LevelStaleHours follows the six, before EntryModel; seven LevelBreak declarations (six until v0.21).
        int stale = Once(source, "[Parameter(\"LevelStaleHours\", DefaultValue = 5.0, Group = \"LevelBreak\")]");
        Assert.True(stale > previous);
        Assert.DoesNotContain("[Parameter(", source.Substring(previous + 1, stale - previous - 1), StringComparison.Ordinal);
        previous = stale;
        int next = Once(source, "[Parameter(\"EntryModel\", DefaultValue = \"Fvg\", Group = \"Entry model\")]");
        Assert.True(next > previous);
        Assert.DoesNotContain("[Parameter(", source.Substring(previous + 1, next - previous - 1), StringComparison.Ordinal);
        Assert.Equal(7, source.Split("Group = \"LevelBreak\")]", StringSplitOptions.None).Length - 1);
        Assert.Equal(7, source.Split("[Parameter(\"Level", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Bot_EachLevelDeclaration_HasASummaryNamingPlt023AndSpec311()
    {
        string source = BotSource();
        foreach (string declaration in LevelDeclarations)
        {
            int at = Once(source, declaration);
            int summary = source.LastIndexOf("/// <summary>", at, StringComparison.Ordinal);
            string text = source.Substring(summary, at - summary);

            Assert.DoesNotContain("[Parameter(", text, StringComparison.Ordinal);
            Assert.StartsWith("/// <summary>LevelBreak: ", text, StringComparison.Ordinal);
            Assert.Contains("PLT-023", text, StringComparison.Ordinal);
            Assert.Contains("spec 3.11", text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData("public int LevelLookbackDays { get; set; }")]
    [InlineData("public int LevelTrendFastEma { get; set; }")]
    [InlineData("public string LevelStartNy { get; set; } = \"18:15\";")]
    [InlineData("public string LevelLastEntryNy { get; set; } = \"12:00\";")]
    [InlineData("public string LevelExitNy { get; set; } = \"16:30\";")]
    [InlineData("public double LevelStopAtr { get; set; }")]
    [InlineData("[Parameter(\"RiskPercent\", DefaultValue = 0.6, Group = \"Risk\")]")]
    [InlineData("[Parameter(\"EntryMode\", DefaultValue = \"SessionRange\", Group = \"Entry mode\")]")]
    [InlineData("[Parameter(\"EntryModel\", DefaultValue = \"Fvg\", Group = \"Entry model\")]")]
    [InlineData("[Parameter(\"MinStopPips\", DefaultValue = 0.0, Group = \"Execution\")]")]
    [InlineData("[Parameter(\"DrawdownBrakePercent\", DefaultValue = 0.0, Group = \"Risk\")]")]
    [InlineData("[Parameter(\"LadderEnabled\", DefaultValue = false, Group = \"Risk\")]")]
    [InlineData("[Parameter(\"DailyLossLimitPercent\", DefaultValue = 2.0, Group = \"Risk\")]")]
    [InlineData("[Parameter(\"MaxEntriesPerSymbolPerDay\", DefaultValue = 2, Group = \"Risk\")]")]
    [InlineData("[Parameter(\"MaxEntriesPerDay\", DefaultValue = 6, Group = \"Risk\")]")]
    public void Bot_PropertiesAndDefaults_DeclaredOnce(string declaration)
    {
        Once(BotSource(), declaration);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Bot_RiskPercent_DeclaredOnceWithTheDefault06AndPassedToTheCore()
    {
        string source = BotSource();

        Assert.Single(source.Split("[Parameter(\"RiskPercent\"", StringSplitOptions.None).Skip(1));
        Assert.DoesNotContain("DefaultValue = 0.75", source, StringComparison.Ordinal);
        int start = source.IndexOf("private RiskParameters BuildRisk(", StringComparison.Ordinal);
        int end = source.IndexOf("private NewsParameters BuildNews(", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start);
        Assert.Contains("RiskPercent = RiskPercent,", source.Substring(start, end - start), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Bot_EntryMode_AcceptsLevelBreakByTheNameOfTheCoresEnum()
    {
        string build = BuildParametersBody(BotSource());

        // The adapter accepts exactly the names of the core's enum, case-sensitive, and lists them in a refusal.
        Assert.Contains("CoreEntryMode mode = ParameterText.EnumName<CoreEntryMode>(nameof(EntryMode), EntryMode);", build, StringComparison.Ordinal);
        Assert.Equal(new[] { "ZoneFvg", "Breakout", "SessionRange", "Overnight", "LevelBreak" }, Enum.GetNames<EntryMode>());
        Assert.Contains("CoreEntryMode.LevelBreak => null,", build, StringComparison.Ordinal);
        Assert.Contains("\" must be one of: ZoneFvg, Breakout, SessionRange, Overnight, LevelBreak.\"", build, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Bot_BuildParameters_ChecksTheLevelValuesInEveryModeAndPassesThemInLevelBreakModeOnly()
    {
        string source = BotSource();
        string build = BuildParametersBody(source);
        const string check = "LevelBreakParameters levelBreak = LevelBreakText.Build(LevelLookbackDays, LevelTrendFastEma, LevelStartNy, LevelLastEntryNy, LevelExitNy, LevelStopAtr);";

        int at = build.IndexOf(check, StringComparison.Ordinal);
        Assert.True(at > 0, check);
        Assert.Equal(at, build.LastIndexOf(check, StringComparison.Ordinal));

        // In every mode: the check is a statement of its own before the parameters are put together, and
        // nothing before it in the method branches on the mode.
        string before = build.Substring(0, at);
        Assert.DoesNotContain("if (", before, StringComparison.Ordinal);
        Assert.DoesNotContain("switch", before, StringComparison.Ordinal);
        Assert.DoesNotContain("return", before, StringComparison.Ordinal);
        Assert.True(at < build.IndexOf("return new BotParameters", StringComparison.Ordinal));
        Assert.True(build.IndexOf("OvernightText.Build(", StringComparison.Ordinal) < at);

        // In LevelBreak mode only.
        Assert.Contains("LevelBreak = mode == CoreEntryMode.LevelBreak ? levelBreak : null,", build, StringComparison.Ordinal);
        Assert.Single(build.Split("LevelBreak = ", StringSplitOptions.None).Skip(1));
        Assert.Contains("Overnight = mode == CoreEntryMode.Overnight ? overnight : null,", build, StringComparison.Ordinal);
        Assert.Contains("SessionRange = mode == CoreEntryMode.SessionRange ? sessionRange : null,", build, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Bot_TheWarmupLineOfTheStart_CountsTheLevelBreakBars()
    {
        string source = BotSource();

        Once(source, "var warmup = WarmupCalculator.For(parameters.Signal, parameters.Breakout, parameters.SessionRange, parameters.Choch, parameters.Overnight, parameters.LevelBreak);");
        Assert.DoesNotContain("parameters.Choch, parameters.Overnight);", source, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ the cBot texts through the core

    [Fact]
    [Trait("Req", "PLT-023")]
    public void LevelBreakText_TheDefaults_GiveTheCoreDefaults()
    {
        LevelBreakParameters parameters = LevelBreakText.Build(20, 20, "18:15", "12:00", "16:30", 2.0);

        Assert.Equal(new LevelBreakParameters(), parameters);
        Assert.Equal(new TimeSpan(18, 15, 0), parameters.LevelStartNy);
        Assert.Equal(new TimeSpan(12, 0, 0), parameters.LevelLastEntryNy);
        Assert.Equal(new TimeSpan(16, 30, 0), parameters.LevelExitNy);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void LevelBreakText_OtherValidValues_AreRead()
    {
        LevelBreakParameters parameters = LevelBreakText.Build(2, 2, "17:00", "17:01", "16:59", 10.0);

        Assert.Equal(2, parameters.LevelLookbackDays);
        Assert.Equal(2, parameters.LevelTrendFastEma);
        Assert.Equal(new TimeSpan(17, 0, 0), parameters.LevelStartNy);
        Assert.Equal(new TimeSpan(17, 1, 0), parameters.LevelLastEntryNy);
        Assert.Equal(new TimeSpan(16, 59, 0), parameters.LevelExitNy);
        Assert.Equal(10.0, parameters.LevelStopAtr);
        Assert.Equal(100, LevelBreakText.Build(100, 20, "18:15", "12:00", "16:30", 0.01).LevelLookbackDays);
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData("1815", "12:00", "16:30", "LevelStartNy")]
    [InlineData("8:15", "12:00", "16:30", "LevelStartNy")]
    [InlineData("24:00", "12:00", "16:30", "LevelStartNy")]
    [InlineData(null, "12:00", "16:30", "LevelStartNy")]
    [InlineData("18:15", "12.00", "16:30", "LevelLastEntryNy")]
    [InlineData("18:15", "12:60", "16:30", "LevelLastEntryNy")]
    [InlineData("18:15", "", "16:30", "LevelLastEntryNy")]
    [InlineData("18:15", "12:00", "16:30:00", "LevelExitNy")]
    [InlineData("18:15", "12:00", "noon", "LevelExitNy")]
    [InlineData("18:15", "12:00", null, "LevelExitNy")]
    public void LevelBreakText_ATextThatIsNotATimeOfDay_RefusedNamingTheCbotParameter(string? start, string? lastEntry, string? exit, string name)
    {
        var exception = Assert.Throws<ArgumentException>(() => LevelBreakText.Build(20, 20, start, lastEntry, exit, 2.0));

        Assert.Equal(name, exception.ParamName);
        Assert.StartsWith(name + " must be a New York time of day written as HH:mm, for example 18:15.", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData("18:15", "18:15", "16:30", "LevelLastEntryNy")]
    [InlineData("18:15", "18:00", "16:30", "LevelLastEntryNy")]
    [InlineData("18:15", "17:00", "16:30", "LevelLastEntryNy")]
    [InlineData("18:15", "12:00", "12:00", "LevelExitNy")]
    [InlineData("18:15", "12:00", "11:45", "LevelExitNy")]
    [InlineData("18:15", "12:00", "17:30", "LevelExitNy")]
    public void LevelBreakText_TimesOutOfTheOrderOfTheTradingDay_RefusedNamingTheLaterOne(string start, string lastEntry, string exit, string name)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => LevelBreakText.Build(20, 20, start, lastEntry, exit, 2.0));

        Assert.Equal(name, exception.ParamName);
        Assert.StartsWith(name + " must be after ", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1, 20, 2.0, "LevelLookbackDays")]
    [InlineData(101, 20, 2.0, "LevelLookbackDays")]
    [InlineData(0, 20, 2.0, "LevelLookbackDays")]
    [InlineData(20, 1, 2.0, "LevelTrendFastEma")]
    [InlineData(20, 0, 2.0, "LevelTrendFastEma")]
    [InlineData(20, 20, 0.0, "LevelStopAtr")]
    [InlineData(20, 20, -2.0, "LevelStopAtr")]
    [InlineData(20, 20, 10.01, "LevelStopAtr")]
    [InlineData(20, 20, double.NaN, "LevelStopAtr")]
    [InlineData(20, 20, double.PositiveInfinity, "LevelStopAtr")]
    public void LevelBreakText_ANumberOutOfRange_RefusedNamingTheCbotParameter(int lookback, int fast, double stop, string name)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => LevelBreakText.Build(lookback, fast, "18:15", "12:00", "16:30", stop));

        Assert.Equal(name, exception.ParamName);
        Assert.StartsWith(name + " must be ", exception.Message, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ the defaults through the core, in the cBot's order

    private sealed record LevelTexts(int Lookback = 20, int Fast = 20, string? Start = "18:15", string? LastEntry = "12:00", string? Exit = "16:30", double Stop = 2.0);

    // BuildParameters of the cBot: the profile, the session, the range, Night and Level values (each checked in
    // every mode), EntryModel, then the parameters with the values of the chosen mode only, then the core's Validate
    // and the every-mode check of the breakout values. Breakout mode needs a window that ends before 24:00.
    private static BotParameters Defaults(double pip, EntryMode mode = EntryMode.LevelBreak, string model = "Fvg", LevelTexts? level = null, string symbol = "XAUUSD", string baseAsset = "XAU")
    {
        LevelTexts texts = level ?? new LevelTexts();
        TimeSpan startUtc = ChochText.SessionStartUtc(mode == EntryMode.Breakout ? "07:00" : "00:00");
        TimeSpan endUtc = ChochText.SessionEndUtc(mode == EntryMode.Breakout ? "17:00" : "24:00");
        SymbolProfileResult profile = SymbolProfile.Resolve(symbol, baseAsset, "USD", pip, 0.0, 0.0, 0.0, 0.0, 0.0);
        var execution = new ExecutionParameters { SessionStartUtc = startUtc, SessionEndUtc = endUtc, MaxSpreadPips = profile.MaxSpreadPips, MinStopPips = profile.MinStopPips };
        SessionRangeParameters sessionRange = SessionRangeText.Build("19:00", "03:00", "12:00", "16:30", 0.5, 1.0, 20);
        OvernightParameters overnight = OvernightText.Build("18:15", "19:00", "02:45", 0.03, 1.0, 5.0, 60);
        LevelBreakParameters levelBreak = LevelBreakText.Build(texts.Lookback, texts.Fast, texts.Start, texts.LastEntry, texts.Exit, texts.Stop);
        ChochParameters? choch = ChochText.Build(model, mode, false, 32, true, false, 0.1, profile.ChochMinStopPips, 2.0);
        var breakout = new BreakoutParameters { WindowStartUtc = startUtc, WindowEndUtc = endUtc, TrendSlowEmaPeriod = 200, LastConfirmUtc = TimeSpan.FromHours(8.0) };

        var parameters = new BotParameters
        {
            Symbol = symbol,
            Execution = execution,
            Breakout = mode == EntryMode.Breakout ? breakout : null,
            SessionRange = mode == EntryMode.SessionRange ? sessionRange : null,
            Overnight = mode == EntryMode.Overnight ? overnight : null,
            LevelBreak = mode == EntryMode.LevelBreak ? levelBreak : null,
            Choch = choch,
            Risk = new RiskParameters
            {
                RiskEpochDate = RiskData.Epoch,
                RiskPercent = 0.6,
                DrawdownBrakePercent = 0.0,
                DrawdownBrakeFactor = 0.5,
                DailyLossLimitPercent = 2.0,
                MonthlyLossLimitPercent = 2.0,
                MaxDrawdownPercent = 8.0,
                InitialCapital = 100000.0,
                FtmoDailyLossPercent = 3.0,
                FtmoMaxLossPercent = 10.0,
                FtmoMaxLossMode = FtmoInstantText.MaxLossMode("TrailingBalance"),
                FtmoGuardBufferPercent = 0.5,
                ConsistencyMaxPercent = 30.0,
                LadderEnabled = false,
                SizingPlan = SizingPlanText.Parse("Ladder"),
                MaxVolumeUnits = profile.MaxVolumeUnits,
            },
            SymbolProfile = profile,
        };
        parameters.Validate(isBacktest: true);
        ChochText.ForEveryModeCheck(breakout, mode).Validate();
        return parameters;
    }

    private static string HashOf(BotParameters parameters)
    {
        return ParameterHash.Compute(parameters.Signal, parameters.Execution, parameters.Breakout, parameters.SessionRange, parameters.Choch, parameters.SymbolProfile, parameters.Overnight, parameters.LevelBreak);
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0, 5.0)]
    [InlineData(0.01, 500.0)]
    public void Defaults_LevelBreakGoldThroughTheCore_AcceptedWithTheHash6c676875(double pip, double minStopPips)
    {
        BotParameters parameters = Defaults(pip);

        Assert.Equal(EntryMode.LevelBreak, parameters.Mode);
        Assert.Equal(new LevelBreakParameters(), parameters.LevelBreak);
        Assert.Null(parameters.SessionRange);
        Assert.Null(parameters.Overnight);
        Assert.Null(parameters.Breakout);
        Assert.Null(parameters.Choch);
        Assert.Equal(0.6, parameters.Risk.RiskPercent);
        Assert.False(parameters.Risk.LadderEnabled);
        Assert.Equal(0.0, parameters.Risk.DrawdownBrakePercent);
        Assert.Equal(SymbolProfileKind.Gold, parameters.SymbolProfile!.Profile);
        Assert.Equal(minStopPips, parameters.Execution.MinStopPips);
        Assert.Equal("6c676875", HashOf(parameters));
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [Trait("Req", "SIG-035")]
    [InlineData(1.0)]
    [InlineData(0.01)]
    public void Defaults_LevelBreakWithEntryModelChoch_RefusedNamingEntryModel(double pip)
    {
        var exception = Assert.Throws<ArgumentException>(() => Defaults(pip, model: "Choch"));

        Assert.Equal("EntryModel", exception.ParamName);
        Assert.StartsWith("EntryModel Choch needs EntryMode ZoneFvg, but EntryMode is LevelBreak.", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(EntryMode.ZoneFvg, null)]
    [InlineData(EntryMode.Breakout, null)]
    [InlineData(EntryMode.SessionRange, "1707751a")]
    [InlineData(EntryMode.Overnight, "caac2d93")]
    [InlineData(EntryMode.LevelBreak, "6c676875")]
    public void Defaults_InEveryMode_AcceptedAndTheLevelValuesReachTheCoreInLevelBreakModeOnly(EntryMode mode, string? hash)
    {
        BotParameters parameters = Defaults(0.01, mode);

        Assert.Equal(mode, parameters.Mode);
        Assert.Equal(mode == EntryMode.LevelBreak, parameters.LevelBreak is not null);
        string text = ParameterHash.Canonical(parameters.Signal, parameters.Execution, parameters.Breakout, parameters.SessionRange, parameters.Choch, parameters.SymbolProfile, parameters.Overnight, parameters.LevelBreak);
        Assert.Equal(mode == EntryMode.LevelBreak, text.EndsWith(LevelPart, StringComparison.Ordinal));
        Assert.Equal(mode == EntryMode.LevelBreak, text.Contains("LevelLookbackDays", StringComparison.Ordinal));
        Assert.Equal(mode == EntryMode.LevelBreak, text.Contains("LevelStopAtr", StringComparison.Ordinal));
        if (hash is not null)
        {
            Assert.Equal(hash, HashOf(parameters));
        }
    }

    public static IEnumerable<object[]> BadLevelValuesInEveryMode()
    {
        (LevelTexts Texts, string Name)[] bad =
        {
            (new LevelTexts(Lookback: 1), "LevelLookbackDays"),
            (new LevelTexts(Lookback: 101), "LevelLookbackDays"),
            (new LevelTexts(Fast: 1), "LevelTrendFastEma"),
            (new LevelTexts(Start: "1815"), "LevelStartNy"),
            (new LevelTexts(Start: "24:00"), "LevelStartNy"),
            (new LevelTexts(LastEntry: "12.00"), "LevelLastEntryNy"),
            (new LevelTexts(LastEntry: "18:00"), "LevelLastEntryNy"),
            (new LevelTexts(Exit: ""), "LevelExitNy"),
            (new LevelTexts(Exit: "11:45"), "LevelExitNy"),
            (new LevelTexts(Stop: 0.0), "LevelStopAtr"),
            (new LevelTexts(Stop: 10.5), "LevelStopAtr"),
            (new LevelTexts(Stop: double.NaN), "LevelStopAtr"),
        };
        foreach (EntryMode mode in Enum.GetValues<EntryMode>())
        {
            foreach ((LevelTexts texts, string name) in bad)
            {
                yield return new object[] { mode, texts.Lookback, texts.Fast, texts.Start!, texts.LastEntry!, texts.Exit!, texts.Stop, name };
            }
        }
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [MemberData(nameof(BadLevelValuesInEveryMode))]
    public void Defaults_ABadLevelValue_RefusedNamingItInEveryMode(EntryMode mode, int lookback, int fast, string start, string lastEntry, string exit, double stop, string name)
    {
        var texts = new LevelTexts(lookback, fast, start, lastEntry, exit, stop);

        var exception = Assert.ThrowsAny<ArgumentException>(() => Defaults(0.01, mode, level: texts));

        Assert.Equal(name, exception.ParamName);
        Assert.StartsWith(name + " must be ", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    [Trait("Req", "SIG-044")]
    public void Defaults_LevelTrendFastEmaAtBiasEmaPeriod_RefusedInLevelBreakModeOnly()
    {
        var atThePeriod = new LevelTexts(Fast: 50);

        // Stand-alone the value is in range; that it is below BiasEmaPeriod (50) is checked where the mode uses it.
        Assert.Equal(50, LevelBreakText.Build(20, 50, "18:15", "12:00", "16:30", 2.0).LevelTrendFastEma);
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => Defaults(0.01, EntryMode.LevelBreak, level: atThePeriod));
        Assert.Equal("LevelTrendFastEma", exception.ParamName);
        Assert.StartsWith("LevelTrendFastEma must be below BiasEmaPeriod (50) but was 50.", exception.Message, StringComparison.Ordinal);

        Assert.Equal(49, Defaults(0.01, EntryMode.LevelBreak, level: new LevelTexts(Fast: 49)).LevelBreak!.LevelTrendFastEma);
        Assert.Null(Defaults(0.01, EntryMode.SessionRange, level: atThePeriod).LevelBreak);
        Assert.Null(Defaults(0.01, EntryMode.Overnight, level: atThePeriod).LevelBreak);
        Assert.Null(Defaults(0.01, EntryMode.ZoneFvg, level: atThePeriod).LevelBreak);
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void Defaults_LevelBreakOnACurrencyPair_AcceptedWithItsOwnHash()
    {
        BotParameters parameters = Defaults(0.0001, symbol: "EURUSD", baseAsset: "EUR");

        Assert.Equal(EntryMode.LevelBreak, parameters.Mode);
        Assert.Equal(12.0, parameters.Execution.MinStopPips);
        Assert.Equal("1f4eaf77", HashOf(parameters));
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0)]
    [InlineData(0.01)]
    public void Defaults_GoldBreakoutFrom0700To1700_HasTheHashE404b7ebOfDeployReadme(double pip)
    {
        // The row "EntryMode=Breakout" of the table in deploy/README.md: faade1ee until spec v0.20, changed by row BS.
        BotParameters parameters = Defaults(pip, EntryMode.Breakout);

        Assert.Equal("e404b7eb", HashOf(parameters));
    }

    // ------------------------------------------------------------------ the start line, the order and recovery with gold's automatic profile

    private static BotParameters GoldFile()
    {
        SymbolProfileResult profile = SymbolProfile.Resolve(Data.Symbol, "XAU", "USD", 0.01, 0.0, 0.0, 0.0, 0.0, 0.0);
        BotParameters reference = Data.Parameters();
        return reference with
        {
            Execution = reference.Execution with { MaxSpreadPips = profile.MaxSpreadPips, MinStopPips = profile.MinStopPips },
            Risk = reference.Risk with { MaxVolumeUnits = profile.MaxVolumeUnits },
            SymbolProfile = profile,
        };
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void StartLine_LevelBreakGoldWithTheAutomaticProfile_NamesTheModeTheProfileAndTheHashOfTheFile()
    {
        BotHarness h = Data.Started(Start, Data.Bars(), GoldFile());

        string start = Assert.Single(h.Journal.Lines("start"));

        Assert.Contains(" hash=6c676875 ", start, StringComparison.Ordinal);
        Assert.EndsWith(
            " mode=LevelBreak profile=Gold pipSize=0.01 maxSpreadPips=40 minStopPips=500 chochMinStopPips=300 maxVolumeUnits=1000 auto=MaxSpreadPips,MinStopPips,ChochMinStopPips,MaxVolumeUnits brake=off",
            start,
            StringComparison.Ordinal);
        Assert.Single(start.Split(' '), part => part.StartsWith("mode=", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Req", "PLT-023")]
    public void GoldFile_TheOrderCarriesTheHashOfTheStartLine_AndARestartKeepsIt()
    {
        BotHarness h = Data.Started(Start, Data.Bars(), GoldFile());

        h.FeedTo(Placement);

        PendingOrderInfo order = Assert.Single(h.Broker.GetPendingOrders());
        Assert.Equal("ZFVG|v1|XAUUSD|LH-20260311", order.Label);
        Assert.Equal("e=2669.85;s=2621.55;t=2765.55;r=579.60;h=6c676875", order.Comment);
        Assert.Equal(12.0, order.VolumeUnits);

        BotCore restarted = h.Start(Placement.AddMinutes(5.0), GoldFile());
        h.FeedTo(Placement.AddHours(1.0));

        Assert.Equal(new[] { order.Id }, restarted.LastReport!.OrdersKept);
        Assert.Empty(restarted.LastReport.Strangers);
        Assert.Equal(1, h.Count(BrokerCall.Place));
        ScenarioAssert.Global(h.Broker);
    }

    // ------------------------------------------------------------------ row BS in the execution layer

    // Gold with the automatic profile at the pip size: bid 2650.00, ask 2650.30, tick 0.01, one ounce a unit. A
    // SessionRange buy at 2660.00 becomes a buy stop at 2660.30 (the spread on the entry), so a signal stop of
    // 2655.30 is 5.00 USD away. ATR(H4) 4.70: the largest stop is 9.40 USD.
    private static PreTradeResult EvaluateGoldRangeBuy(double pip, double signalStop, double minStopPipsByHand = 0.0)
    {
        SymbolProfileResult profile = SymbolProfile.Resolve("XAUUSD", "XAU", "USD", pip, 0.0, 0.0, minStopPipsByHand, 0.0, 0.0);
        var execution = new ExecutionParameters { SessionStartUtc = TimeSpan.Zero, SessionEndUtc = TimeSpan.FromHours(24.0), MaxSpreadPips = profile.MaxSpreadPips, MinStopPips = profile.MinStopPips };
        var symbol = new SymbolInfo("XAUUSD", "XAU", "USD", pip, pip, 1.0, 1.0, 10000.0, 0.30, true, 0.0) { Digits = 2, TickSize = 0.01, Bid = 2650.0, Ask = 2650.30 };
        var broker = new FakeBroker(ExecutionData.Now, ExecutionData.Account(), symbol);
        broker.MarginPerUnit = 10.0;
        var h = new ExecutionHarness(broker, execution: execution);
        var signal = new Signal(RangeId, Side.Buy, 2660.0, signalStop, 2669.4, null, ExecutionData.Now, false, 4.70)
        {
            Kind = SignalKind.SessionRange,
            Level = 2660.0,
            ExpiryUtc = ExecutionData.At(14, 17, 0),
        };
        return h.Filters.Evaluate(signal, new PreTradeContext("XAUUSD", BotState.Running, Array.Empty<Zone>(), false));
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0, 2655.30, 5.00)]
    [InlineData(1.0, 2655.29, 5.01)]
    [InlineData(1.0, 2653.80, 6.50)]
    [InlineData(0.01, 2655.30, 5.00)]
    [InlineData(0.01, 2655.29, 5.01)]
    [InlineData(0.01, 2653.80, 6.50)]
    public void MinStop_GoldAutomatic_AStopOf5UsdOrMoreIsPlaced(double pip, double signalStop, double distance)
    {
        PreTradeResult result = EvaluateGoldRangeBuy(pip, signalStop);

        Assert.True(result.IsAllowed, result.Skip is null ? string.Empty : result.Skip.Reason + ": " + result.Skip.Detail);
        Assert.Equal(EntryOrderType.Stop, result.Order!.EntryType);
        Assert.Equal(2660.30, result.Order.Entry, 9);
        Assert.Equal(signalStop, result.Order.StopLoss, 9);
        Assert.Equal(distance / pip, result.Order.StopPips, 6);
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0, 5.0)]
    [InlineData(0.01, 500.0)]
    public void MinStop_GoldAutomatic_AStopOneTickUnder5Usd_SkippedAsStopTooSmall(double pip, double limitPips)
    {
        PreTradeResult result = EvaluateGoldRangeBuy(pip, 2655.31);

        Assert.False(result.IsAllowed);
        Assert.Equal(SkipReason.StopTooSmall, result.Skip!.Reason);
        Assert.Equal(RangeId, result.Skip.ZoneId);
        Assert.Equal(4.99 / pip, result.Skip.Measured, 6);
        Assert.Equal(limitPips, result.Skip.Limit, 9);
    }

    [Theory]
    [Trait("Req", "PLT-023")]
    [InlineData(1.0, 8.0)]
    [InlineData(0.01, 800.0)]
    public void MinStop_GoldSetByHandTo8Usd_AStopOf650IsStillSkipped(double pip, double byHand)
    {
        // The value of spec v0.14 to v0.20 stays available by hand: 6.50 USD is then below it, as it was.
        PreTradeResult result = EvaluateGoldRangeBuy(pip, 2653.80, byHand);

        Assert.False(result.IsAllowed);
        Assert.Equal(SkipReason.StopTooSmall, result.Skip!.Reason);
        Assert.Equal(byHand, result.Skip.Limit, 9);
    }
}

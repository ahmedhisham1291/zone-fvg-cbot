using System.Reflection;
using Xunit;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-044: the LevelBreak parameters with the defaults of spec 7 and their validation. A refusal
/// names the parameter (the core names are the cBot's). The times are New York times of day in the
/// order of the trading day, which starts at 17:00: 18:15 is 1 h 15 min into it, 12:00 is 19 h and
/// 16:30 is 23 h 30 min.
/// </summary>
public class LevelBreakParametersTests
{
    [Fact]
    [Trait("Req", "SIG-044")]
    public void Defaults_MatchSpecSection7()
    {
        var parameters = new LevelBreakParameters();

        Assert.Equal(20, parameters.LevelLookbackDays);
        Assert.Equal(20, parameters.LevelTrendFastEma);
        Assert.Equal(new TimeSpan(18, 15, 0), parameters.LevelStartNy);
        Assert.Equal(new TimeSpan(12, 0, 0), parameters.LevelLastEntryNy);
        Assert.Equal(new TimeSpan(16, 30, 0), parameters.LevelExitNy);
        Assert.Equal(2.0, parameters.LevelStopAtr);
        Assert.Null(Record.Exception(() => parameters.Validate()));
        Assert.Null(Record.Exception(() => parameters.Validate(50)));
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Properties_AreTheSixLevelParameters()
    {
        string[] actual = typeof(LevelBreakParameters)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        // WP47 (EXE-035): LevelStaleHours is the seventh.
        Assert.Equal(new[] { "LevelExitNy", "LevelLastEntryNy", "LevelLookbackDays", "LevelStaleHours", "LevelStartNy", "LevelStopAtr", "LevelTrendFastEma" }, actual);
    }

    // ------------------------------------------------------------------ LevelLookbackDays

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(1)]
    [InlineData(101)]
    [InlineData(0)]
    [InlineData(-20)]
    public void Validate_LookbackOutside2To100_RefusesLevelLookbackDays(int days)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new LevelBreakParameters { LevelLookbackDays = days }.Validate());

        Assert.Equal("LevelLookbackDays", exception.ParamName);
        Assert.Contains("LevelLookbackDays must be from 2 to 100 but was " + days.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(2)]
    [InlineData(100)]
    [InlineData(21)]
    public void Validate_Lookback2And100_Accepted(int days)
    {
        Assert.Null(Record.Exception(() => new LevelBreakParameters { LevelLookbackDays = days }.Validate(50)));
    }

    // ------------------------------------------------------------------ LevelTrendFastEma

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-5)]
    public void Validate_FastEmaBelow2_RefusedAlsoWithoutBiasEmaPeriod(int period)
    {
        var parameters = new LevelBreakParameters { LevelTrendFastEma = period };

        var alone = Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate());
        var withBias = Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate(50));

        Assert.Equal("LevelTrendFastEma", alone.ParamName);
        Assert.Contains("LevelTrendFastEma must be at least 2 but was ", alone.Message, StringComparison.Ordinal);
        Assert.Equal("LevelTrendFastEma", withBias.ParamName);
        Assert.Contains("LevelTrendFastEma must be at least 2 but was ", withBias.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(50, 50)]
    [InlineData(51, 50)]
    [InlineData(20, 20)]
    [InlineData(20, 3)]
    public void Validate_FastEmaAtOrAboveBiasEmaPeriod_RefusedWhereBothAreKnown(int period, int biasEmaPeriod)
    {
        var parameters = new LevelBreakParameters { LevelTrendFastEma = period };

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate(biasEmaPeriod));

        Assert.Equal("LevelTrendFastEma", exception.ParamName);
        Assert.Contains("LevelTrendFastEma must be below BiasEmaPeriod (" + biasEmaPeriod.ToString(System.Globalization.CultureInfo.InvariantCulture) + ") but was " + period.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".", exception.Message, StringComparison.Ordinal);

        // The stand-alone check, which runs in every mode, does not know BiasEmaPeriod and accepts the value.
        Assert.Null(Record.Exception(() => parameters.Validate()));
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(2, 50)]
    [InlineData(49, 50)]
    [InlineData(2, 3)]
    public void Validate_FastEmaFrom2ToBiasEmaPeriodMinus1_Accepted(int period, int biasEmaPeriod)
    {
        Assert.Null(Record.Exception(() => new LevelBreakParameters { LevelTrendFastEma = period }.Validate(biasEmaPeriod)));
    }

    // ------------------------------------------------------------------ the three times

    public static IEnumerable<object[]> TimesOutOfRange()
    {
        foreach (string name in new[] { "LevelStartNy", "LevelLastEntryNy", "LevelExitNy" })
        {
            yield return new object[] { name, -1L };
            yield return new object[] { name, TimeSpan.FromHours(24.0).Ticks };
            yield return new object[] { name, TimeSpan.FromHours(25.0).Ticks };
        }
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [MemberData(nameof(TimesOutOfRange))]
    public void Validate_TimeOutside0000To2359_RefusedNamingIt(string name, long ticks)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => WithTime(name, TimeSpan.FromTicks(ticks)).Validate());

        Assert.Equal(name, exception.ParamName);
        Assert.Contains(name + " must be a time of day from 00:00 up to but not including 24:00", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData("LevelStartNy", 17, 0)]
    [InlineData("LevelStartNy", 0, 0)]
    [InlineData("LevelStartNy", 11, 59)]
    [InlineData("LevelLastEntryNy", 18, 16)]
    [InlineData("LevelLastEntryNy", 23, 59)]
    [InlineData("LevelLastEntryNy", 16, 29)]
    [InlineData("LevelExitNy", 12, 1)]
    [InlineData("LevelExitNy", 16, 59)]
    public void Validate_TimeInsideTheDayAndInTradingDayOrder_Accepted(string name, int hour, int minute)
    {
        Assert.Null(Record.Exception(() => WithTime(name, new TimeSpan(hour, minute, 0)).Validate()));
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(12, 0)]
    [InlineData(12, 15)]
    [InlineData(16, 45)]
    public void Validate_StartNotBeforeLastEntryInTradingDayOrder_RefusesLevelLastEntryNy(int hour, int minute)
    {
        var parameters = new LevelBreakParameters { LevelStartNy = new TimeSpan(hour, minute, 0) };

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate());

        Assert.Equal("LevelLastEntryNy", exception.ParamName);
        Assert.Contains("LevelLastEntryNy must be after LevelStartNy (", exception.Message, StringComparison.Ordinal);
        Assert.Contains(") in the order of the trading day but was 12:00:00.", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(18, 15)]
    [InlineData(18, 0)]
    [InlineData(17, 0)]
    public void Validate_LastEntryAtOrBeforeStartInTradingDayOrder_RefusesLevelLastEntryNy(int hour, int minute)
    {
        // 17:00 and 18:00 come before 18:15 in the order of the trading day, although they are later hours than 12:00.
        var parameters = new LevelBreakParameters { LevelLastEntryNy = new TimeSpan(hour, minute, 0) };

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate());

        Assert.Equal("LevelLastEntryNy", exception.ParamName);
        Assert.Contains("LevelLastEntryNy must be after LevelStartNy (18:15:00) in the order of the trading day", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(12, 0)]
    [InlineData(11, 0)]
    [InlineData(17, 0)]
    [InlineData(18, 30)]
    [InlineData(23, 59)]
    public void Validate_LastEntryNotBeforeExitInTradingDayOrder_RefusesLevelExitNy(int hour, int minute)
    {
        // 12:00 is 19 hours into the trading day; 17:00, 18:30 and 23:59 come before it in that order.
        var parameters = new LevelBreakParameters { LevelExitNy = new TimeSpan(hour, minute, 0) };

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate());

        Assert.Equal("LevelExitNy", exception.ParamName);
        Assert.Contains("LevelExitNy must be after LevelLastEntryNy (12:00:00) in the order of the trading day", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(16, 30)]
    [InlineData(16, 45)]
    public void Validate_LastEntryAtOrAfterTheExit_RefusesLevelExitNy(int hour, int minute)
    {
        var parameters = new LevelBreakParameters { LevelLastEntryNy = new TimeSpan(hour, minute, 0) };

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Validate());

        Assert.Equal("LevelExitNy", exception.ParamName);
        Assert.Contains("LevelExitNy must be after LevelLastEntryNy (", exception.Message, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ LevelStopAtr

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(10.0001)]
    [InlineData(11.0)]
    public void Validate_StopNotPositiveFiniteOrAbove10_RefusesLevelStopAtr(double value)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new LevelBreakParameters { LevelStopAtr = value }.Validate());

        Assert.Equal("LevelStopAtr", exception.ParamName);
        Assert.Contains("LevelStopAtr must be a finite number greater than zero and at most 10 but was ", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [InlineData(10.0)]
    [InlineData(0.0001)]
    [InlineData(1.5)]
    public void Validate_StopPositiveAndAtMost10_Accepted(double value)
    {
        Assert.Null(Record.Exception(() => new LevelBreakParameters { LevelStopAtr = value }.Validate(50)));
    }

    // ------------------------------------------------------------------ order of the checks, and the tracker

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Validate_SeveralValuesOutOfRange_TheFirstInTheDocumentedOrderIsNamed()
    {
        var all = new LevelBreakParameters { LevelLookbackDays = 1, LevelTrendFastEma = 1, LevelStartNy = TimeSpan.FromHours(24.0), LevelStopAtr = 0.0 };

        Assert.Equal("LevelLookbackDays", Assert.Throws<ArgumentOutOfRangeException>(() => all.Validate()).ParamName);
        Assert.Equal("LevelTrendFastEma", Assert.Throws<ArgumentOutOfRangeException>(() => (all with { LevelLookbackDays = 20 }).Validate()).ParamName);
        Assert.Equal("LevelStartNy", Assert.Throws<ArgumentOutOfRangeException>(() => (all with { LevelLookbackDays = 20, LevelTrendFastEma = 20 }).Validate()).ParamName);
        Assert.Equal("LevelStopAtr", Assert.Throws<ArgumentOutOfRangeException>(() => (all with { LevelLookbackDays = 20, LevelTrendFastEma = 20, LevelStartNy = new TimeSpan(18, 15, 0) }).Validate()).ParamName);

        // With BiasEmaPeriod the stand-alone checks come first, and the rule that needs it last.
        var late = new LevelBreakParameters { LevelTrendFastEma = 60, LevelStopAtr = 0.0 };
        Assert.Equal("LevelStopAtr", Assert.Throws<ArgumentOutOfRangeException>(() => late.Validate(50)).ParamName);
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Tracker_InvalidArguments_RefusedAtConstruction()
    {
        TimeSpan friday = TimeSpan.FromHours(12.0);

        Assert.Throws<ArgumentNullException>(() => new LevelBreakTracker(null!, 2.0, friday));
        Assert.Equal("LevelLookbackDays", Assert.Throws<ArgumentOutOfRangeException>(() => new LevelBreakTracker(new LevelBreakParameters { LevelLookbackDays = 1 }, 2.0, friday)).ParamName);
        foreach (double rewardRisk in new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity })
        {
            Assert.Equal("rewardRisk", Assert.Throws<ArgumentOutOfRangeException>(() => new LevelBreakTracker(new LevelBreakParameters(), rewardRisk, friday)).ParamName);
        }

        foreach (TimeSpan time in new[] { TimeSpan.FromTicks(-1), TimeSpan.FromHours(24.0) })
        {
            Assert.Equal("fridayNoEntryUtc", Assert.Throws<ArgumentOutOfRangeException>(() => new LevelBreakTracker(new LevelBreakParameters(), 2.0, time)).ParamName);
        }

        Assert.Null(Record.Exception(() => new LevelBreakTracker(new LevelBreakParameters(), 2.0, TimeSpan.Zero)));
        Assert.Null(Record.Exception(() => new LevelBreakTracker(new LevelBreakParameters(), 0.0001, new TimeSpan(23, 59, 0))));
    }

    private static LevelBreakParameters WithTime(string name, TimeSpan value)
    {
        var defaults = new LevelBreakParameters();
        return name switch
        {
            "LevelStartNy" => defaults with { LevelStartNy = value },
            "LevelLastEntryNy" => defaults with { LevelLastEntryNy = value },
            _ => defaults with { LevelExitNy = value },
        };
    }
}

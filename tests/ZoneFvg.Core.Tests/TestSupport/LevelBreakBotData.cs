using System.Globalization;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Signals;
using Night = ZoneFvg.Core.Tests.OvernightBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// LevelBreak mode end to end (SIG-044, EXE-034) on the example XAUUSD of
/// <see cref="OvernightBotData"/>: the same symbol, account, H4 and M15 bars. Every value below was
/// worked out by hand from the bars; none is read from the code under test.
/// </summary>
/// <remarks>
/// <para>Rising D1 bars (those of <see cref="OvernightBotData"/>): one bar a day, weekends included,
/// opening at 00:00 UTC from 2025-06-01 to 2026-03-18; close 2650 - 0.05 x (bars after this one),
/// high close + 20, low close - 20. D1 EMA(20) is above D1 EMA(50), so the direction is long, and
/// the highest high of the last 20 closed D1 bars is the high of the last one. At the evaluation
/// of a trading day (18:15 New York on the evening before its date: 23:15 UTC in winter time,
/// 22:15 UTC in summer time from 2026-03-08) the last closed D1 bar is the one that opened two
/// days before the date. In March 2026 its high is 2670 - 0.05 x (20 - day of the trading date):
/// 2669.55 for 11 March.</para>
/// <para>Falling D1 bars: every price p of the rising bars becomes 5300 - p (high and low swap), so
/// the direction is short and the level low is 2630 + 0.05 x (20 - day): 2630.45 for 11 March.
/// The H4 and M15 bars are their own mirror image.</para>
/// <para>ATR(H4) is 24, so the stop is 48 from the entry and the target 96. Buy for 11 March:
/// signal entry 2669.55, stop 2621.55, target 2765.55; the order adds the spread 0.30 to the
/// entry: a buy stop at 2669.85 with 48.30 of risk per ounce. Sell: signal entry 2630.45, stop
/// 2678.45, target 2534.45; the order adds the spread to the stop: 2678.75, again 48.30 per
/// ounce. With 0.6% of 100,000 the volume is 600 / 48.30 = 12.4, so 12 ounces and 579.60 at
/// risk. The order ends at 12:00 New York of the trading date (16:00 UTC in summer time), on a
/// Friday at FridayNoEntryUtc 12:00 UTC; an open position is closed at 16:30 New York (20:30 UTC
/// in summer time).</para>
/// <para>Execution: all day (00:00 to 24:00 UTC), MaxSpreadPips 40 (0.40 USD), MinStopPips 500
/// (5 USD, the gold value of spec v0.21), everything else the default.</para>
/// </remarks>
public static class LevelBreakBotData
{
    public const string Symbol = Night.Symbol;

    /// <summary>Hash of the parameters below in LevelBreak mode, computed with Python's hashlib from the canonical text.</summary>
    public const string Hash = "38e48ae7";

    /// <summary>ATR(H4) of the bars.</summary>
    public const double AtrH4 = 24.0;

    /// <summary>Stop distance of the signal: LevelStopAtr 2.0 x ATR(H4) 24.</summary>
    public const double StopDistance = 48.0;

    /// <summary>Target distance of the signal: RewardRisk 2.0 x the stop distance.</summary>
    public const double TargetDistance = 96.0;

    public const double Spread = 0.30;

    /// <summary>Every price p of the rising bars becomes Mirror - p in the falling bars.</summary>
    public const double Mirror = 5300.0;

    /// <summary>Open time of the last D1 bar of the data.</summary>
    private static readonly DateTime LastD1Open = Night.Utc(2026, 3, 18, 0, 0);

    public static DateTime Utc(int year, int month, int day, int hour, int minute)
    {
        return Night.Utc(year, month, day, hour, minute);
    }

    /// <summary>Close of the evaluation bar: 18:15 New York of the evening before the trading date.</summary>
    public static DateTime Evaluation(DateTime tradingDate)
    {
        return Night.Ny(tradingDate, 18, 15);
    }

    /// <summary>12:00 New York of the trading date: the order's expiry before the Friday rule.</summary>
    public static DateTime LastEntry(DateTime tradingDate)
    {
        return Night.Ny(tradingDate, 12, 0);
    }

    /// <summary>The timed exit: 16:30 New York of the trading date.</summary>
    public static DateTime Exit(DateTime tradingDate)
    {
        return Night.Ny(tradingDate, 16, 30);
    }

    /// <summary>
    /// The level high of the rising bars at the evaluation of the trading day: the high of the D1
    /// bar that opened two days before the date, 2670 - 0.05 x (bars after that bar).
    /// </summary>
    public static double LevelHigh(DateTime tradingDate)
    {
        int barsAfter = (int)(LastD1Open.Date - tradingDate.Date.AddDays(-2.0)).TotalDays;
        return 2670.0 - (0.05 * barsAfter);
    }

    /// <summary>The level low of the falling bars at the evaluation of the trading day: the mirror image of <see cref="LevelHigh"/>.</summary>
    public static double LevelLow(DateTime tradingDate)
    {
        return Mirror - LevelHigh(tradingDate);
    }

    public static string BuyId(DateTime tradingDate)
    {
        return "LH-" + tradingDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
    }

    public static string SellId(DateTime tradingDate)
    {
        return "LL-" + tradingDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
    }

    public static string Label(string id)
    {
        return Night.Label(id);
    }

    public static ExecutionParameters Execution()
    {
        return new ExecutionParameters { SessionStartUtc = TimeSpan.Zero, SessionEndUtc = TimeSpan.FromHours(24.0), MaxSpreadPips = 40.0, MinStopPips = 500.0 };
    }

    /// <summary>
    /// The parameters of a gold instance in LevelBreak mode with the sanity cap off and the given
    /// risk; news off, or on with the given embedded history.
    /// </summary>
    public static BotParameters Parameters(double riskPercent = 0.6, string? news = null)
    {
        BotParameters common = (news is null ? RecoveryData.Parameters(newsEnabled: false) : RecoveryData.Parameters(true, news)) with
        {
            Symbol = Symbol,
            Execution = Execution(),
            LevelBreak = new LevelBreakParameters(),
        };
        return common with { Risk = common.Risk with { RiskPercent = riskPercent, SanityCapEnabled = false } };
    }

    /// <summary>
    /// One of the three gold instances of spec v0.21 (rows BP, BQ and BT) with the account limits
    /// as the cBot defaults have them: daily budget 2% of 100,000, the open-risk cap and the
    /// currency cap off, so that two families' positions can be open together.
    /// </summary>
    public static BotParameters Instance(EntryMode mode, double riskPercent)
    {
        BotParameters parameters = mode == EntryMode.LevelBreak ? Parameters(riskPercent) : Night.Parameters(mode, riskPercent);
        return parameters with { Risk = parameters.Risk with { DailyLossLimitPercent = 2.0, OpenRiskCapEnabled = false, CurrencyCapEnabled = false } };
    }

    public static SignalEngine Engine(LevelBreakParameters? levelBreak = null, SignalParameters? signal = null)
    {
        return SignalEngine.WithLevelBreak(signal ?? new SignalParameters(), levelBreak ?? new LevelBreakParameters(), new ExecutionParameters().FridayNoEntryUtc);
    }

    /// <summary>A harness started at <paramref name="atUtc"/> in LevelBreak mode.</summary>
    public static BotHarness Started(DateTime atUtc, BarSet bars, BotParameters? parameters = null, double spread = Spread)
    {
        BotHarness h = Night.Harness(atUtc, bars, spread);
        h.Start(atUtc, parameters ?? Parameters());
        return h;
    }

    /// <summary>
    /// The bars of the remarks: rising D1 bars, or falling ones with <paramref name="falling"/>, and
    /// a session range on each of <paramref name="rangeDays"/> as <see cref="OvernightBotData.Bars"/> makes it.
    /// </summary>
    public static BarSet Bars(bool falling = false, params DateTime[] rangeDays)
    {
        BarSet rising = Night.Bars(rangeDays);
        if (!falling)
        {
            return rising;
        }

        List<Bar> d1 = rising.D1
            .Select(bar => BarBuilder.One(TimeFrame.D1, bar.OpenTimeUtc, Mirror - bar.Open, Mirror - bar.Low, Mirror - bar.High, Mirror - bar.Close))
            .ToList();
        return new BarSet(d1, rising.H4, rising.M15);
    }
}

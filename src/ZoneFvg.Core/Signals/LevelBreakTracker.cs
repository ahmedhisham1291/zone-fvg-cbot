using System;
using ZoneFvg.Core.Domain;

namespace ZoneFvg.Core.Signals;

/// <summary>
/// The signal logic of the LevelBreak mode (spec section 3.11, SIG-044). It is given closed M15
/// bars one at a time, each with the direction, the level high, the level low and the ATR(H4) of
/// the last closed H4 bar, and gives at most one setup per trading day (the trading day and New
/// York time of spec 3.8, <see cref="NewYorkClock"/>). It keeps only the state of the trading day
/// of the last bar, so the same bars fed again give the same state. It reads no clock, computes no
/// EMA, level or ATR, and knows nothing of spread, news or orders.
/// </summary>
public sealed class LevelBreakTracker
{
    private readonly LevelBreakParameters _parameters;
    private readonly double _rewardRisk;
    private readonly TimeSpan _fridayNoEntryUtc;

    // Open time of the last bar received; bars must arrive in strictly increasing open time.
    private DateTime? _lastOpenUtc;

    // The trading day of the last bar, null until the first bar.
    private DateTime? _tradingDate;

    // True once the trading day's evaluation bar (the first bar closing at or after LevelStartNy) was received.
    private bool _evaluated;

    /// <summary>Creates a tracker with no trading day (SIG-044).</summary>
    /// <param name="parameters">The LevelBreak parameters. They are validated first.</param>
    /// <param name="rewardRisk">Target distance in multiples of the stop distance (SIG-044). Must be finite and greater than zero.</param>
    /// <param name="fridayNoEntryUtc">UTC time of day after which no entry is made on a Friday; it caps an expiry that falls on a Friday (SIG-044). From 00:00 up to but not including 24:00.</param>
    /// <exception cref="ArgumentNullException">The parameters are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A parameter, the reward-to-risk ratio or the Friday time is out of range.</exception>
    public LevelBreakTracker(LevelBreakParameters parameters, double rewardRisk, TimeSpan fridayNoEntryUtc)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        parameters.Validate();
        if (!double.IsFinite(rewardRisk) || rewardRisk <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(rewardRisk), "rewardRisk must be a finite number greater than zero but was " + Invariant.Text(rewardRisk) + ".");
        }

        if (fridayNoEntryUtc < TimeSpan.Zero || fridayNoEntryUtc >= TimeSpan.FromHours(24.0))
        {
            throw new ArgumentOutOfRangeException(nameof(fridayNoEntryUtc), "fridayNoEntryUtc must be a time of day from 00:00 up to but not including 24:00 but was " + Invariant.Text(fridayNoEntryUtc) + ".");
        }

        _parameters = parameters;
        _rewardRisk = rewardRisk;
        _fridayNoEntryUtc = fridayNoEntryUtc;
    }

    /// <summary>The date that names the trading day of the last bar received (SIG-030), or null before the first bar.</summary>
    public DateTime? TradingDate => _tradingDate;

    /// <summary>The setup of the trading day of the last bar received (SIG-044), or null when it has none (yet).</summary>
    public LevelBreakSetup? Setup { get; private set; }

    /// <summary>
    /// True when the last bar received was the evaluation bar of its trading day and gave no setup
    /// because the D1 series was behind (SIG-046); false after every other bar.
    /// </summary>
    public bool LastBarBehind { get; private set; }

    /// <summary>
    /// A closed M15 bar with an up-to-date D1 series (SIG-044): the same as
    /// <see cref="OnM15Closed(Bar, Bias, double?, double?, double?, bool)"/> with d1Behind false.
    /// </summary>
    /// <param name="bar">The closed M15 bar. It must open after the last bar received.</param>
    /// <param name="direction">The direction from the two D1 EMAs of the last closed D1 bar: Long, Short, or Neutral for none.</param>
    /// <param name="levelHigh">The highest high of the last LevelLookbackDays closed D1 bars, or null when fewer exist.</param>
    /// <param name="levelLow">The lowest low of the last LevelLookbackDays closed D1 bars, or null when fewer exist.</param>
    /// <param name="atrH4">ATR(H4) of the last closed H4 bar, or null when there is none.</param>
    /// <returns>The setup, or null.</returns>
    /// <exception cref="ArgumentNullException">The bar is null.</exception>
    /// <exception cref="InvalidOperationException">The bar does not open after the last bar received; nothing is changed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A time of the bar's trading day is outside the range of <see cref="DateTime"/>; nothing is changed.</exception>
    public LevelBreakSetup? OnM15Closed(Bar bar, Bias direction, double? levelHigh, double? levelLow, double? atrH4)
    {
        return OnM15Closed(bar, direction, levelHigh, levelLow, atrH4, false);
    }

    /// <summary>
    /// A closed M15 bar (SIG-044, SIG-046). The bar belongs to the trading day of its open time; the first
    /// bar of a new trading day forgets the old day. The first bar of the trading day whose close
    /// time is at or after LevelStartNy is the evaluation bar, and the day gives no further setup
    /// whatever it returns: a setup when its close time is before LevelLastEntryNy, the trading day
    /// does not end on a Saturday or a Sunday, the direction is Long or Short, the traded level
    /// (the level high for Long, the level low for Short) and the ATR(H4) are positive finite
    /// numbers and so are the levels of the order; otherwise null. Every other bar returns null.
    /// SIG-046: an evaluation bar whose close time is before LevelLastEntryNy on a trading day that
    /// does not end on a Saturday or a Sunday gives no setup when <paramref name="d1Behind"/> is
    /// true, and <see cref="LastBarBehind"/> then says so.
    /// </summary>
    /// <param name="bar">The closed M15 bar. It must open after the last bar received.</param>
    /// <param name="direction">The direction from the two D1 EMAs of the last closed D1 bar: Long, Short, or Neutral for none.</param>
    /// <param name="levelHigh">The highest high of the last LevelLookbackDays closed D1 bars, or null when fewer exist.</param>
    /// <param name="levelLow">The lowest low of the last LevelLookbackDays closed D1 bars, or null when fewer exist.</param>
    /// <param name="atrH4">ATR(H4) of the last closed H4 bar, or null when there is none.</param>
    /// <param name="d1Behind">True when the D1 series is behind at this bar (<see cref="LevelBreakD1Behind.Find"/>).</param>
    /// <returns>The setup, or null.</returns>
    /// <exception cref="ArgumentNullException">The bar is null.</exception>
    /// <exception cref="InvalidOperationException">The bar does not open after the last bar received; nothing is changed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A time of the bar's trading day is outside the range of <see cref="DateTime"/>; nothing is changed.</exception>
    public LevelBreakSetup? OnM15Closed(Bar bar, Bias direction, double? levelHigh, double? levelLow, double? atrH4, bool d1Behind)
    {
        ArgumentNullException.ThrowIfNull(bar);
        if (_lastOpenUtc.HasValue && bar.OpenTimeUtc <= _lastOpenUtc.Value)
        {
            throw new InvalidOperationException("An M15 bar opening at " + Invariant.Minute(bar.OpenTimeUtc) + " does not open after the last bar of " + Invariant.Minute(_lastOpenUtc.Value) + ".");
        }

        // Everything that can throw is computed before the state changes.
        DateTime closeUtc = BarIntakeOrder.CloseTimeUtc(TimeFrame.M15, bar);
        DateTime tradingDate = NewYorkClock.TradingDate(bar.OpenTimeUtc);
        DateTime startUtc = NewYorkClock.UtcInTradingDay(tradingDate, _parameters.LevelStartNy);
        DateTime lastEntryUtc = NewYorkClock.UtcInTradingDay(tradingDate, _parameters.LevelLastEntryNy);
        if (_tradingDate != tradingDate)
        {
            _tradingDate = tradingDate;
            _evaluated = false;
            Setup = null;
        }

        _lastOpenUtc = bar.OpenTimeUtc;
        LastBarBehind = false;
        if (_evaluated || closeUtc < startUtc)
        {
            return null;
        }

        _evaluated = true;
        bool weekend = tradingDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        if (closeUtc >= lastEntryUtc || weekend)
        {
            return null;
        }

        // SIG-046 (spec 3.11, row CJ): the levels of an older day are not traded.
        if (d1Behind)
        {
            LastBarBehind = true;
            return null;
        }

        if ((direction != Bias.Long && direction != Bias.Short) || !IsPositiveFinite(atrH4))
        {
            return null;
        }

        double? level = direction == Bias.Long ? levelHigh : levelLow;
        if (!IsPositiveFinite(level))
        {
            return null;
        }

        Setup = Levels(tradingDate, closeUtc, lastEntryUtc, direction == Bias.Long ? Side.Buy : Side.Sell, level.GetValueOrDefault(), atrH4.GetValueOrDefault());
        return Setup;
    }

    private LevelBreakSetup? Levels(DateTime tradingDate, DateTime closeUtc, DateTime lastEntryUtc, Side side, double entry, double atrH4)
    {
        double stop;
        double target;
        if (side == Side.Buy)
        {
            stop = entry - (_parameters.LevelStopAtr * atrH4);
            target = entry + (_rewardRisk * (entry - stop));
        }
        else
        {
            stop = entry + (_parameters.LevelStopAtr * atrH4);
            target = entry - (_rewardRisk * (stop - entry));
        }

        if (!IsPositiveFinite(stop) || !IsPositiveFinite(target))
        {
            return null;
        }

        // SIG-044: when the expiry instant falls on a Friday (UTC date), it is not later than FridayNoEntryUtc of that date.
        DateTime expiryUtc = lastEntryUtc;
        if (expiryUtc.DayOfWeek == DayOfWeek.Friday)
        {
            DateTime fridayCapUtc = expiryUtc.Date + _fridayNoEntryUtc;
            if (fridayCapUtc < expiryUtc)
            {
                expiryUtc = fridayCapUtc;
            }
        }

        return new LevelBreakSetup(LevelBreakId.For(side, tradingDate), side, entry, stop, target, expiryUtc, closeUtc, tradingDate);
    }

    private static bool IsPositiveFinite(double? value)
    {
        return value.HasValue && double.IsFinite(value.Value) && value.Value > 0.0;
    }
}

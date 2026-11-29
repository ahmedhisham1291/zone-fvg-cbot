using System;
using ZoneFvg.Core.Domain;

namespace ZoneFvg.Core.Signals;

/// <summary>
/// The setup of a trading day in the LevelBreak mode (spec section 3.11, SIG-044). Data only. The
/// levels are those of the signal, before the spread: the execution layer adds the spread to a
/// buy's entry and to a sell's stop at placement (EXE-034).
/// </summary>
/// <param name="Id">Setup id, <c>LH-yyyyMMdd</c> for a buy and <c>LL-yyyyMMdd</c> for a sell, from the date that names the trading day (SIG-044).</param>
/// <param name="Side">Buy with a long direction, Sell with a short direction (SIG-044).</param>
/// <param name="Entry">Stop-entry level: the level high for a buy, the level low for a sell (SIG-044).</param>
/// <param name="Stop">Stop loss: entry - LevelStopAtr x ATR(H4) for a buy, entry + LevelStopAtr x ATR(H4) for a sell (SIG-044).</param>
/// <param name="Target">Take profit: entry + RewardRisk x stop distance for a buy, entry - RewardRisk x stop distance for a sell (SIG-044).</param>
/// <param name="ExpiryUtc">Order expiry: the UTC instant of LevelLastEntryNy of the trading day; when that instant falls on a Friday, not later than FridayNoEntryUtc of that date (SIG-044).</param>
/// <param name="EvaluationCloseUtc">Close time of the evaluation bar.</param>
/// <param name="TradingDate">The date that names the trading day (SIG-030), at 00:00.</param>
public sealed record LevelBreakSetup(
    string Id,
    Side Side,
    double Entry,
    double Stop,
    double Target,
    DateTime ExpiryUtc,
    DateTime EvaluationCloseUtc,
    DateTime TradingDate);

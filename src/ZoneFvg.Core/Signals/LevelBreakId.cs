using System;
using System.Globalization;
using ZoneFvg.Core.Domain;

namespace ZoneFvg.Core.Signals;

/// <summary>
/// The id of a LevelBreak setup (SIG-044, spec 3.11): <c>LH-yyyyMMdd</c> for a buy at the level
/// high and <c>LL-yyyyMMdd</c> for a sell at the level low, from the date that names the trading
/// day. The timed exit (EXE-034) finds the trading day of a position with it, and the instances of
/// one symbol tell their trades apart by it (row BP).
/// </summary>
public static class LevelBreakId
{
    /// <summary>Prefix of the id of a buy setup at the level high (SIG-044).</summary>
    public const string BuyPrefix = "LH-";

    /// <summary>Prefix of the id of a sell setup at the level low (SIG-044).</summary>
    public const string SellPrefix = "LL-";

    private const string DateFormat = "yyyyMMdd";

    /// <summary>The id of the setup of a side in the trading day named by <paramref name="tradingDate"/> (SIG-044).</summary>
    /// <param name="side">Buy for a setup at the level high, Sell for one at the level low.</param>
    /// <param name="tradingDate">The date that names the trading day; its time of day is ignored.</param>
    /// <returns><c>LH-yyyyMMdd</c> for a buy, <c>LL-yyyyMMdd</c> for a sell, in the invariant format.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The side is not Buy or Sell.</exception>
    public static string For(Side side, DateTime tradingDate)
    {
        if (side != Side.Buy && side != Side.Sell)
        {
            throw new ArgumentOutOfRangeException(nameof(side), "The side must be Buy or Sell.");
        }

        return (side == Side.Buy ? BuyPrefix : SellPrefix) + tradingDate.ToString(DateFormat, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reads the trading date from a LevelBreak id (SIG-044, EXE-034). The id must be exactly a
    /// prefix <see cref="BuyPrefix"/> or <see cref="SellPrefix"/> followed by eight digits that form
    /// a valid date in the invariant format <c>yyyyMMdd</c>, from year 2 to year 9998 so that the
    /// instants of that trading day exist. Every other text, the ids of the other modes included,
    /// gives false.
    /// </summary>
    /// <param name="id">The id, for example the zone id of a label; null gives false.</param>
    /// <param name="tradingDate">The date that names the trading day, at 00:00 with kind Unspecified; the smallest date when the result is false.</param>
    /// <returns>True when the id is a LevelBreak id.</returns>
    public static bool TryTradingDate(string? id, out DateTime tradingDate)
    {
        tradingDate = DateTime.MinValue;
        if (id is null || id.Length != BuyPrefix.Length + DateFormat.Length)
        {
            return false;
        }

        bool prefixed = id.StartsWith(BuyPrefix, StringComparison.Ordinal) || id.StartsWith(SellPrefix, StringComparison.Ordinal);
        string digits = id.Substring(BuyPrefix.Length);
        if (!prefixed || !IsDigits(digits))
        {
            return false;
        }

        if (!DateTime.TryParseExact(digits, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date) || date.Year < 2 || date.Year > 9998)
        {
            return false;
        }

        tradingDate = date;
        return true;
    }

    private static bool IsDigits(string text)
    {
        foreach (char c in text)
        {
            if (c < '0' || c > '9')
            {
                return false;
            }
        }

        return true;
    }
}

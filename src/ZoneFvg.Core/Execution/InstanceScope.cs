using System;
using System.Collections.Generic;
using System.Globalization;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Risk;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Execution;

/// <summary>
/// The three families into which the bot trades of one symbol fall by the signal id in their label
/// (EXE-034 (c), spec v0.21 row BP). An instance owns exactly one family.
/// </summary>
public enum TradeFamily
{
    /// <summary>
    /// Every bot trade that is of neither other family: zone ids, breakout ids (<c>BH-</c>,
    /// <c>BL-</c>), session range ids (<c>RH-</c>, <c>RL-</c>) and a label that cannot be read. The
    /// family of an instance in ZoneFvg, Breakout or SessionRange mode. The value of an unset family.
    /// </summary>
    Other = 0,

    /// <summary>Trades whose label carries an Overnight id (<c>ON-</c>, <see cref="OvernightId"/>). The family of an Overnight instance.</summary>
    Overnight = 1,

    /// <summary>Trades whose label carries a LevelBreak id (<c>LH-</c> or <c>LL-</c>, <see cref="LevelBreakId"/>). The family of a LevelBreak instance.</summary>
    LevelBreak = 2,
}

/// <summary>
/// Which bot orders and positions of its symbol an instance acts on when it cancels, closes,
/// modifies, time-exits or recovers, and which it counts for its one trade slot (EXE-034 (c) and
/// (d), spec v0.21 row BP; it replaces the two-way rule of EXE-033, row BA): the trades of its own
/// family (<see cref="TradeFamily"/>). So a SessionRange, an Overnight and a LevelBreak instance on
/// XAUUSD never touch each other's order or position, and nothing changes for an instance whose
/// symbol holds trades of its own family only. Reads only the label.
/// </summary>
public static class InstanceScope
{
    /// <summary>
    /// The family of a bot trade by the id in its label (EXE-034 (c)): LevelBreak for a LevelBreak
    /// id, Overnight for an Overnight id, otherwise Other. A label that cannot be read counts as
    /// Other.
    /// </summary>
    /// <param name="label">The label of the order or position.</param>
    /// <returns>The family.</returns>
    public static TradeFamily FamilyOf(string? label)
    {
        if (!OrderLabel.TryParse(label, out string _, out string id))
        {
            return TradeFamily.Other;
        }

        if (LevelBreakId.TryTradingDate(id, out _))
        {
            return TradeFamily.LevelBreak;
        }

        return OvernightId.TryTradingDate(id, out _) ? TradeFamily.Overnight : TradeFamily.Other;
    }

    /// <summary>
    /// The family an instance owns by its entry mode (EXE-034 (c)): LevelBreak with LevelBreak
    /// parameters, Overnight with Overnight parameters, otherwise Other (ZoneFvg with either entry
    /// model, Breakout and SessionRange).
    /// </summary>
    /// <param name="overnight">The Overnight parameters of the instance, or null outside Overnight mode.</param>
    /// <param name="levelBreak">The LevelBreak parameters of the instance, or null outside LevelBreak mode.</param>
    /// <returns>The family of the instance.</returns>
    public static TradeFamily FamilyOf(OvernightParameters? overnight, LevelBreakParameters? levelBreak)
    {
        if (levelBreak is not null)
        {
            return TradeFamily.LevelBreak;
        }

        return overnight is not null ? TradeFamily.Overnight : TradeFamily.Other;
    }

    /// <summary>
    /// True when an instance of the given family owns the bot trade with this label (EXE-034 (c)):
    /// the label's family (<see cref="FamilyOf(string)"/>) is the instance's.
    /// </summary>
    /// <param name="family">The family of the instance.</param>
    /// <param name="label">The label of the order or position.</param>
    /// <returns>True when the instance may act on the trade.</returns>
    public static bool Owns(TradeFamily family, string? label)
    {
        return FamilyOf(label) == family;
    }

    /// <summary>
    /// The labels of the family among the bot trades of a risk snapshot (RSK-022): every label of
    /// its positions, its pending orders and its history that is a bot label and that an instance
    /// of the family owns, compared ordinally. The risk engine counts "entries per symbol per day"
    /// over them (<see cref="PlannedTrade.FamilyLabels"/>); an empty set means that the snapshot
    /// holds no trade of the family.
    /// </summary>
    /// <param name="family">The family of the instance.</param>
    /// <param name="snapshot">The snapshot that is passed to the risk engine with the set.</param>
    /// <returns>The labels, as a set with ordinal comparison.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
    public static IReadOnlySet<string> LabelsOf(TradeFamily family, RiskSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var labels = new SortedSet<string>(StringComparer.Ordinal);
        foreach (PositionInfo position in snapshot.Positions)
        {
            Add(labels, family, position.Label);
        }

        foreach (PendingOrderInfo order in snapshot.PendingOrders)
        {
            Add(labels, family, order.Label);
        }

        foreach (ClosedTradeInfo trade in snapshot.History)
        {
            Add(labels, family, trade.Label);
        }

        return labels;
    }

    /// <summary>
    /// The family when it is one of the three defined values (EXE-034 (c)). Any other value is
    /// refused, because an instance of an unknown family would own no trade at all: it would never
    /// see its own order or position (fail closed).
    /// </summary>
    /// <param name="family">The family to check.</param>
    /// <param name="name">The name of the caller's parameter, for the exception.</param>
    /// <returns>The family.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The family is not Other, Overnight or LevelBreak.</exception>
    internal static TradeFamily Defined(TradeFamily family, string name)
    {
        if (family != TradeFamily.Other && family != TradeFamily.Overnight && family != TradeFamily.LevelBreak)
        {
            throw new ArgumentOutOfRangeException(name, "The trade family must be Other, Overnight or LevelBreak (EXE-034) but was " + ((int)family).ToString(CultureInfo.InvariantCulture) + ".");
        }

        return family;
    }

    private static void Add(SortedSet<string> labels, TradeFamily family, string label)
    {
        if (RiskEngine.IsBotLabel(label) && Owns(family, label))
        {
            labels.Add(label);
        }
    }
}

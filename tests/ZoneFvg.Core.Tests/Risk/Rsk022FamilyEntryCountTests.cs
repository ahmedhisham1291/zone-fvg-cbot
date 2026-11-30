using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.Risk;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// RSK-022 (spec 4.3, row BR): "entries per symbol per CE(S)T day" counts, besides the new trade,
/// only the positions entered today and the pending orders created today whose full label is one
/// of <see cref="PlannedTrade.FamilyLabels"/>; "entries per account per day" counts every bot
/// trade; without a family (null) the symbol count is over every bot trade of the symbol, as
/// before.
/// </summary>
/// <remarks>
/// The current day began 2026-01-13 23:00 UTC (<see cref="RiskData.DayStart"/>); now is
/// 2026-01-14 10:00 UTC. The symbol is the example XAUUSD of <see cref="OvernightBotData"/>. Every
/// trade here is one ounce and every closed trade has a net result of 0, so the daily budget, and
/// the caps, which are off in these parameters, never refuse.
/// </remarks>
public class Rsk022FamilyEntryCountTests
{
    private const string Gold = "XAUUSD";

    private static readonly DateTime Today = RiskData.Now.AddHours(-3.0);

    private static readonly RiskEngine Engine = new(RiskData.Parameters with { OpenRiskCapEnabled = false, CurrencyCapEnabled = false });

    private static string Label(string id, string symbol = Gold)
    {
        return "ZFVG|v1|" + symbol + "|" + id;
    }

    private static ClosedTradeInfo Closed(long positionId, string id, DateTime? entryUtc = null, string symbol = Gold, double closedHoursAgo = 2.0)
    {
        return RiskData.Closed(positionId, symbol, entryUtc ?? Today, RiskData.Now.AddHours(-closedHoursAgo), 0.0, 100000.0, Label(id, symbol));
    }

    private static PositionInfo Open(long id, string signalId, DateTime? openUtc = null)
    {
        return RiskData.Position(id, Gold, Side.Buy, 1.0, 2650.39, 2610.39, openUtc ?? Today, Label(signalId));
    }

    private static PendingOrderInfo Pending(long id, string signalId, DateTime? createdUtc = null)
    {
        return RiskData.Order(id, Gold, Side.Buy, 1.0, 2669.85, 2621.55, createdUtc ?? Today, Label(signalId));
    }

    private static RiskSnapshot Snapshot(IEnumerable<ClosedTradeInfo>? history = null, IEnumerable<PositionInfo>? positions = null, IEnumerable<PendingOrderInfo>? orders = null)
    {
        return RiskData.Snapshot(RiskData.Account(100000.0), positions, orders, history, RiskData.AllSymbols.Append(OvernightBotData.Gold()));
    }

    private static PlannedTrade NewTrade(IReadOnlySet<string>? familyLabels)
    {
        return new PlannedTrade(Gold, Side.Buy, 2669.85, 2621.55, 1.0, 0.0) { FamilyLabels = familyLabels };
    }

    private static SortedSet<string> Family(params string[] labels)
    {
        return new SortedSet<string>(labels, StringComparer.Ordinal);
    }

    // ------------------------------------------------------------------ the symbol count by family

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_AnOvernightAndASessionRangeEntryToday_TheFirstLevelBreakEntryIsAllowed()
    {
        RiskSnapshot snapshot = Snapshot(new[] { Closed(1, "ON-20260114"), Closed(2, "RH-20260114") });

        // The LevelBreak instance has no trade of its family in the snapshot: an empty set.
        RiskCheckResult family = Engine.CheckNewTrade(snapshot, NewTrade(Family()));
        RiskCheckResult none = Engine.CheckNewTrade(snapshot, NewTrade(null));

        Assert.True(family.IsAllowed);

        // Without a family the two entries of the other instances count, as before: the new one would be the third.
        Assert.Equal(RiskReason.SymbolEntryLimitReached, none.Reason);
        Assert.Equal(3.0, none.Measured);
        Assert.Equal(2.0, none.Limit);
        Assert.Equal(Gold, none.Detail);
    }

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_OneLevelBreakEntryToday_TheSecondIsAllowed_WhateverTheOtherFamiliesDid()
    {
        RiskSnapshot snapshot = Snapshot(new[] { Closed(1, "ON-20260114"), Closed(2, "RH-20260114"), Closed(3, "LH-20260114") });

        Assert.True(Engine.CheckNewTrade(snapshot, NewTrade(Family(Label("LH-20260114")))).IsAllowed);
    }

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_TwoLevelBreakEntriesToday_TheThirdIsRefusedAsSymbolEntryLimitReached()
    {
        // A LevelBreak position closed today and a LevelBreak order created today; the new one would be the third.
        RiskSnapshot snapshot = Snapshot(new[] { Closed(3, "LH-20260114") }, orders: new[] { Pending(20, "LH-20260115") });

        RiskCheckResult result = Engine.CheckNewTrade(snapshot, NewTrade(Family(Label("LH-20260114"), Label("LH-20260115"))));

        Assert.False(result.IsAllowed);
        Assert.Equal(RiskReason.SymbolEntryLimitReached, result.Reason);
        Assert.Equal(3.0, result.Measured);
        Assert.Equal(2.0, result.Limit);
        Assert.Equal(Gold, result.Detail);
    }

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_TwoEntriesOfEachOtherFamilyToday_DoNotCountForTheLevelBreakInstance()
    {
        // Four entries of the two other families and one LevelBreak entry: 5 on the account, 1 of the family.
        ClosedTradeInfo[] history = { Closed(1, "ON-20260114"), Closed(2, "ON-20260115"), Closed(3, "RH-20260114"), Closed(4, "BH-20260114-0000"), Closed(5, "LL-20260114") };
        RiskSnapshot snapshot = Snapshot(history);

        Assert.True(Engine.CheckNewTrade(snapshot, NewTrade(Family(Label("LL-20260114")))).IsAllowed);

        // The Overnight instance has two entries of its own today, so its third is refused; so has the instance of the third family.
        Assert.Equal(RiskReason.SymbolEntryLimitReached, Engine.CheckNewTrade(snapshot, NewTrade(Family(Label("ON-20260114"), Label("ON-20260115")))).Reason);
        Assert.Equal(RiskReason.SymbolEntryLimitReached, Engine.CheckNewTrade(snapshot, NewTrade(Family(Label("RH-20260114"), Label("BH-20260114-0000")))).Reason);
    }

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_PartialClosesAndTheRemainingPosition_CountAsOneEntryOfTheFamily()
    {
        // Position 7 was partly closed twice and is still open: one LevelBreak entry. The new trade is the second.
        ClosedTradeInfo part1 = Closed(7, "LH-20260114", closedHoursAgo: 2.0);
        ClosedTradeInfo part2 = Closed(7, "LH-20260114", closedHoursAgo: 1.5);
        RiskSnapshot snapshot = Snapshot(new[] { part1, part2 }, new[] { Open(7, "LH-20260114") });
        SortedSet<string> family = Family(Label("LH-20260114"));

        Assert.True(Engine.CheckNewTrade(snapshot, NewTrade(family)).IsAllowed);

        // With one more LevelBreak order created today the new trade would be the third.
        RiskSnapshot withOrder = Snapshot(new[] { part1, part2 }, new[] { Open(7, "LH-20260114") }, new[] { Pending(21, "LH-20260115") });
        family.Add(Label("LH-20260115"));
        RiskCheckResult result = Engine.CheckNewTrade(withOrder, NewTrade(family));

        Assert.Equal(RiskReason.SymbolEntryLimitReached, result.Reason);
        Assert.Equal(3.0, result.Measured);
    }

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_APendingOrderCreatedTodayCounts_OneCreatedBeforeTheDayStartDoesNot()
    {
        DateTime yesterday = RiskData.DayStart.AddSeconds(-1.0);
        SortedSet<string> family = Family(Label("LH-20260113"), Label("LH-20260114"), Label("LH-20260115"));

        // An order and a position of the family from before the day start, and one order created exactly at it.
        RiskSnapshot old = Snapshot(positions: new[] { Open(8, "LH-20260113", yesterday) }, orders: new[] { Pending(22, "LH-20260114", yesterday), Pending(23, "LH-20260115", RiskData.DayStart) });
        Assert.True(Engine.CheckNewTrade(old, NewTrade(family)).IsAllowed);

        // Two orders of the family created today.
        RiskSnapshot today = Snapshot(orders: new[] { Pending(22, "LH-20260114", RiskData.DayStart), Pending(23, "LH-20260115") });
        Assert.Equal(RiskReason.SymbolEntryLimitReached, Engine.CheckNewTrade(today, NewTrade(family)).Reason);
    }

    // ------------------------------------------------------------------ membership

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_MembershipIsOrdinalEqualityOnTheFullLabel()
    {
        RiskSnapshot snapshot = Snapshot(new[] { Closed(3, "LH-20260114") }, orders: new[] { Pending(20, "LH-20260115") });

        // A set that ignores case holds the two labels in lower case: the engine compares ordinally, so neither entry counts.
        var lower = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Label("LH-20260114").ToLowerInvariant(), Label("LH-20260115").ToLowerInvariant() };
        bool setIgnoresCase = lower.Contains(Label("LH-20260114"));
        Assert.True(setIgnoresCase);
        Assert.True(Engine.CheckNewTrade(snapshot, NewTrade(lower)).IsAllowed);

        // The ids alone, or the labels of another symbol, are not the labels of these trades.
        Assert.True(Engine.CheckNewTrade(snapshot, NewTrade(Family("LH-20260114", "LH-20260115"))).IsAllowed);
        Assert.True(Engine.CheckNewTrade(snapshot, NewTrade(Family(Label("LH-20260114", "EURUSD"), Label("LH-20260115", "EURUSD")))).IsAllowed);

        // The full labels count.
        Assert.Equal(RiskReason.SymbolEntryLimitReached, Engine.CheckNewTrade(snapshot, NewTrade(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Label("LH-20260114"), Label("LH-20260115") })).Reason);
    }

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_AFamilyLabelOnAnotherSymbol_DoesNotCountForTheSymbolOfTheNewTrade()
    {
        // Two LevelBreak entries today on EURUSD, none on XAUUSD.
        ClosedTradeInfo[] history = { Closed(1, "LH-20260114", symbol: "EURUSD"), Closed(2, "LH-20260115", symbol: "EURUSD") };
        RiskSnapshot snapshot = Snapshot(history);

        Assert.True(Engine.CheckNewTrade(snapshot, NewTrade(Family(Label("LH-20260114", "EURUSD"), Label("LH-20260115", "EURUSD")))).IsAllowed);
    }

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_AManualTradeWhoseLabelIsInTheSet_DoesNotCount()
    {
        ClosedTradeInfo manual = RiskData.Closed(1, Gold, Today, RiskData.Now.AddHours(-2.0), 0.0, 100000.0, "manual");
        PendingOrderInfo manualOrder = RiskData.Order(20, Gold, Side.Buy, 1.0, 2669.85, 2621.55, Today, "manual");
        RiskSnapshot snapshot = Snapshot(new[] { manual, Closed(3, "LH-20260114") }, orders: new[] { manualOrder });

        Assert.True(Engine.CheckNewTrade(snapshot, NewTrade(Family("manual", Label("LH-20260114")))).IsAllowed);
    }

    // ------------------------------------------------------------------ the account count

    [Theory]
    [Trait("Req", "RSK-022")]
    [InlineData(true)]
    [InlineData(false)]
    public void CheckNewTrade_SeventhEntryOfTheDayOnTheAccount_RefusedWhateverTheFamilies(bool withFamily)
    {
        // Six entries today: two of each family on gold would already refuse without a family, so they are spread over
        // the symbols: XAUUSD one of each family, EURUSD two, GBPUSD one. The new LevelBreak trade is the second of
        // its family on gold and the seventh on the account.
        ClosedTradeInfo[] history =
        {
            Closed(1, "ON-20260114"), Closed(2, "LH-20260114"),
            Closed(4, "D-20260113-0800", symbol: "EURUSD"), Closed(5, "D-20260113-1200", symbol: "EURUSD"), Closed(6, "BH-20260114-0000", symbol: "GBPUSD"),
        };
        RiskSnapshot six = Snapshot(history, orders: new[] { Pending(20, "RH-20260114") });
        RiskSnapshot five = Snapshot(history);
        IReadOnlySet<string>? family = withFamily ? Family(Label("LH-20260114")) : null;

        RiskCheckResult result = Engine.CheckNewTrade(six, NewTrade(family));

        if (withFamily)
        {
            Assert.Equal(RiskReason.AccountEntryLimitReached, result.Reason);
            Assert.Equal(7.0, result.Measured);
            Assert.Equal(6.0, result.Limit);
            Assert.True(Engine.CheckNewTrade(five, NewTrade(family)).IsAllowed);
        }
        else
        {
            // Without a family the symbol count is checked first and already refuses: three gold entries today plus the new one.
            Assert.Equal(RiskReason.SymbolEntryLimitReached, result.Reason);
            Assert.Equal(4.0, result.Measured);
        }
    }

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_SevenEntriesOnTheAccount_AnEmptyFamilyDoesNotLoosenTheAccountCount()
    {
        ClosedTradeInfo[] history =
        {
            Closed(1, "D-20260113-0800", symbol: "EURUSD"), Closed(2, "D-20260113-1200", symbol: "EURUSD"),
            Closed(3, "D-20260113-0800", symbol: "GBPUSD"), Closed(4, "D-20260113-1200", symbol: "GBPUSD"),
            Closed(5, "D-20260113-0800", symbol: "AUDUSD"), Closed(6, "ON-20260114"),
        };

        RiskCheckResult result = Engine.CheckNewTrade(Snapshot(history), NewTrade(Family()));

        Assert.Equal(RiskReason.AccountEntryLimitReached, result.Reason);
        Assert.Equal(7.0, result.Measured);
        Assert.Equal(6.0, result.Limit);
    }

    // ------------------------------------------------------------------ no family: as before

    [Fact]
    [Trait("Req", "RSK-022")]
    public void CheckNewTrade_NoFamily_TheDefault_CountsEveryBotTradeOfTheSymbolAsBefore()
    {
        var plain = new PlannedTrade(Gold, Side.Buy, 2669.85, 2621.55, 1.0, 0.0);
        Assert.Null(plain.FamilyLabels);

        // One entry today: the second is allowed. Two entries of two families: the third is refused. The cases of RSK-010.
        RiskSnapshot one = Snapshot(new[] { Closed(1, "ON-20260114") });
        RiskSnapshot two = Snapshot(new[] { Closed(1, "ON-20260114") }, orders: new[] { Pending(20, "LH-20260114") });
        RiskSnapshot twoOpen = Snapshot(new[] { Closed(1, "RH-20260114") }, new[] { Open(9, "LH-20260114") });

        Assert.True(Engine.CheckNewTrade(one, plain).IsAllowed);
        foreach (RiskSnapshot snapshot in new[] { two, twoOpen })
        {
            RiskCheckResult result = Engine.CheckNewTrade(snapshot, plain);
            Assert.Equal(RiskReason.SymbolEntryLimitReached, result.Reason);
            Assert.Equal(3.0, result.Measured);
            Assert.Equal(2.0, result.Limit);
            Assert.Equal(Gold, result.Detail);
        }

        // The backtest path without the daily budget counts the same way.
        Assert.Equal(RiskReason.SymbolEntryLimitReached, Engine.CheckNewTradeWithoutDailyBudget(two, plain).Reason);
        Assert.True(Engine.CheckNewTradeWithoutDailyBudget(two, NewTrade(Family())).IsAllowed);
    }
}

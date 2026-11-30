using Xunit;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Execution.Ports;
using ZoneFvg.Core.News;
using ZoneFvg.Core.Ops;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-034 (orchestrating session's answer of 2026-11-29): the signal line of a LevelBreak signal
/// is the line of a session range signal with kind=levelbreak: the keys of OPS-001 in the same
/// order, the setup id as zone, NA for the zone and gap edges, then kind and level, the level
/// high or low that is traded. Expected lines are written by hand. Taken buy: order entry 1.0864
/// (the level 1.0863 plus the spread), stop 1.0823, target 1.0943 (41 pips), volume 121,000;
/// spread 1.0 pip and commission 0.7 pip, so cost-to-risk = 1.7 / 41 = 0.0415, written 0.041.
/// Taken sell: entry 1.0767 (the level), stop 1.0808 (the spread added), target 1.0687. The lines
/// of the other kinds are pinned in their own tests and stay unchanged.
/// </summary>
public class LevelBreakJournalTests
{
    private const string BuyLine =
        "2026-01-14T10:00:00Z signal symbol=EURUSD result=taken bias=Long zone=LH-20260114 zoneProximal=NA zoneDistal=NA"
        + " fvgUpper=NA fvgLower=NA entry=1.0864 stop=1.0823 target=1.0943 stopPips=41.0 volume=121000 spreadPips=1.0 costToRisk=0.041"
        + " news=Available skip=none kind=levelbreak level=1.0863";

    private const string SellLine =
        "2026-01-14T10:00:00Z signal symbol=EURUSD result=taken bias=Short zone=LL-20260114 zoneProximal=NA zoneDistal=NA"
        + " fvgUpper=NA fvgLower=NA entry=1.0767 stop=1.0808 target=1.0687 stopPips=41.0 volume=121000 spreadPips=1.0 costToRisk=0.041"
        + " news=Available skip=none kind=levelbreak level=1.0767";

    private static readonly SymbolInfo Symbol = ExecutionData.EurUsd(spread: 0.0001, commissionPerUnit: 0.00007);

    private static Signal LevelBuy(double? level = 1.0863)
    {
        return new Signal("LH-20260114", Side.Buy, 1.0863, 1.0823, 1.0943, null, OpsData.T0, false, 0.002)
        {
            Kind = SignalKind.LevelBreak,
            Level = level,
            ExpiryUtc = OpsData.T0.AddHours(7.0),
        };
    }

    private static Signal LevelSell()
    {
        return new Signal("LL-20260114", Side.Sell, 1.0767, 1.0807, 1.0687, null, OpsData.T0, false, 0.002)
        {
            Kind = SignalKind.LevelBreak,
            Level = 1.0767,
            ExpiryUtc = OpsData.T0.AddHours(7.0),
        };
    }

    private static PlannedOrder Taken(Signal signal, double entry, double stop, double target)
    {
        return new PlannedOrder(signal, "EURUSD", signal.Side, entry, stop, target, 121000.0, 496.1, 41.0, OpsData.T0.AddHours(7.0), 5, ExecutionData.Label(signal.ZoneId), "e=;s=;t=;r=;h=ddf2d4bb", OpsData.T0)
        {
            EntryType = EntryOrderType.Stop,
        };
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Signal_TakenLevelBreakBuy_WritesTheKeysOfOps001ThenKindLevelbreakAndTheLevel()
    {
        var sink = new RecordingSink();
        Journal journal = OpsData.NewJournal(sink);

        string line = journal.Signal(SignalJournalEntry.Taken(Taken(LevelBuy(), 1.0864, 1.0823, 1.0943), Bias.Long, null, Symbol, NewsStatus.Available));

        Assert.Equal(BuyLine, line);
        Assert.Equal(new[] { ("signal", BuyLine) }, sink.Lines);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Signal_TakenLevelBreakSell_WritesTheLevelLow()
    {
        Journal journal = OpsData.NewJournal(new RecordingSink());

        string line = journal.Signal(SignalJournalEntry.Taken(Taken(LevelSell(), 1.0767, 1.0808, 1.0687), Bias.Short, null, Symbol, NewsStatus.Available));

        Assert.Equal(SellLine, line);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Signal_SkippedLevelBreak_WritesTheSignalLevelsTheSkipReasonThenKindAndLevel()
    {
        Journal journal = OpsData.NewJournal(new RecordingSink());
        var skip = new SkipRecord("EURUSD", "LH-20260114", SkipReason.EntryAlreadyReached, 1.0864, 1.0864, "x", OpsData.T0);

        string withSymbol = journal.Signal(SignalJournalEntry.Skipped(LevelBuy(), "EURUSD", Bias.Long, null, skip, Symbol, NewsStatus.Available));
        string without = journal.Signal(SignalJournalEntry.Skipped(LevelSell(), "EURUSD", Bias.Short, null, skip with { ZoneId = "LL-20260114", Reason = SkipReason.BrokerDataInvalid }, null, null));

        Assert.StartsWith(
            "2026-01-14T10:00:00Z signal symbol=EURUSD result=skipped bias=Long zone=LH-20260114 zoneProximal=NA zoneDistal=NA"
            + " fvgUpper=NA fvgLower=NA entry=1.0863 stop=1.0823 target=1.0943 stopPips=40.0 volume=NA spreadPips=1.0 costToRisk=",
            withSymbol,
            StringComparison.Ordinal);
        Assert.EndsWith(" news=Available skip=EntryAlreadyReached kind=levelbreak level=1.0863", withSymbol, StringComparison.Ordinal);
        Assert.Equal(
            "2026-01-14T10:00:00Z signal symbol=EURUSD result=skipped bias=Short zone=LL-20260114 zoneProximal=NA zoneDistal=NA"
            + " fvgUpper=NA fvgLower=NA entry=1.0767 stop=1.0807 target=1.0687 stopPips=NA volume=NA spreadPips=NA costToRisk=NA"
            + " news=NA skip=BrokerDataInvalid kind=levelbreak level=1.0767",
            without);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Entry_LevelBreak_HasNoZoneEdgesWhateverZoneTheCallerPasses_AndCarriesKindAndLevel()
    {
        Zone zone = ExecutionData.Zone("D-20260113-0800", ZoneType.Demand, 1.08);
        var skip = new SkipRecord("EURUSD", "LH-20260114", SkipReason.SpreadTooWide, 1.6, 1.5, "x", OpsData.T0);

        SignalJournalEntry taken = SignalJournalEntry.Taken(Taken(LevelBuy(), 1.0864, 1.0823, 1.0943), Bias.Long, zone, Symbol, NewsStatus.Available);
        SignalJournalEntry skipped = SignalJournalEntry.Skipped(LevelBuy(), "EURUSD", Bias.Long, zone, skip, Symbol, NewsStatus.Available);

        foreach (SignalJournalEntry entry in new[] { taken, skipped })
        {
            Assert.Equal(SignalKind.LevelBreak, entry.Kind);
            Assert.Equal(1.0863, entry.Level);
            Assert.Null(entry.ZoneProximal);
            Assert.Null(entry.ZoneDistal);
            Assert.Null(entry.FvgUpper);
            Assert.Null(entry.FvgLower);
            Assert.Null(entry.Swept);
            Assert.Null(entry.TargetSource);
            Assert.Null(entry.RewardRisk);
        }
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Signal_LevelBreakEntryWithoutLevel_WritesLevelNa()
    {
        Journal journal = OpsData.NewJournal(new RecordingSink());
        var skip = new SkipRecord("EURUSD", "LH-20260114", SkipReason.InvalidSignal, 0.0, 0.0, "x", OpsData.T0);

        string line = journal.Signal(SignalJournalEntry.Skipped(LevelBuy(level: null), "EURUSD", Bias.Long, null, skip, null, null));

        Assert.EndsWith(" skip=InvalidSignal kind=levelbreak level=NA", line, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void Signal_TheLinesOfTheOtherStopKinds_AreUnchanged()
    {
        Journal journal = OpsData.NewJournal(new RecordingSink());
        var skip = new SkipRecord("EURUSD", "x", SkipReason.SpreadTooWide, 1.6, 1.5, "x", OpsData.T0);
        Signal range = LevelBuy() with { ZoneId = "RH-20260114", Kind = SignalKind.SessionRange };
        Signal night = LevelBuy() with { ZoneId = "ON-20260114", Kind = SignalKind.Overnight };

        string rangeLine = journal.Signal(SignalJournalEntry.Skipped(range, "EURUSD", Bias.Long, null, skip, Symbol, NewsStatus.Available));
        string nightLine = journal.Signal(SignalJournalEntry.Skipped(night, "EURUSD", Bias.Long, null, skip, Symbol, NewsStatus.Available));
        string breakoutLine = journal.Signal(SignalJournalEntry.Skipped(ExecutionData.BreakoutBuy(), "EURUSD", Bias.Long, null, skip, Symbol, NewsStatus.Available));

        Assert.EndsWith(" news=Available skip=SpreadTooWide kind=range level=1.0863", rangeLine, StringComparison.Ordinal);
        Assert.EndsWith(" news=Available skip=SpreadTooWide", nightLine, StringComparison.Ordinal);
        Assert.EndsWith(" news=Available skip=SpreadTooWide kind=breakout level=1.085", breakoutLine, StringComparison.Ordinal);
    }
}

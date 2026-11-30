using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution.Ports;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;
using Gold = ZoneFvg.Core.Tests.OvernightBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-034 (d), a finding of the review of WP46: one slot for each instance, and an unresolved
/// placement still blocks the instance itself. A LevelBreak core (0.6%) and an Overnight core
/// (0.5%) on one XAUUSD <see cref="FakeBroker"/> account of 100,000, each with its own store and
/// journal, fed the bars of <see cref="LevelBreakBotData"/> (rising D1). Both decide at the same
/// bar, 18:15 New York on Tuesday 2026-03-10 = 22:15 UTC (summer time), for the trading day of
/// Wednesday 2026-03-11. The first placement of that bar is answered Unclear and does not reach
/// the broker. Every value was worked out by hand.
/// </summary>
/// <remarks>
/// <para>The orders: LevelBreak buy stop 2669.85 (signal entry 2669.55, stop 2621.55, target
/// 2765.55), 12 ounces, 579.60 at risk, expiry 12:00 New York = 16:00 UTC on 2026-03-11.
/// Overnight buy stop 2650.39 (signal entry 2650.09, stop 2610.39, target 2850.39), 12 ounces,
/// 480 at risk, expiry 23:15 UTC. Together 1,059.60, under the daily budget of 2,000.</para>
/// <para>The next M15 bar (22:15 to 22:30 UTC) has the high 2651.50. The unclear placement is
/// resolved at its close (EXE-009, EXE-020): nothing at the broker and nothing in the history, so
/// a stop order is resent once when that high is below the signal's entry, otherwise abandoned.
/// The LevelBreak entry 2669.55 is above 2651.50: resent. The Overnight entry 2650.09 is below
/// it: abandoned as UnclearOutcomeNotResent.</para>
/// </remarks>
public class Exe034TwoCoreUnresolvedScenarios
{
    private static readonly DateTime Wednesday = new(2026, 3, 11);
    private static readonly DateTime Start = Data.Utc(2026, 3, 10, 12, 0);
    private static readonly DateTime Placement = Data.Utc(2026, 3, 10, 22, 15);
    private static readonly DateTime NextBar = Data.Utc(2026, 3, 10, 22, 30);
    private static readonly string LevelLabel = Data.Label(Data.BuyId(Wednesday));
    private static readonly string NightLabel = Gold.Label(Gold.Id(Wednesday));

    private readonly BotHarness _h;
    private readonly RecordingJournal _levelJournal = new();
    private readonly RecordingJournal _nightJournal = new();
    private readonly BotCore _level;
    private readonly BotCore _night;

    public Exe034TwoCoreUnresolvedScenarios()
    {
        _h = Gold.Harness(Start, Data.Bars());
        _h.SkipTo(Start);
        _level = Gold.Instance(_h, Data.Instance(EntryMode.LevelBreak, 0.6), new MemoryStore(), _levelJournal);
        _night = Gold.Instance(_h, Data.Instance(EntryMode.Overnight, 0.5), new MemoryStore(), _nightJournal);
    }

    private void Timers(DateTime atUtc)
    {
        _h.Broker.AdvanceTo(atUtc);
        _level.OnTimer();
        _night.OnTimer();
    }

    private IReadOnlyList<string> Labels()
    {
        return _h.Broker.GetPendingOrders().OrderBy(order => order.Id).Select(order => order.Label).ToList();
    }

    private IReadOnlyList<string> PlaceLabels()
    {
        return _h.Broker.Requests.Where(request => request.Call == BrokerCall.Place).Select(request => request.StopOrder!.Label).ToList();
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void LevelBreakPlacementUnresolved_TheOvernightCoreStillPlaces_TheLevelBreakCoreSendsNothingUntilItsResendAtTheNextBar()
    {
        _h.Broker.Script(BrokerCall.Place, BrokerFault.UnclearNotApplied, "Timeout");

        // The LevelBreak core comes first: its placement is unclear; the Overnight core then places its own order.
        _h.FeedTo(Placement, _level, _night);

        Assert.Equal(new[] { LevelLabel, NightLabel }, PlaceLabels());
        PendingOrderInfo night = Assert.Single(_h.Broker.GetPendingOrders());
        Assert.Equal(NightLabel, night.Label);
        Assert.Equal(2650.39, night.EntryPrice, 9);
        Assert.Contains(" result=taken ", Assert.Single(_nightJournal.Lines("signal"), line => line.Contains(" zone=ON-20260311 ", StringComparison.Ordinal)), StringComparison.Ordinal);

        // Before the next bar has closed the unresolved placement is kept and nothing more is sent by either core.
        Timers(Placement.AddMinutes(1.0));
        Timers(Placement.AddMinutes(14.0));
        Assert.Equal(2, _h.Broker.Requests.Count);

        // At the next close the LevelBreak placement is resolved: resent once. The Overnight core sends nothing.
        _h.FeedTo(NextBar, _level, _night);

        Assert.Equal(new[] { LevelLabel, NightLabel, LevelLabel }, PlaceLabels());
        Assert.Equal(3, _h.Broker.Requests.Count);
        Assert.Equal(new[] { NightLabel, LevelLabel }, Labels());
        PendingOrderInfo level = _h.Broker.GetPendingOrders().Single(order => order.Label == LevelLabel);
        Assert.Equal(2669.85, level.EntryPrice, 9);
        Assert.Equal(2621.55, level.StopLoss!.Value, 9);
        Assert.Equal(2765.55, level.TakeProfit!.Value, 9);
        Assert.Equal(12.0, level.VolumeUnits);
        Assert.Equal(Data.Utc(2026, 3, 11, 16, 0), level.ExpiryUtc);
        Assert.Contains(_levelJournal.Lines("order"), line => line.Contains(" event=resolved label=" + LevelLabel + " outcome=Placed ", StringComparison.Ordinal));

        // Nothing more for the trading day from either core.
        _h.FeedTo(Data.Utc(2026, 3, 10, 23, 30), _level, _night);
        Timers(Data.Utc(2026, 3, 10, 23, 31));
        Assert.Equal(3, _h.Count(BrokerCall.Place));
        ScenarioAssert.Global(_h.Broker);
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    public void OvernightPlacementUnresolved_TheLevelBreakCoreStillPlaces_TheOvernightCoreSendsNothingAndAbandonsItAtTheNextBar()
    {
        _h.Broker.Script(BrokerCall.Place, BrokerFault.UnclearNotApplied, "Timeout");

        // The Overnight core comes first: its placement is unclear; the LevelBreak core then places its own order.
        _h.FeedTo(Placement, _night, _level);

        Assert.Equal(new[] { NightLabel, LevelLabel }, PlaceLabels());
        PendingOrderInfo level = Assert.Single(_h.Broker.GetPendingOrders());
        Assert.Equal(LevelLabel, level.Label);
        Assert.Equal(2669.85, level.EntryPrice, 9);
        Assert.Equal(Data.Utc(2026, 3, 11, 16, 0), level.ExpiryUtc);
        Assert.Contains(" result=taken ", Assert.Single(_levelJournal.Lines("signal"), line => line.Contains(" zone=LH-20260311 ", StringComparison.Ordinal)), StringComparison.Ordinal);

        Timers(Placement.AddMinutes(1.0));
        Timers(Placement.AddMinutes(14.0));
        Assert.Equal(2, _h.Broker.Requests.Count);

        // At the next close the high 2651.50 has passed the Overnight entry 2650.09: abandoned, not resent.
        _h.FeedTo(NextBar, _night, _level);

        Assert.Equal(2, _h.Broker.Requests.Count);
        Assert.Equal(new[] { LevelLabel }, Labels());
        Assert.Contains(_nightJournal.Lines("skip"), line => line.Contains(" zone=ON-20260311 reason=UnclearOutcomeNotResent ", StringComparison.Ordinal));

        _h.FeedTo(Data.Utc(2026, 3, 10, 23, 30), _night, _level);
        Timers(Data.Utc(2026, 3, 10, 23, 31));
        Assert.Equal(2, _h.Count(BrokerCall.Place));
        Assert.Equal(new[] { LevelLabel }, Labels());
        ScenarioAssert.Global(_h.Broker);
    }
}

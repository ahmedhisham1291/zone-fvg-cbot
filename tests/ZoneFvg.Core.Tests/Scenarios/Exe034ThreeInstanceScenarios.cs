using System.Globalization;
using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution.Ports;
using Data = ZoneFvg.Core.Tests.LevelBreakBotData;
using Gold = ZoneFvg.Core.Tests.OvernightBotData;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// EXE-034 (e), spec v0.21 rows BP, BQ, BR and BT: a SessionRange core (0.6%), an Overnight core
/// (0.5%) and a LevelBreak core (0.6%) on one XAUUSD <see cref="FakeBroker"/> account of 100,000,
/// each with its own store and journal, fed the same bars (<see cref="LevelBreakBotData"/>, rising
/// D1, session ranges on 10, 11, 12, 13, 16 and 17 March 2026) from Monday 2026-03-09 12:00 UTC to
/// Tuesday 2026-03-17 21:00 UTC: the six trading days of 10, 11, 12, 13, 16 and 17 March. The
/// timer of each core is called at every M15 close. The account limits are those of the cBot
/// defaults: daily budget 2% of 100,000 = 2,000, open-risk cap and currency cap off.
/// </summary>
/// <remarks>
/// <para>Daylight saving: the whole scenario lies in the weeks between the American and the European
/// change (New York UTC-4 from 2026-03-08, Prague UTC+1 until 2026-03-29); no clock changes inside
/// it. So the Overnight and the LevelBreak order of a trading day are placed at 22:15 UTC of the
/// evening before, which is 23:15 in Prague and still the CE(S)T day before (a CE(S)T day starts at
/// 23:00 UTC); the Overnight exit is at 06:45 UTC, the SessionRange order is placed at 07:00 UTC,
/// both day orders end at 16:00 UTC (on a Friday at 12:00 UTC) and both timed exits are at
/// 20:30 UTC (on a Friday the Friday close at 20:00 UTC comes first).</para>
/// <para>Orders, worked out by hand. Overnight: buy stop 2650.39, stop 2610.39, 40.00 per ounce;
/// 0.5% of about 100,000 is 500, so 12 ounces and 480 at risk. SessionRange: buy stop 2662.30,
/// stop 2638.00, 24.30 per ounce; 0.6% is 600, so 24 ounces and 583.20 at risk. LevelBreak: buy
/// stop at the level high plus 0.30 (2669.80 for 10 March, 0.05 more each calendar day), stop
/// 48.30 below; 0.6% is 600, so 12 ounces and 579.60 at risk. The balance stays between 99,100
/// and 100,200, so these volumes never change.</para>
/// <para>The script:</para>
/// <list type="bullet">
/// <item>Trading day 10 March. 22:15 on 9 March: ON-10 and LH-10 placed. 22:31: the ask reaches
/// 2650.50, ON-10 fills; LH-10 rests beside the open Overnight position. 23:05: the SessionRange
/// core restarts and touches neither. 06:45: ON-10 closed at the bid 2650.20 (-2.28). 07:00: RH-10
/// placed beside the resting LH-10. 07:05: the Overnight core restarts and touches neither order.
/// 07:31: the ask reaches 2662.50, RH-10 fills; LH-10 rests beside the SessionRange position.
/// 08:01: the ask reaches 2670.00, LH-10 fills: a SessionRange and a LevelBreak position are open
/// together. 12:05: the LevelBreak core restarts, adopts its own position and leaves the other.
/// 20:30: each core closes its own position at the bid 2669.70 (RH-10 +177.60, LH-10 -1.20).</item>
/// <item>Trading day 11 March. 22:15 on 10 March: ON-11 and LH-11 placed. LH-11 is the second
/// LevelBreak entry of the CE(S)T day of 10 March (LH-10 filled at 08:01) and the fourth gold
/// entry of the three instances in it (RH-10, LH-10, ON-11, LH-11): the entry count per symbol by
/// family lets it pass (RSK-022); counted over every family it would be refused. 22:31: ON-11
/// fills. 00:50: the bid falls to 2610.00, ON-11 is stopped out at 2610.39: -480. 07:00: RH-11
/// placed (the day's loss 480, the resting LH-11 579.60 and its own 583.20 are 1,642.80). 07:31:
/// RH-11 fills. 09:00: the bid falls to 2637.00, RH-11 is stopped out at 2638.00: -583.20. 16:00:
/// LH-11 ends unfilled.</item>
/// <item>Trading day 12 March. 22:15 on 11 March, still the CE(S)T day of 11 March with a closed
/// loss of 480 + 583.20 = 1,063.20: the Overnight core comes first and ON-12 is placed (1,063.20 +
/// 480 = 1,543.20). The LevelBreak core then finds the day's loss of the two other families, the
/// open risk of the Overnight order and its own 579.60: 1,063.20 + 480 + 579.60 = 2,122.80, above
/// 2,000: LH-12 is skipped as DailyBudgetExceeded. 22:31: ON-12 fills; 06:45: closed (-2.28).
/// 07:00: RH-12 placed; it ends unfilled at 16:00.</item>
/// <item>Trading day 13 March, a Friday. 22:15 on 12 March: ON-13 and LH-13 placed (LH-13 ends at
/// FridayNoEntryUtc, 12:00 UTC). 22:31: ON-13 fills; 06:45: closed (-2.28). 07:00: RH-13 placed.
/// 07:31: RH-13 fills. 08:01: the ask reaches 2670.20, LH-13 fills. 20:00: the Friday close of
/// each core closes its own position at the bid 2669.90 (RH-13 +182.40, LH-13 -0.60).</item>
/// <item>Trading day 16 March, a Monday. Sunday 15 March 22:15: LH-16 placed (the Overnight mode
/// has no Sunday evening). 07:00: RH-16 placed. Both end unfilled at 16:00.</item>
/// <item>Trading day 17 March. 22:15 on 16 March: ON-17 and LH-17 placed. 22:31: ON-17 fills;
/// 06:45: closed (-2.28). 07:00: RH-17 placed. LH-17 and RH-17 end unfilled at 16:00.</item>
/// </list>
/// </remarks>
public class Exe034ThreeInstanceScenarios
{
    private readonly BotHarness _h;
    private readonly MemoryStore _rangeStore = new();
    private readonly MemoryStore _nightStore = new();
    private readonly MemoryStore _levelStore = new();
    private readonly RecordingJournal _rangeJournal = new();
    private readonly RecordingJournal _nightJournal = new();
    private readonly RecordingJournal _levelJournal = new();
    private readonly BotParameters _rangeParameters = Data.Instance(EntryMode.SessionRange, 0.6);
    private readonly BotParameters _nightParameters = Data.Instance(EntryMode.Overnight, 0.5);
    private readonly BotParameters _levelParameters = Data.Instance(EntryMode.LevelBreak, 0.6);
    private BotCore _range;
    private BotCore _night;
    private BotCore _level;
    private DateTime _at;
    private int _mostPositions;

    public Exe034ThreeInstanceScenarios()
    {
        _at = Data.Utc(2026, 3, 9, 12, 0);
        _h = Gold.Harness(_at, Data.Bars(false, Day(10), Day(11), Day(12), Day(13), Day(16), Day(17)));
        _h.Broker.ReportExitReasons = true;
        _h.SkipTo(_at);
        _range = Gold.Instance(_h, _rangeParameters, _rangeStore, _rangeJournal);
        _night = Gold.Instance(_h, _nightParameters, _nightStore, _nightJournal);
        _level = Gold.Instance(_h, _levelParameters, _levelStore, _levelJournal);
    }

    private static DateTime Day(int day)
    {
        return new DateTime(2026, 3, day);
    }

    private static string Range(int day)
    {
        return Gold.Label(Gold.RangeId(Day(day)));
    }

    private static string Night(int day)
    {
        return Gold.Label(Gold.Id(Day(day)));
    }

    private static string Level(int day)
    {
        return Data.Label(Data.BuyId(Day(day)));
    }

    // Every M15 close up to the time: the bar to the three cores, then each core's timer.
    private void RunTo(DateTime untilUtc)
    {
        for (DateTime t = _at.AddMinutes(15.0); t <= untilUtc; t = t.AddMinutes(15.0))
        {
            _h.FeedTo(t, _range, _night, _level);
            _range.OnTimer();
            _night.OnTimer();
            _level.OnTimer();
            CountPositions();
            _at = t;
        }
    }

    private void Tick(DateTime atUtc, double bid, double ask)
    {
        _h.Broker.AdvanceTo(atUtc);
        _h.Broker.Tick(Data.Symbol, bid, ask);
        _range.OnTradeEvent();
        _night.OnTradeEvent();
        _level.OnTradeEvent();
        CountPositions();
    }

    private void CountPositions()
    {
        _mostPositions = Math.Max(_mostPositions, _h.Broker.GetPositions().Count);
    }

    private BotCore Restart(RecordingJournal journal, MemoryStore store, BotParameters parameters, DateTime atUtc)
    {
        _h.Broker.AdvanceTo(atUtc);
        return Gold.Instance(_h, parameters, store, journal);
    }

    private string[] PendingLabels()
    {
        return _h.Broker.GetPendingOrders().OrderBy(o => o.Id).Select(o => o.Label).ToArray();
    }

    private string[] PositionLabels()
    {
        return _h.Broker.GetPositions().OrderBy(p => p.Id).Select(p => p.Label).ToArray();
    }

    private int RequestsOn(long id)
    {
        return _h.Broker.Requests.Count(request => request.TargetId == id);
    }

    private static IEnumerable<long> ActionIds(RecordingJournal journal)
    {
        foreach (string line in journal.Lines("action"))
        {
            string part = line.Split(' ').Single(field => field.StartsWith("id=", StringComparison.Ordinal));
            yield return long.Parse(part.Substring(3), CultureInfo.InvariantCulture);
        }
    }

    private static string[] PlacementLines(RecordingJournal journal)
    {
        return journal.Lines("order").Where(line => line.Contains(" event=placement ", StringComparison.Ordinal)).ToArray();
    }

    [Fact]
    [Trait("Req", "EXE-034")]
    [Trait("Req", "RSK-022")]
    public void ThreeInstancesOnOneGoldAccount_EachHoldsItsOwnTradeAndTheAccountLimitsCountThemTogether()
    {
        // ------------------------------------------------------------ trading day 2026-03-10
        RunTo(Data.Utc(2026, 3, 9, 22, 15));
        Assert.Equal(new[] { Night(10), Level(10) }, PendingLabels());
        PendingOrderInfo level10 = _h.Broker.GetPendingOrders().Single(o => o.Label == Level(10));
        Assert.Equal(2669.80, level10.EntryPrice, 9);
        Assert.Equal(2621.50, level10.StopLoss!.Value, 9);
        Assert.Equal(2765.50, level10.TakeProfit!.Value, 9);
        Assert.Equal(12.0, level10.VolumeUnits);
        Assert.Equal(Data.Utc(2026, 3, 10, 16, 0), level10.ExpiryUtc);

        // A LevelBreak order resting beside an open Overnight position.
        Tick(Data.Utc(2026, 3, 9, 22, 31), 2650.2, 2650.5);
        long night10 = Assert.Single(_h.Broker.GetPositions()).Id;
        Assert.Equal(new[] { Night(10) }, PositionLabels());
        Assert.Equal(new[] { Level(10) }, PendingLabels());
        RunTo(Data.Utc(2026, 3, 9, 23, 0));

        _range = Restart(_rangeJournal, _rangeStore, _rangeParameters, Data.Utc(2026, 3, 9, 23, 5));
        Assert.Empty(_range.LastReport!.PositionsAdopted);
        Assert.Empty(_range.LastReport.Strangers);
        Assert.Empty(_range.LastReport.OrdersKept);
        Assert.Empty(_range.LastReport.OrdersCancelled);
        Assert.Equal(new[] { Night(10) }, PositionLabels());
        Assert.Equal(new[] { Level(10) }, PendingLabels());
        Assert.Equal(0, RequestsOn(night10));
        Assert.Equal(0, RequestsOn(level10.Id));

        RunTo(Data.Utc(2026, 3, 10, 6, 30));
        Assert.Equal(new[] { Night(10) }, PositionLabels());
        RunTo(Data.Utc(2026, 3, 10, 6, 45));
        Assert.Empty(_h.Broker.GetPositions());

        // A LevelBreak order resting beside a SessionRange order.
        RunTo(Data.Utc(2026, 3, 10, 7, 0));
        Assert.Equal(new[] { Level(10), Range(10) }, PendingLabels());
        PendingOrderInfo range10 = _h.Broker.GetPendingOrders().Single(o => o.Label == Range(10));
        Assert.Equal(Gold.RangeOrderEntry, range10.EntryPrice, 9);
        Assert.Equal(Gold.RangeStop, range10.StopLoss!.Value, 9);
        Assert.Equal(24.0, range10.VolumeUnits);

        _night = Restart(_nightJournal, _nightStore, _nightParameters, Data.Utc(2026, 3, 10, 7, 5));
        Assert.Empty(_night.LastReport!.PositionsAdopted);
        Assert.Empty(_night.LastReport.Strangers);
        Assert.Empty(_night.LastReport.OrdersKept);
        Assert.Empty(_night.LastReport.OrdersCancelled);
        Assert.Equal(new[] { Level(10), Range(10) }, PendingLabels());
        Assert.Equal(0, RequestsOn(level10.Id));
        Assert.Equal(0, RequestsOn(range10.Id));

        // A LevelBreak order resting beside a SessionRange position.
        RunTo(Data.Utc(2026, 3, 10, 7, 30));
        Tick(Data.Utc(2026, 3, 10, 7, 31), 2662.2, 2662.5);
        Assert.Equal(new[] { Range(10) }, PositionLabels());
        Assert.Equal(new[] { Level(10) }, PendingLabels());
        long range10Position = Assert.Single(_h.Broker.GetPositions()).Id;

        // A LevelBreak position and a SessionRange position open at the same time.
        RunTo(Data.Utc(2026, 3, 10, 8, 0));
        Tick(Data.Utc(2026, 3, 10, 8, 1), 2669.7, 2670.0);
        Assert.Equal(new[] { Range(10), Level(10) }, PositionLabels());
        Assert.Empty(_h.Broker.GetPendingOrders());
        long level10Position = _h.Broker.GetPositions().Single(p => p.Label == Level(10)).Id;

        RunTo(Data.Utc(2026, 3, 10, 12, 0));
        _level = Restart(_levelJournal, _levelStore, _levelParameters, Data.Utc(2026, 3, 10, 12, 5));
        Assert.Equal(new[] { level10Position }, _level.LastReport!.PositionsAdopted);
        Assert.Empty(_level.LastReport.Strangers);
        Assert.Empty(_level.LastReport.OrdersCancelled);
        Assert.Equal(new[] { Range(10), Level(10) }, PositionLabels());
        Assert.Equal(0, RequestsOn(range10Position));
        Assert.Equal(0, RequestsOn(level10Position));

        RunTo(Data.Utc(2026, 3, 10, 20, 15));
        Assert.Equal(new[] { Range(10), Level(10) }, PositionLabels());
        RunTo(Data.Utc(2026, 3, 10, 20, 30));
        Assert.Empty(_h.Broker.GetPositions());
        Assert.Equal(1, RequestsOn(range10Position));
        Assert.Equal(1, RequestsOn(level10Position));

        // ------------------------------------------------------------ trading day 2026-03-11: two losses
        RunTo(Data.Utc(2026, 3, 10, 22, 15));
        Assert.Equal(new[] { Night(11), Level(11) }, PendingLabels());
        Tick(Data.Utc(2026, 3, 10, 22, 31), 2650.2, 2650.5);
        Assert.Equal(new[] { Night(11) }, PositionLabels());
        RunTo(Data.Utc(2026, 3, 11, 0, 45));
        Tick(Data.Utc(2026, 3, 11, 0, 50), 2610.0, 2610.3);
        Assert.Empty(_h.Broker.GetPositions());
        Assert.Equal(new[] { Level(11) }, PendingLabels());
        RunTo(Data.Utc(2026, 3, 11, 7, 0));
        Assert.Equal(new[] { Level(11), Range(11) }, PendingLabels());
        RunTo(Data.Utc(2026, 3, 11, 7, 30));
        Tick(Data.Utc(2026, 3, 11, 7, 31), 2662.2, 2662.5);
        Assert.Equal(new[] { Range(11) }, PositionLabels());
        RunTo(Data.Utc(2026, 3, 11, 8, 45));
        Tick(Data.Utc(2026, 3, 11, 9, 0), 2637.0, 2637.3);
        Assert.Empty(_h.Broker.GetPositions());
        Assert.Equal(new[] { Level(11) }, PendingLabels());
        RunTo(Data.Utc(2026, 3, 11, 16, 0));
        Assert.Empty(_h.Broker.GetPendingOrders());

        // ------------------------------------------------------------ trading day 2026-03-12: the daily budget of the account
        RunTo(Data.Utc(2026, 3, 11, 22, 15));
        Assert.Equal(new[] { Night(12) }, PendingLabels());
        Tick(Data.Utc(2026, 3, 11, 22, 31), 2650.2, 2650.5);
        RunTo(Data.Utc(2026, 3, 12, 6, 45));
        Assert.Empty(_h.Broker.GetPositions());
        RunTo(Data.Utc(2026, 3, 12, 7, 0));
        Assert.Equal(new[] { Range(12) }, PendingLabels());
        RunTo(Data.Utc(2026, 3, 12, 16, 0));
        Assert.Empty(_h.Broker.GetPendingOrders());

        // ------------------------------------------------------------ trading day 2026-03-13, a Friday
        RunTo(Data.Utc(2026, 3, 12, 22, 15));
        Assert.Equal(new[] { Night(13), Level(13) }, PendingLabels());
        Assert.Equal(Data.Utc(2026, 3, 13, 12, 0), _h.Broker.GetPendingOrders().Single(o => o.Label == Level(13)).ExpiryUtc);
        Tick(Data.Utc(2026, 3, 12, 22, 31), 2650.2, 2650.5);
        RunTo(Data.Utc(2026, 3, 13, 7, 0));
        Assert.Empty(_h.Broker.GetPositions());
        Assert.Equal(new[] { Level(13), Range(13) }, PendingLabels());
        RunTo(Data.Utc(2026, 3, 13, 7, 30));
        Tick(Data.Utc(2026, 3, 13, 7, 31), 2662.2, 2662.5);
        RunTo(Data.Utc(2026, 3, 13, 8, 0));
        Tick(Data.Utc(2026, 3, 13, 8, 1), 2669.9, 2670.2);
        Assert.Equal(new[] { Range(13), Level(13) }, PositionLabels());
        RunTo(Data.Utc(2026, 3, 13, 19, 45));
        Assert.Equal(new[] { Range(13), Level(13) }, PositionLabels());
        RunTo(Data.Utc(2026, 3, 13, 20, 0));
        Assert.Empty(_h.Broker.GetPositions());

        // ------------------------------------------------------------ trading days 2026-03-16 (Monday) and 2026-03-17
        RunTo(Data.Utc(2026, 3, 15, 22, 0));
        Assert.Empty(_h.Broker.GetPendingOrders());
        RunTo(Data.Utc(2026, 3, 15, 22, 15));
        PendingOrderInfo level16 = Assert.Single(_h.Broker.GetPendingOrders());
        Assert.Equal(Level(16), level16.Label);
        Assert.Equal(2670.10, level16.EntryPrice, 9);
        Assert.Equal(Data.Utc(2026, 3, 16, 16, 0), level16.ExpiryUtc);
        RunTo(Data.Utc(2026, 3, 16, 7, 0));
        Assert.Equal(new[] { Level(16), Range(16) }, PendingLabels());
        RunTo(Data.Utc(2026, 3, 16, 16, 0));
        Assert.Empty(_h.Broker.GetPendingOrders());
        RunTo(Data.Utc(2026, 3, 16, 22, 15));
        Assert.Equal(new[] { Night(17), Level(17) }, PendingLabels());
        Tick(Data.Utc(2026, 3, 16, 22, 31), 2650.2, 2650.5);
        RunTo(Data.Utc(2026, 3, 17, 7, 0));
        Assert.Empty(_h.Broker.GetPositions());
        Assert.Equal(new[] { Level(17), Range(17) }, PendingLabels());
        RunTo(Data.Utc(2026, 3, 17, 21, 0));

        // ------------------------------------------------------------ what each instance did
        Assert.Equal(2, _mostPositions);
        Assert.Empty(_h.Broker.GetPositions());
        Assert.Empty(_h.Broker.GetPendingOrders());
        string[] placed = _h.Broker.Requests.Where(r => r.Call == BrokerCall.Place).Select(r => r.StopOrder!.Label).ToArray();
        string[] expected =
        {
            Night(10), Level(10), Range(10),
            Night(11), Level(11), Range(11),
            Night(12), Range(12),
            Night(13), Level(13), Range(13),
            Level(16), Range(16),
            Night(17), Level(17), Range(17),
        };
        Assert.Equal(expected, placed);
        Assert.Equal(0, _h.Count(BrokerCall.Cancel));
        Assert.Equal(0, _h.Count(BrokerCall.Modify));
        Assert.Equal(8, _h.Count(BrokerCall.Close));

        var byLabel = _h.Broker.History.ToDictionary(trade => trade.Label, trade => trade);
        Assert.Equal(10, byLabel.Count);
        Assert.Equal(TradeExitReason.StopLoss, byLabel[Night(11)].ExitReason);
        Assert.Equal(-480.0, byLabel[Night(11)].NetProfit, 6);
        Assert.Equal(TradeExitReason.StopLoss, byLabel[Range(11)].ExitReason);
        Assert.Equal(-583.2, byLabel[Range(11)].NetProfit, 6);
        foreach (string label in new[] { Night(10), Range(10), Level(10), Night(12), Night(13), Range(13), Level(13), Night(17) })
        {
            Assert.Equal(TradeExitReason.ClosedByBot, byLabel[label].ExitReason);
        }

        Assert.Equal(177.6, byLabel[Range(10)].NetProfit, 6);
        Assert.Equal(-1.2, byLabel[Level(10)].NetProfit, 6);
        Assert.Equal(182.4, byLabel[Range(13)].NetProfit, 6);
        Assert.Equal(-0.6, byLabel[Level(13)].NetProfit, 6);

        // Each instance acted on its own family only: every close and every journaled action of a core is on a trade of its family.
        long[] nightIds = _h.Broker.History.Where(t => t.Label.Contains("|ON-", StringComparison.Ordinal)).Select(t => t.PositionId).ToArray();
        long[] rangeIds = _h.Broker.History.Where(t => t.Label.Contains("|RH-", StringComparison.Ordinal)).Select(t => t.PositionId).ToArray();
        long[] levelIds = _h.Broker.History.Where(t => t.Label.Contains("|LH-", StringComparison.Ordinal)).Select(t => t.PositionId).ToArray();
        Assert.Equal(5, nightIds.Length);
        Assert.Equal(3, rangeIds.Length);
        Assert.Equal(2, levelIds.Length);
        Assert.Equal(new[] { byLabel[Night(10)].PositionId, byLabel[Night(12)].PositionId, byLabel[Night(13)].PositionId, byLabel[Night(17)].PositionId }, ActionIds(_nightJournal).ToArray());
        Assert.Equal(new[] { byLabel[Range(10)].PositionId, byLabel[Range(13)].PositionId }, ActionIds(_rangeJournal).ToArray());
        Assert.Equal(new[] { byLabel[Level(10)].PositionId, byLabel[Level(13)].PositionId }, ActionIds(_levelJournal).ToArray());
        Assert.Equal(4, _nightJournal.Count("action", " duty=night-exit "));
        Assert.Equal(1, _rangeJournal.Count("action", " duty=range-exit "));
        Assert.Equal(1, _rangeJournal.Count("action", " duty=friday-close "));
        Assert.Equal(1, _levelJournal.Count("action", " duty=level-exit "));
        Assert.Equal(1, _levelJournal.Count("action", " duty=friday-close "));
        Assert.All(_h.Broker.Requests.Where(r => r.Call == BrokerCall.Close), request => Assert.True(nightIds.Contains(request.TargetId!.Value) || rangeIds.Contains(request.TargetId!.Value) || levelIds.Contains(request.TargetId!.Value)));
        Assert.Equal(5, PlacementLines(_nightJournal).Length);
        Assert.Equal(6, PlacementLines(_rangeJournal).Length);
        Assert.Equal(5, PlacementLines(_levelJournal).Length);
        Assert.All(PlacementLines(_nightJournal), line => Assert.Contains("|ON-", line, StringComparison.Ordinal));
        Assert.All(PlacementLines(_rangeJournal), line => Assert.Contains("|RH-", line, StringComparison.Ordinal));
        Assert.All(PlacementLines(_levelJournal), line => Assert.Contains("|LH-", line, StringComparison.Ordinal));

        // One slot for each instance: no entry was refused because of another family's trade (row BP), and the fourth gold
        // entry of the CE(S)T day of 10 March, the second of the LevelBreak family, was placed (row BR).
        IEnumerable<string> signals = _rangeJournal.Lines("signal").Concat(_nightJournal.Lines("signal")).Concat(_levelJournal.Lines("signal"));
        Assert.DoesNotContain(signals, line => line.Contains(" skip=SymbolBusy", StringComparison.Ordinal) || line.Contains(" skip=SymbolEntryLimitReached", StringComparison.Ordinal));
        Assert.Contains(_levelJournal.Lines("signal"), l => l.Contains(" zone=LH-20260311 ", StringComparison.Ordinal) && l.Contains(" result=taken ", StringComparison.Ordinal));

        // One daily budget for the account (row BQ): the loss of the Overnight and the SessionRange trade, the open risk of
        // the Overnight order and the LevelBreak entry itself are 1,063.20 + 480 + 579.60 = 2,122.80, above 2,000.
        Assert.Contains(_levelJournal.Lines("signal"), l => l.Contains(" zone=LH-20260312 ", StringComparison.Ordinal) && l.Contains(" skip=DailyBudgetExceeded kind=levelbreak level=2669.6", StringComparison.Ordinal));
        Assert.Contains(_levelJournal.Lines("skip"), l => l.Contains(" zone=LH-20260312 reason=DailyBudgetExceeded measured=2122.8000 limit=2000.0000 ", StringComparison.Ordinal));
        Assert.Contains(_nightJournal.Lines("signal"), l => l.Contains(" zone=ON-20260312 ", StringComparison.Ordinal) && l.Contains(" result=taken ", StringComparison.Ordinal));
        ScenarioAssert.Global(_h.Broker, 30);
    }
}

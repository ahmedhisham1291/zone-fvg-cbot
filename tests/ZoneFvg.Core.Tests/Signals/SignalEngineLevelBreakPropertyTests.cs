using System.Globalization;
using Xunit;
using Xunit.Abstractions;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;
using ZoneFvg.Core.Signals;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// SIG-044 in the form of SIG-019 (replay equals live), a finding of the review of WP46: a
/// LevelBreak engine started later, with its warm-up satisfied, gives the same signals from its
/// first live bar on as an engine that has run through the whole history. Seeded random-walk
/// histories of 70 weekdays of M15 bars (6,720 bars) with H4 and D1 bars aggregated from them.
/// The parameters have a short warm-up (BiasEmaPeriod 5, MaxZoneAgeBars 20, LevelTrendFastEma 3,
/// LevelLookbackDays 5: 21 D1, 148 H4 and 368 M15 bars), so the engine is ready after about 25
/// days and evaluates about 45 trading days. A failure names its seed, both in the test case name
/// and in the message.
/// </summary>
public class SignalEngineLevelBreakPropertyTests
{
    private const int TradingDays = 70;
    private const int CutPoints = 10;

    private static readonly SignalParameters Short = new() { BiasEmaPeriod = 5, MaxZoneAgeBars = 20 };

    private static readonly LevelBreakParameters Level = new() { LevelTrendFastEma = 3, LevelLookbackDays = 5 };

    private readonly ITestOutputHelper _output;

    public SignalEngineLevelBreakPropertyTests(ITestOutputHelper output)
    {
        _output = output;
    }

    /// <summary>The 10 seeds: 1001, 1038, 1075, ..., 1334.</summary>
    public static IEnumerable<object[]> Seeds => Enumerable.Range(0, 10).Select(k => new object[] { 1001 + (37 * k) });

    private static SignalEngine LevelBreak()
    {
        return SignalEngine.WithLevelBreak(Short, Level, new ExecutionParameters().FridayNoEntryUtc);
    }

    [Theory]
    [Trait("Req", "SIG-044")]
    [MemberData(nameof(Seeds))]
    public void EngineStartedOneWarmupBeforeT_EqualsTheFullRunFromT(int seed)
    {
        SeededTestFailure.Run(seed, () =>
        {
            RandomWalkHistory history = RandomWalkHistory.Generate(seed, TradingDays);
            IReadOnlyList<FeedBar> feed = history.Feed;
            IReadOnlyList<EngineStep> full = EngineFeed.Run(LevelBreak(), feed);
            IReadOnlyDictionary<TimeFrame, int> warmup = WarmupCalculator.For(Short, null, null, null, null, Level);
            Assert.Equal(new[] { 21, 148, 368 }, new[] { warmup[TimeFrame.D1], warmup[TimeFrame.H4], warmup[TimeFrame.M15] });
            int[][] counts = PrefixCounts(feed);

            int compared = 0;
            int signalsCompared = 0;
            foreach (int cut in CutIndices(seed, feed, counts, warmup))
            {
                List<FeedBar> replay = FromWarmupBefore(cut, feed, counts, warmup);
                IReadOnlyList<EngineStep> partial = EngineFeed.Run(LevelBreak(), replay);
                int start = replay.Count - (feed.Count - cut);
                Assert.Equal(feed[cut], replay[start]);

                // The partial engine holds exactly the warm-up at T: ready at T, not before, and so without a signal before T.
                Assert.All(partial.Take(start), step => Assert.False(step.IsReady));
                Assert.All(partial.Take(start), step => Assert.Empty(step.Signals));
                int signalsAfterCut = 0;
                for (int k = start; k < partial.Count; k++)
                {
                    EngineStep b = partial[k];
                    EngineStep a = full[cut + (k - start)];
                    string at = "cut at " + Stamp(feed[cut].CloseUtc) + ", bar " + a.Input.TimeFrame + " closing " + Stamp(a.Input.CloseUtc) + ": ";
                    Assert.Equal(a.Input, b.Input);
                    Assert.True(b.IsReady, at + "the partial engine is not ready");
                    Assert.True(Keys(a.Signals).SequenceEqual(Keys(b.Signals)), at + "signals differ: " + string.Join(", ", Keys(a.Signals)) + " against " + string.Join(", ", Keys(b.Signals)));
                    Assert.Equal(a.Bias, b.Bias);
                    compared++;
                    signalsAfterCut += a.Signals.Count;
                }

                // Every cut leaves at least 400 bars, more than four trading days: each has evaluation bars after it.
                Assert.True(signalsAfterCut > 0, "cut at " + Stamp(feed[cut].CloseUtc) + ": no signal after the cut");
                signalsCompared += signalsAfterCut;
            }

            _output.WriteLine("seed " + Text(seed) + ": " + Text(compared) + " bars compared after " + Text(CutPoints) + " cut points, " + Text(signalsCompared) + " signals among them");
        });
    }

    [Fact]
    [Trait("Req", "SIG-044")]
    public void Histories_ProduceLevelBreakSignalsOfBothSides()
    {
        // Without signals of both sides the property test above would prove little.
        int buys = 0;
        int sells = 0;
        foreach (object[] row in Seeds)
        {
            int seed = (int)row[0];
            IReadOnlyList<Signal> signals = EngineFeed.AllSignals(EngineFeed.Run(LevelBreak(), RandomWalkHistory.Generate(seed, TradingDays).Feed));
            Assert.All(signals, signal => Assert.Equal(SignalKind.LevelBreak, signal.Kind));
            buys += signals.Count(signal => signal.Side == Side.Buy);
            sells += signals.Count(signal => signal.Side == Side.Sell);
        }

        string totals = Text(buys) + " buy and " + Text(sells) + " sell signals in all";
        _output.WriteLine(totals);
        Assert.True(buys > 0 && sells > 0, totals);
    }

    // The exact key of each signal (SIG-019) and its expiry, which a LevelBreak signal carries.
    private static string[] Keys(IReadOnlyList<Signal> signals)
    {
        return signals.Select(signal => ExactRecords.Key(signal) + "|" + (signal.ExpiryUtc is null ? "-" : signal.ExpiryUtc.Value.Ticks.ToString(CultureInfo.InvariantCulture) + signal.ExpiryUtc.Value.Kind)).ToArray();
    }

    /// <summary>counts[t][i] is the number of bars of timeframe t (0 D1, 1 H4, 2 M15) among feed[0..i].</summary>
    private static int[][] PrefixCounts(IReadOnlyList<FeedBar> feed)
    {
        var counts = new[] { new int[feed.Count], new int[feed.Count], new int[feed.Count] };
        int[] running = new int[3];
        for (int i = 0; i < feed.Count; i++)
        {
            running[feed[i].Rank]++;
            for (int t = 0; t < 3; t++)
            {
                counts[t][i] = running[t];
            }
        }

        return counts;
    }

    /// <summary>
    /// Ten distinct M15 bars, in time order, chosen with a generator seeded from the history seed
    /// among the bars at which every timeframe already holds its warm-up and that leave at least
    /// 400 bars of the feed after them.
    /// </summary>
    private static IEnumerable<int> CutIndices(int seed, IReadOnlyList<FeedBar> feed, int[][] counts, IReadOnlyDictionary<TimeFrame, int> warmup)
    {
        var candidates = new List<int>();
        for (int i = 0; i < feed.Count - 400; i++)
        {
            bool m15 = feed[i].TimeFrame == TimeFrame.M15;
            bool enough = counts[0][i] >= warmup[TimeFrame.D1] && counts[1][i] >= warmup[TimeFrame.H4] && counts[2][i] >= warmup[TimeFrame.M15];
            if (m15 && enough)
            {
                candidates.Add(i);
            }
        }

        Assert.True(candidates.Count >= CutPoints, "Too few candidate cut points.");
        var random = new SeededGenerator(seed + 7919);
        var chosen = new SortedSet<int>();
        while (chosen.Count < CutPoints)
        {
            chosen.Add(candidates[random.Next(candidates.Count)]);
        }

        return chosen;
    }

    /// <summary>
    /// The replay feed for a cut at feed[cut], closing at T: of the bars closing at or before T,
    /// only the last warm-up count of each timeframe; then every bar after T.
    /// </summary>
    private static List<FeedBar> FromWarmupBefore(int cut, IReadOnlyList<FeedBar> feed, int[][] counts, IReadOnlyDictionary<TimeFrame, int> warmup)
    {
        var replay = new List<FeedBar>();
        for (int i = 0; i < feed.Count; i++)
        {
            int t = feed[i].Rank;
            int firstKept = counts[t][cut] - warmup[feed[i].TimeFrame] + 1;
            if (i > cut || counts[t][i] >= firstKept)
            {
                replay.Add(feed[i]);
            }
        }

        return replay;
    }

    private static string Stamp(DateTime timeUtc)
    {
        return timeUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }

    private static string Text(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}

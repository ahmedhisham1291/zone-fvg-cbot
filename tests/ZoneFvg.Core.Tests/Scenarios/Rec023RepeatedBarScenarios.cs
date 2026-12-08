using Xunit;
using ZoneFvg.Core.App;
using ZoneFvg.Core.Domain;
using ZoneFvg.Core.Execution;

namespace ZoneFvg.Core.Tests;

/// <summary>
/// REC-023 (spec v0.25 row CN) through <see cref="BotCore"/>: the line of an ignored repeated bar
/// says whether it is the same bar. Data: <see cref="RecoveryData"/>. The core starts at the
/// activation (Wednesday 2026-03-04 08:00) and is fed m0 (08:00), m1 (08:15) and m2 (08:30,
/// closes 08:45, m2 = (100.85, 101.0, 100.75, 100.95)), which confirms the reference buy limit:
/// one placement at 08:45.
/// </summary>
public class Rec023RepeatedBarScenarios
{
    private static readonly DateTime A = RecoveryData.Activation;

    private const string IgnoredM2 = "bar event=ignored timeframe=M15 open=2026-03-04\\s08:30 reason=already\\sprocessed";

    private static (BotHarness Harness, Bar M2) Confirmed()
    {
        var h = new BotHarness();
        h.Start(A);
        h.FeedTo(RecoveryData.Confirmation);
        Assert.Equal(1, h.Count(BrokerCall.Place));
        return (h, h.Bars.M15.Single(bar => bar.OpenTimeUtc == A.AddMinutes(30.0)));
    }

    [Fact]
    [Trait("Req", "REC-023")]
    public void SameBarFedTwice_OneLineSameYes_TheEngineSeesItOnce()
    {
        (BotHarness h, Bar m2) = Confirmed();
        int signals = h.Journal.Lines("signal").Count;

        h.Core.OnBarClosed(TimeFrame.M15, m2);

        string line = Assert.Single(h.Journal.Lines("bar"), l => l.Contains("event=ignored", StringComparison.Ordinal));
        Assert.EndsWith(IgnoredM2 + " same=yes", line, StringComparison.Ordinal);
        Assert.Equal(1, h.Count(BrokerCall.Place));
        Assert.Equal(signals, h.Journal.Lines("signal").Count);
        Assert.Equal(BotState.Running, h.Core.State);
    }

    [Fact]
    [Trait("Req", "REC-023")]
    public void SameOpenTimeAnotherClose_SameNo_TheFirstBarStaysTheProcessedOne()
    {
        (BotHarness h, Bar m2) = Confirmed();
        var other = new Bar(m2.OpenTimeUtc, m2.Open, m2.High, m2.Low, 100.96);

        h.Core.OnBarClosed(TimeFrame.M15, other);
        h.Core.OnBarClosed(TimeFrame.M15, m2);

        List<string> lines = h.Journal.Lines("bar").Where(l => l.Contains("event=ignored", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, lines.Count);
        Assert.EndsWith(IgnoredM2 + " same=no", lines[0], StringComparison.Ordinal);
        Assert.EndsWith(IgnoredM2 + " same=yes", lines[1], StringComparison.Ordinal);
        Assert.Equal(1, h.Count(BrokerCall.Place));
        Assert.Equal(0, h.Alerts(AlertKind.DataGap));
    }

    [Fact]
    [Trait("Req", "REC-023")]
    public void OlderBarAfterANewerOne_SameUnknown()
    {
        (BotHarness h, _) = Confirmed();
        Bar m1 = h.Bars.M15.Single(bar => bar.OpenTimeUtc == A.AddMinutes(15.0));

        h.Core.OnBarClosed(TimeFrame.M15, m1);

        string line = Assert.Single(h.Journal.Lines("bar"), l => l.Contains("event=ignored", StringComparison.Ordinal));
        Assert.EndsWith("bar event=ignored timeframe=M15 open=2026-03-04\\s08:15 reason=already\\sprocessed same=unknown", line, StringComparison.Ordinal);
        Assert.Equal(1, h.Count(BrokerCall.Place));
    }
}

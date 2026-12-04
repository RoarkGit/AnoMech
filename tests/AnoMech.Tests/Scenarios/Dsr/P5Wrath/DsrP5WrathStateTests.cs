using System.Text.Json;
using AnoMech.Core.Game.Party;
using AnoMech.Multiplayer;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dsr.P5Wrath;

namespace AnoMech.Tests;

public class DsrP5WrathStateTests
{
    [Test]
    public void HostRollSurvivesTheWireAndReplaysAsDealt()
    {
        foreach (var seed in Enumerable.Range(0, 40))
        {
            var host = new DsrP5WrathState(new Rng(seed), new DsrP5WrathStateOverrides(), PartyRole.MainTank);
            var msg = (DsrP5WrathAiReplayStateMessage)JsonSerializer.Deserialize<MpMessage>(JsonSerializer.Serialize<MpMessage>(ReplayMessage(host)))!;
            var replayed = Replay(msg);
            Assert.That(replayed, Is.Not.Null, $"seed {seed}");
            Assert.That(replayed!.VedrfolnirBearing, Is.EqualTo(host.VedrfolnirBearing).Within(1e-5f), $"seed {seed}");
            Assert.That(replayed.GrinnauxOnVedrfolnirSide, Is.EqualTo(host.GrinnauxOnVedrfolnirSide), $"seed {seed}");
            Assert.That(new[] { replayed.SkywardLeap, replayed.IgnasseTether, replayed.VellguineTether, replayed.Cauterize },
                Is.EqualTo(new[] { host.SkywardLeap, host.IgnasseTether, host.VellguineTether, host.Cauterize }), $"seed {seed}");
            Assert.That(replayed.LiquidHeaven, Is.EqualTo(host.LiquidHeaven), $"seed {seed}");
            Assert.That(replayed.AltarFlare, Is.EqualTo(host.AltarFlare), $"seed {seed}");
            Assert.That(replayed.Thunderstruck, Is.EqualTo(host.Thunderstruck), $"seed {seed}");
        }
    }

    [Test]
    public void ReplayRefusesADealTheFightCantMake()
    {
        var msg = ReplayMessage(new DsrP5WrathState(new Rng(1), new DsrP5WrathStateOverrides(), PartyRole.MainTank));
        Assert.That(Replay(msg with { VedrfolnirQuarter = 4 }), Is.Null);
        Assert.That(Replay(msg with { Marked = [msg.Marked[0], msg.Marked[0], msg.Marked[2], msg.Marked[3]] }), Is.Null);
        Assert.That(Replay(msg with { LiquidHeaven = msg.Marked[0] }), Is.Null);
        Assert.That(Replay(msg with { AltarFlare = msg.LiquidHeaven }), Is.Null);
        Assert.That(Replay(msg with { Thunderstruck = [msg.Thunderstruck[0], msg.Thunderstruck[0]] }), Is.Null);
    }

    private static DsrP5WrathState? Replay(DsrP5WrathAiReplayStateMessage m) =>
        DsrP5WrathState.FromNetworkReplay(m.VedrfolnirQuarter, m.GrinnauxOnVedrfolnirSide, m.Marked, m.LiquidHeaven, m.AltarFlare, m.Thunderstruck);

    private static DsrP5WrathAiReplayStateMessage ReplayMessage(DsrP5WrathState s)
        => new(s.VedrfolnirQuarter, s.GrinnauxOnVedrfolnirSide, [s.SkywardLeap, s.IgnasseTether, s.VellguineTether, s.Cauterize],
            s.LiquidHeaven, s.AltarFlare, s.Thunderstruck.ToArray());
}

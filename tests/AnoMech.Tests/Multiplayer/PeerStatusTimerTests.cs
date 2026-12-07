using AnoMech.Core.Native.Interfaces;
using AnoMech.Multiplayer;

namespace AnoMech.Tests;

public class PeerStatusTimerTests
{
    private const ushort HostDebuff = 2759;
    private const ushort OwnBuff = 2673;

    private sealed class ManualTime : TimeProvider
    {
        public double Now;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => (long)(Now * TimeSpan.TicksPerSecond);
    }

    [Test]
    public void OurOwnBuffChangingDoesNotRefreshTheHostsDebuff()
    {
        var (player, proxy, time) = Setup();
        proxy.ApplyHostStatuses([new StatusSlot(HostDebuff, 0, 30f, 0)], 100_000, 0, 0);
        time.Now = 10;
        proxy.ReceiveStatusList([new StatusSlot(OwnBuff, 0, 20f, 0)], 100_000, 0, 0);
        Assert.That(Remaining(player, HostDebuff), Is.EqualTo(20f).Within(0.01f));
    }

    [Test]
    public void TheHostsListChangingDoesNotRefreshOurOwnBuff()
    {
        var (player, proxy, time) = Setup();
        proxy.ReceiveStatusList([new StatusSlot(OwnBuff, 0, 20f, 0)], 100_000, 0, 0);
        time.Now = 5;
        proxy.ApplyHostStatuses([new StatusSlot(HostDebuff, 0, 30f, 0)], 100_000, 0, 0);
        Assert.That(Remaining(player, OwnBuff), Is.EqualTo(15f).Within(0.01f));
    }

    [Test]
    public void APermanentStatusStaysPermanent()
    {
        var (player, proxy, time) = Setup();
        proxy.ApplyHostStatuses([new StatusSlot(HostDebuff, 0, 0f, 0)], 100_000, 0, 0);
        time.Now = 10;
        proxy.ReceiveStatusList([new StatusSlot(OwnBuff, 0, 20f, 0)], 100_000, 0, 0);
        Assert.That(Remaining(player, HostDebuff), Is.EqualTo(0f));
    }

    private static (FakeCharacter Player, PeerProxy Proxy, ManualTime Time) Setup()
    {
        var game = FakeGame.Install();
        var time = new ManualTime();
        return (game.BattleCharas.Player, new PeerProxy(game.BattleCharas.LocalPlayer, PeerSeat.LocalPlayer, time), time);
    }

    private static float Remaining(FakeCharacter player, ushort statusId) =>
        player.Statuses.Values.Single(s => s.StatusId == statusId).RemainingTime;
}

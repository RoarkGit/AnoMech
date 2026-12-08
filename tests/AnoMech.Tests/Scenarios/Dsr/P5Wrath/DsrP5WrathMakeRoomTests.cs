using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Dsr.P5Wrath;

namespace AnoMech.Tests;

// A player who takes another's spot in a spread: the bots fan out again around them.
public class DsrP5WrathMakeRoomTests
{
    private const float TakeSpotAt = 21f;
    private const float MercyLands = 24.9f;
    private const float MercyConeHalfAngle = 15f;
    private const float WallMinSpacing = 1.8f;

    [Test]
    public void BotsMakeRoomForAPlayerWhoTakesABotsMercySpot([Range(0, 29)] int seed)
    {
        var at = new Dictionary<PartyRole, Vector2>();
        PartyRole[] fan = [];
        PartyRole? taken = null;
        var options = new ScenarioRunOptions
        {
            PlayerRole = PartyRole.PhysRangedDps,
            Overrides = o => ((DsrP5WrathStateOverrides)o).Marker = WrathMarker.Unmarked,
            StopAt = 25.6f,
            Probe = p =>
            {
                if (p.Crossed(TakeSpotAt))
                {
                    var state = p.Game.Catalog.Scenarios.OfType<DsrP5WrathScenario>().Single().LastState!;
                    fan = Enum.GetValues<PartyRole>().Where(r => state.MarkerOf(r) is WrathMarker.Unmarked or WrathMarker.LiquidHeaven).ToArray();
                    var player = p.Member(PartyRole.PhysRangedDps)!;
                    taken = fan.Where(r => r != PartyRole.PhysRangedDps)
                        .MinBy(r => Vector3.Distance(p.Member(r)!.Position, player.Position));
                    DebugBotControl.Enabled = false;
                    player.StopMoving();
                    player.SetPosition(p.Member(taken.Value)!.Position + new Vector3(0.3f, 0f, 0f));
                }
                if (p.Crossed(MercyLands))
                    foreach (var role in fan)
                        at[role] = new Vector2(p.Member(role)!.Position.X, p.Member(role)!.Position.Z);
            },
        };
        var run = ScenarioRun.Execute(typeof(DsrP5WrathScenario), 0, seed, options);
        Assert.That(taken, Is.Not.Null);
        foreach (var a in fan)
            foreach (var b in fan.Where(b => b > a))
                Assert.That(AngleFromThordan(at[a], at[b]), Is.GreaterThan(MercyConeHalfAngle), $"{a} and {b} at Mercy");
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [Test]
    public void BotsMakeRoomForAPlayerWhoStandsAnywhereInTheMercyFan([Range(0, 29)] int seed)
    {
        var at = new Dictionary<PartyRole, Vector2>();
        PartyRole[] fan = [];
        var options = new ScenarioRunOptions
        {
            PlayerRole = PartyRole.PhysRangedDps,
            Overrides = o => ((DsrP5WrathStateOverrides)o).Marker = WrathMarker.Unmarked,
            StopAt = 25.6f,
            Probe = p =>
            {
                if (p.Crossed(TakeSpotAt))
                {
                    var state = p.Game.Catalog.Scenarios.OfType<DsrP5WrathScenario>().Single().LastState!;
                    fan = Enum.GetValues<PartyRole>().Where(r => state.MarkerOf(r) is WrathMarker.Unmarked or WrathMarker.LiquidHeaven).ToArray();
                    var bots = fan.Where(r => r != PartyRole.PhysRangedDps).Select(r => p.Member(r)!.Position).ToList();
                    var a = bots[seed % bots.Count];
                    var b = bots[(seed + 1) % bots.Count];
                    var between = Vector3.Normalize(Vector3.Lerp(a, b, 0.3f + seed % 5 * 0.1f) with { Y = 0f });
                    var player = p.Member(PartyRole.PhysRangedDps)!;
                    DebugBotControl.Enabled = false;
                    player.StopMoving();
                    player.SetPosition(between * (7f + seed % 4 * 2f) + new Vector3(0f, a.Y, 0f));
                }
                if (p.Crossed(MercyLands))
                    foreach (var role in fan)
                        at[role] = new Vector2(p.Member(role)!.Position.X, p.Member(role)!.Position.Z);
            },
        };
        var run = ScenarioRun.Execute(typeof(DsrP5WrathScenario), 0, seed, options);
        foreach (var a in fan)
            foreach (var b in fan.Where(b => b > a))
                Assert.That(AngleFromThordan(at[a], at[b]), Is.GreaterThan(MercyConeHalfAngle), $"{a} and {b} at Mercy");
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [Test]
    public void BotsMakeRoomForAPlayerWhoTakesABotsSpotOnTheWall([Range(0, 29)] int seed)
    {
        var at = new Dictionary<PartyRole, Vector2>();
        PartyRole[] fan = [];
        var options = new ScenarioRunOptions
        {
            PlayerRole = PartyRole.PhysRangedDps,
            Overrides = o => ((DsrP5WrathStateOverrides)o).Marker = WrathMarker.Unmarked,
            StopAt = 18.7f,
            Probe = p =>
            {
                if (p.Crossed(15.5f))
                {
                    var state = p.Game.Catalog.Scenarios.OfType<DsrP5WrathScenario>().Single().LastState!;
                    fan = Enum.GetValues<PartyRole>()
                        .Where(r => r != state.SkywardLeap && r != state.IgnasseTether && r != state.VellguineTether).ToArray();
                    var player = p.Member(PartyRole.PhysRangedDps)!;
                    var taken = fan.Where(r => r != PartyRole.PhysRangedDps)
                        .MinBy(r => Vector3.Distance(p.Member(r)!.Position, player.Position));
                    DebugBotControl.Enabled = false;
                    player.StopMoving();
                    player.SetPosition(p.Member(taken)!.Position + new Vector3(0.3f, 0f, 0f));
                }
                if (p.Crossed(18.6f))
                    foreach (var role in fan)
                        at[role] = new Vector2(p.Member(role)!.Position.X, p.Member(role)!.Position.Z);
            },
        };
        var run = ScenarioRun.Execute(typeof(DsrP5WrathScenario), 0, seed, options);
        foreach (var a in fan)
            foreach (var b in fan.Where(b => b > a))
                Assert.That(Vector2.Distance(at[a], at[b]), Is.GreaterThanOrEqualTo(WallMinSpacing), $"{a} and {b} on the wall");
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    private static float AngleFromThordan(Vector2 a, Vector2 b) =>
        MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(a), Vector2.Normalize(b)), -1f, 1f)) * 180f / MathF.PI;
}

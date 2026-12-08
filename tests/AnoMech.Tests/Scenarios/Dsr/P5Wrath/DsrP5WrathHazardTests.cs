using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Dsr.P5Wrath;

namespace AnoMech.Tests;

// A player who drops Liquid Heaven on the bots' endgame spots: the bots find other
// safe spots inside Empty Dimension, still clear of each Thunderstruck.
public class DsrP5WrathHazardTests
{
    private const PartyRole Dropper = PartyRole.CasterDps;
    private static readonly Vector2 ThunderLeft = new(-3.5f, -12.5f);
    private static readonly Vector2 ThunderRight = new(3.5f, -12.5f);
    private static readonly Vector2 Stack = new(0f, -5f);

    [Test]
    public void BotsDodgeLiquidHeavenOnTheirSpot([Values("thunder left", "thunder right", "stack")] string spot, [Range(0, 9)] int seed) =>
        BotsSurviveDropsOn(WrathMarker.LiquidHeaven, spot, seed);

    private static void BotsSurviveDropsOn(WrathMarker marker, string spot, int seed, bool altarFlare = false)
    {
        var dropping = true;
        var local = spot switch { "thunder left" => ThunderLeft, "thunder right" => ThunderRight, _ => Stack };
        var options = new ScenarioRunOptions
        {
            PlayerRole = Dropper,
            Overrides = o => ((DsrP5WrathStateOverrides)o).Marker = marker,
            Probe = p =>
            {
                if (!p.Crossed(24.0f)) return;
                var state = p.Game.Catalog.Scenarios.OfType<DsrP5WrathScenario>().Single().LastState!;
                dropping = !altarFlare || state.AltarFlare == Dropper;
                if (!dropping) return;
                var player = p.Member(Dropper)!;
                DebugBotControl.Enabled = false;
                player.StopMoving();
                player.SetPosition(state.FromGrinnaux(local.X, local.Y));
            },
        };
        var run = ScenarioRun.Execute(typeof(DsrP5WrathScenario), 0, seed, options);
        Assume.That(dropping, "Altar Flare went to someone else this seed");
        Assert.That(run.Failure, Is.Null, run.ToString);
        Assert.That(run.Deaths.Where(d => d.Role != Dropper), Is.Empty, run.ToString);
    }
}

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game;

// Twisters left on the floor: each arms a moment after it appears, bursts on the first player who
// walks into it and fades after its lifetime. Bots steer around them through a keep-out obstacle.
public sealed class Twisters(SimWorld world, uint eobjId, float armDelay, float lifetime, float triggerRadius, float keepOutRadius)
{
    private const ushort EObjActiveState = 1;

    private sealed record Twister(Vector3 Position, SimEventObject? Visual, CircleObstacle KeepOut, float ArmAt, float ExpireAt);

    private readonly List<Twister> twisters = new();

    public uint EObjId => eobjId;
    public float KeepOutRadius => keepOutRadius;

    public void Drop(IEnumerable<Vector3> spots, float now)
    {
        foreach (var at in spots)
        {
            var visual = world.SpawnEventObject(new EventObjectSpawnConfig
            {
                EObjId = eobjId,
                Placement = new Placement(at, 0f),
                TimelineState = EObjActiveState,
            });
            var keepOut = world.Obstacles.Add(new CircleObstacle(new Vector2(at.X, at.Z), keepOutRadius));
            twisters.Add(new Twister(at, visual, keepOut, now + armDelay, now + lifetime));
        }
    }

    // `burst` is called with the victim and the twister's spot.
    public void Tick(float now, System.Action<SimCharacter, Vector3> burst)
    {
        foreach (var twister in twisters.ToList())
        {
            if (now >= twister.ExpireAt)
            {
                Remove(twister);
                continue;
            }
            if (now < twister.ArmAt) continue;
            var victim = world.Party.Find.Closest(twister.Position);
            if (victim == null || !victim.IsAlive() || FlatDistance(victim.Position, twister.Position) > triggerRadius) continue;
            Remove(twister);
            burst(victim, twister.Position);
        }
    }

    public void Clear()
    {
        foreach (var twister in twisters.ToList()) Remove(twister);
    }

    private void Remove(Twister twister)
    {
        twisters.Remove(twister);
        twister.Visual?.Despawn();
        world.Obstacles.Remove(twister.KeepOut);
    }

    private static float FlatDistance(Vector3 a, Vector3 b) =>
        Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
}

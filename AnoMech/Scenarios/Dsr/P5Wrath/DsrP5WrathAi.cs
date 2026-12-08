using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Dsr.P5Wrath;

public sealed class DsrP5WrathAi : IScenarioAi<DsrP5WrathState>
{
    public string Name =>
        "NA: Skyward Leap left of Vedrfolnir, tethers cross to the far side, the rest right; spread for Mercy; "
        + "Altar Flare's and Liquid Heaven's targets stutter-step clear of Ser Grinnaux, Liquid Heaven on the right; "
        + "stack on Ser Grinnaux, Thunderstruck either side behind him";

    private static readonly Vector2 Stack = new(0f, -5f);
    private static readonly Vector2 ThunderLeft = new(-3.5f, -12.5f);
    private static readonly Vector2 ThunderRight = new(3.5f, -12.5f);
    private const float DiveFanFirst = 64f;
    private const float DiveFanLast = 116f;
    private const float DiveFanGap = 12f;
    private const float WallRadius = 20f;
    private const float Notch = 3.75f;
    private const float MercyFanFirst = 28f;
    private const float MercyFanLast = 103f;
    private const float MercyFanGap = 22f;
    private const float MercyFanRadius = 14f;
    private const float CauterizeBaitLeaves = 25.86f;
    private const float LeaveAfterDrop = 0.05f;
    private const float RunSpeed = 6.5f;
    private static readonly Vector2 Grinnaux = new(0f, -9f);
    private const float SafeCircle = 6f;
    private const float ArenaReach = 19.3f;
    private const float CauterizeResolves = 31.55f;
    private const float EmptyDimensionResolves = 31.78f;
    private const float CauterizeLength = 48f;
    private const float CauterizeHalfWidth = 10f;
    private static readonly Vector2 CauterizeBait = new(0f, 18f);
    private static readonly Vector2[] SideDragons = [new(-23f, 0f), new(23f, 0f)];
    private static readonly float[] AltarFlareDrops = [24.95f, 26.45f, 27.95f, 29.45f];
    private const float AltarFlareRadius = 8f;
    private const float AltarFlareResolves = 3.71f;
    private const float AltarFlareClear = AltarFlareRadius + 1.5f;
    private static readonly float[] LiquidHeavenDrops = [25.00f, 26.16f, 27.32f, 28.48f, 29.64f];
    private const float PuddleRadius = 3.5f;
    private const float PuddleArms = 1.8f;
    private const float PuddleClear = PuddleRadius + 1f;
    private const float LiquidHeavenSideX = 5f;
    private const int BeamWidth = 1500;
    private const float MakeRoomEvery = 0.5f;
    private static readonly (float From, float Until) DiveFanAdjusts = (13.5f, 18.0f);
    private static readonly (float From, float Until) MercyFanAdjusts = (19.35f, 24.4f);
    private const float SettledShare = 0.6f;
    private const float WorthMovingFor = 2f;
    private const float DiveFanTightest = 10f;
    private const float DiveFanStretch = 12f;
    private const float MercyFanTightest = 18f;
    private const float MercyFanStretch = 15f;

    private DsrP5WrathState state = null!;
    private SimWorld world = null!;
    private readonly Dictionary<PartyRole, Vector3> heading = new();
    private Dictionary<PartyRole, float> fanBearing = new();
    private Vector2[]? liquidHeavenRoute;
    private Vector2[]? altarFlareRoute;

    public void Run(DsrP5WrathState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        heading.Clear();
        fanBearing = new();
        liquidHeavenRoute = altarFlareRoute = null;
        var ai = new AiManager(world);

        ai.Automarker(17.23f, MarkThunderstruck);
        ai.Automarker(32.29f, () => new());

        ai.Move(13.0f, () => { FanOutEastOfVedrfolnir(); return ByRole(SpreadBeforeTheDive); }, jitter: 0.5f);
        for (var t = DiveFanAdjusts.From; t <= DiveFanAdjusts.Until; t += MakeRoomEvery)
            ai.Move(t, () => ByRole(MakeRoomOnTheWall), jitter: 0f);
        ai.Move(18.85f, () => { FanOutUnmarkedForMercy(); return ByRole(SpreadForMercy); }, jitter: 0.4f);
        for (var t = MercyFanAdjusts.From; t <= MercyFanAdjusts.Until; t += MakeRoomEvery)
            ai.Move(t, () => ByRole(MakeRoomForMercy), jitter: 0f);
        ai.Move(25.00f, () => ByRole(role => IsFreeAfterMercy(role) ? FinalSpot(role) : null));
        ai.Move(CauterizeBaitLeaves, () => ByRole(role => role == state.Cauterize && role != state.AltarFlare ? FinalSpot(role) : null));

        for (var drop = 0; drop < AltarFlareDrops.Length; drop++)
        {
            var next = drop + 1;
            ai.Move(AltarFlareLeaves(drop), () => ByRole(role => role == state.AltarFlare ? G(StutterStepsOfAltarFlare()[next]) : null), jitter: 0f);
        }
        for (var drop = 0; drop < LiquidHeavenDrops.Length; drop++)
        {
            var next = drop + 1;
            ai.Move(LiquidHeavenDrops[drop] + LeaveAfterDrop,
                () => ByRole(role => role == state.LiquidHeaven ? G(StutterStepsOfLiquidHeaven()[next]) : null), jitter: 0f);
        }
    }

    private float AltarFlareLeaves(int drop) =>
        drop == 0 && state.AltarFlare == state.Cauterize ? CauterizeBaitLeaves : AltarFlareDrops[drop] + LeaveAfterDrop;

    private Dictionary<PartyRole, Sign> MarkThunderstruck() =>
        new() { [state.Thunderstruck[0]] = Sign.Ignore1, [state.Thunderstruck[1]] = Sign.Ignore2 };

    private Vector3 V(float x, float z) => state.FromVedrfolnir(x, z);

    private Vector3 G(Vector2 p) => state.FromGrinnaux(p.X, p.Y);

    private Vector3 AtWall(float degrees)
    {
        var at = AtBearing(degrees, WallRadius);
        return V(at.X, at.Y);
    }

    private Vector3 GAtBearing(float degrees, float radius) => G(AtBearing(degrees, radius));

    private static Vector2 AtBearing(float degrees, float radius)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        return new Vector2(sin * radius, -cos * radius);
    }

    private static float BearingOf(Vector2 local) => (MathF.Atan2(local.X, -local.Y) * 180f / MathF.PI + 360f) % 360f;

    private Vector3 HeadingOf(PartyRole role) =>
        heading.TryGetValue(role, out var spot) ? spot : world.Party.Get(role)?.Position ?? Vector3.Zero;

    private void FanOutEastOfVedrfolnir()
    {
        var roles = Enum.GetValues<PartyRole>().Where(r => !IsPierceOrLeap(r)).ToList();
        var from = roles.ToDictionary(r => r, r => state.ToVedrfolnir(HeadingOf(r)));
        var slots = FanOut(roles.Select(r => (r, BearingOf(from[r]))), DiveFanFirst, DiveFanLast, DiveFanGap).Values;
        fanBearing = WithoutCrossingPaths(from, slots, b => AtBearing(b, WallRadius), (_, _) => true);
    }

    private void FanOutUnmarkedForMercy()
    {
        var roles = Enum.GetValues<PartyRole>().Where(r => state.MarkerOf(r) is WrathMarker.Unmarked or WrathMarker.LiquidHeaven).ToList();
        var from = roles.ToDictionary(r => r, r => state.ToGrinnaux(HeadingOf(r)));
        var slots = FanOut(roles.Select(r => (r, BearingOf(from[r]))), MercyFanFirst, MercyFanLast, MercyFanGap).Values;
        fanBearing = WithoutCrossingPaths(from, slots, b => AtBearing(b, MercyFanRadius),
            (role, bearing) => role != state.LiquidHeaven || CanDropLiquidHeavenAt(AtBearing(bearing, MercyFanRadius)));
    }

    private bool IsHumanDriven(PartyRole role) =>
        world.Party.Get(role) is { } member && member.IsAlive() && !world.Party.IsBotDriven(member);

    private Dictionary<PartyRole, float>? diveFanAfterRoom;
    private Dictionary<PartyRole, float>? mercyFanAfterRoom;

    private Vector3? MakeRoomOnTheWall(PartyRole role)
    {
        if (IsPierceOrLeap(role) || !fanBearing.ContainsKey(role)) return null;
        if (role == FirstInFan()) diveFanAfterRoom = RoomAroundHumans(p => state.ToVedrfolnir(p), WallRadius, DiveFanFirst, DiveFanLast, DiveFanGap, DiveFanTightest, DiveFanStretch, (_, _) => true);
        return MovedForRoom(role, diveFanAfterRoom, b => { var at = AtBearing(b, WallRadius); return V(at.X, at.Y); });
    }

    private Vector3? MakeRoomForMercy(PartyRole role)
    {
        if (!fanBearing.ContainsKey(role) || state.MarkerOf(role) is not (WrathMarker.Unmarked or WrathMarker.LiquidHeaven)) return null;
        if (role == FirstInFan()) mercyFanAfterRoom = RoomAroundHumans(p => state.ToGrinnaux(p), MercyFanRadius, MercyFanFirst, MercyFanLast, MercyFanGap, MercyFanTightest, MercyFanStretch,
            (r, bearing) => r != state.LiquidHeaven || CanDropLiquidHeavenAt(AtBearing(bearing, MercyFanRadius)));
        return MovedForRoom(role, mercyFanAfterRoom, b => GAtBearing(b, MercyFanRadius));
    }

    private static float AroundTheFan(float bearing, float first, float last)
    {
        var middle = (first + last) / 2f;
        return middle + ((bearing - middle + 540f) % 360f - 180f);
    }

    private PartyRole FirstInFan() => fanBearing.Keys.Min();

    private Vector3? MovedForRoom(PartyRole role, Dictionary<PartyRole, float>? room, Func<float, Vector3> spotAt)
    {
        if (IsHumanDriven(role) || room == null || !room.TryGetValue(role, out var bearing)) return null;
        if (MathF.Abs(bearing - fanBearing[role]) < WorthMovingFor) return null;
        fanBearing[role] = bearing;
        return spotAt(bearing);
    }

    private Dictionary<PartyRole, float> RoomAroundHumans(Func<Vector3, Vector2> toLocal, float radius, float first, float last, float gap,
        float tightest, float stretch, Func<PartyRole, float, bool> fits)
    {
        var settled = new Dictionary<PartyRole, float>();
        foreach (var role in fanBearing.Keys.Where(IsHumanDriven))
            if (world.Party.Get(role) is { } human && toLocal(human.Position) is var local && local.Length() >= radius * SettledShare)
                settled[role] = AroundTheFan(BearingOf(local), first, last);
        if (settled.Count == 0) return new(fanBearing);
        var bots = fanBearing.Keys.Where(r => !settled.ContainsKey(r)).OrderBy(r => fanBearing[r]).ThenBy(r => r).ToList();
        var humans = settled.Values.OrderBy(b => b).ToArray();
        var room = new Dictionary<PartyRole, float>(settled);
        foreach (var (span, lo0, hi0) in Spacings(gap, tightest).SelectMany(span => new[] { (span, first, last), (span, first - stretch, last + stretch) }))
        {
            Dictionary<PartyRole, float>? best = null;
            var bestCost = float.MaxValue;
            foreach (var split in Splits(bots.Count, humans.Length + 1))
            {
                var placed = new Dictionary<PartyRole, float>();
                var cost = 0f;
                var next = 0;
                var ok = true;
                for (var gapIndex = 0; gapIndex <= humans.Length && ok; gapIndex++)
                {
                    var group = bots.Skip(next).Take(split[gapIndex]).ToList();
                    next += group.Count;
                    if (group.Count == 0) continue;
                    var lo = MathF.Max(lo0, gapIndex == 0 ? lo0 : humans[gapIndex - 1] + span);
                    var hi = MathF.Min(hi0, gapIndex == humans.Length ? hi0 : humans[gapIndex] - span);
                    if (hi < lo || (group.Count - 1) * span > hi - lo + 1e-3f) { ok = false; break; }
                    foreach (var (role, bearing) in FanOut(group.Select(r => (r, fanBearing[r])), lo, hi, span))
                    {
                        if (!fits(role, bearing)) { ok = false; break; }
                        placed[role] = bearing;
                        cost += MathF.Abs(bearing - fanBearing[role]);
                    }
                }
                if (!ok || cost >= bestCost) continue;
                bestCost = cost;
                best = placed;
            }
            if (best == null) continue;
            foreach (var (role, bearing) in best) room[role] = bearing;
            return room;
        }
        return new(fanBearing);
    }

    private static IEnumerable<float> Spacings(float gap, float tightest)
    {
        for (var span = gap; span > tightest; span -= 1f) yield return span;
        yield return tightest;
    }

    private static IEnumerable<int[]> Splits(int total, int parts)
    {
        if (parts == 1)
        {
            yield return [total];
            yield break;
        }
        for (var first = 0; first <= total; first++)
            foreach (var rest in Splits(total - first, parts - 1))
                yield return [first, .. rest];
    }

    private static Dictionary<PartyRole, float> WithoutCrossingPaths(Dictionary<PartyRole, Vector2> from, IEnumerable<float> slots,
        Func<float, Vector2> spotOf, Func<PartyRole, float, bool> fits)
    {
        var roles = from.Keys.OrderBy(r => r).ToArray();
        var bearings = slots.OrderBy(b => b).ToArray();
        Dictionary<PartyRole, float>? best = null;
        var bestLength = float.MaxValue;
        foreach (var order in Permutations(bearings.Length))
        {
            var length = 0f;
            var ok = true;
            for (var i = 0; i < roles.Length && ok; i++)
            {
                ok = fits(roles[i], bearings[order[i]]);
                length += Vector2.Distance(from[roles[i]], spotOf(bearings[order[i]]));
            }
            if (!ok || length >= bestLength - 1e-4f) continue;
            bestLength = length;
            best = roles.Select((r, i) => (r, bearings[order[i]])).ToDictionary(e => e.r, e => e.Item2);
        }
        return best ?? roles.Select((r, i) => (r, bearings[i])).ToDictionary(e => e.r, e => e.Item2);
    }

    private static IEnumerable<int[]> Permutations(int n)
    {
        var order = Enumerable.Range(0, n).ToArray();
        while (true)
        {
            yield return (int[])order.Clone();
            var i = n - 2;
            while (i >= 0 && order[i] >= order[i + 1]) i--;
            if (i < 0) yield break;
            var j = n - 1;
            while (order[j] <= order[i]) j--;
            (order[i], order[j]) = (order[j], order[i]);
            Array.Reverse(order, i + 1, n - i - 1);
        }
    }

    private static Dictionary<PartyRole, float> FanOut(IEnumerable<(PartyRole Role, float Bearing)> from, float first, float last, float gap)
    {
        var middle = (first + last) / 2f;
        var halfWidth = (last - first) / 2f;
        var wanted = from
            .Select(e => (e.Role, At: middle + ((e.Bearing - middle + 540f) % 360f - 180f) / 180f * halfWidth))
            .OrderBy(e => e.At).ThenBy(e => e.Role)
            .ToList();
        var at = wanted.Select(e => Math.Clamp(e.At, first, last)).ToArray();
        for (var i = 1; i < at.Length; i++) at[i] = MathF.Max(at[i], at[i - 1] + gap);
        if (at.Length > 0) at[^1] = MathF.Min(at[^1], last);
        for (var i = at.Length - 2; i >= 0; i--) at[i] = MathF.Min(at[i], at[i + 1] - gap);
        return wanted.Select((e, i) => (e.Role, at[i])).ToDictionary(e => e.Role, e => e.Item2);
    }

    private bool IsPierceOrLeap(PartyRole role) =>
        role == state.SkywardLeap || role == state.IgnasseTether || role == state.VellguineTether;

    private Vector3? SpreadBeforeTheDive(PartyRole role)
    {
        if (role == state.SkywardLeap) return AtWall(315f - 4 * Notch);
        if (role == state.IgnasseTether) return AtWall(225f - 4 * Notch);
        if (role == state.VellguineTether) return AtWall(135f + 4 * Notch);
        var east = AtBearing(fanBearing[role], WallRadius);
        return V(east.X, east.Y);
    }

    private Vector3? SpreadForMercy(PartyRole role)
    {
        if (role == state.SkywardLeap) return V(-14f, -13f);
        if (role == state.IgnasseTether) return V(-15f, 8f);
        if (role == state.VellguineTether) return V(-17f, 0f);
        if (role == state.Cauterize) return G(new Vector2(0f, 18f));
        return GAtBearing(fanBearing[role], MercyFanRadius);
    }

    private bool IsFreeAfterMercy(PartyRole role) =>
        role != state.AltarFlare && role != state.LiquidHeaven && role != state.Cauterize;

    private Vector3 FinalSpot(PartyRole role)
    {
        if (!state.Thunderstruck.Contains(role)) return G(Stack);
        var left = state.Thunderstruck.Contains(state.AltarFlare)
            ? state.AltarFlare
            : state.Thunderstruck.Min();
        return G(role == left ? ThunderLeft : ThunderRight);
    }

    private static bool CanDropLiquidHeavenAt(Vector2 p) =>
        Vector2.Distance(p, Grinnaux) >= SafeCircle + PuddleClear && p.Length() <= ArenaReach && p.X >= LiquidHeavenSideX;

    private static bool CanDropAltarFlareAt(Vector2 p) =>
        Vector2.Distance(p, Grinnaux) >= SafeCircle + AltarFlareRadius + 0.5f && p.Length() <= ArenaReach;

    private static bool CanDropAltarFlareClearOfTheParty(Vector2 p) =>
        new[] { Stack, ThunderLeft, ThunderRight }.All(spot => Vector2.Distance(p, spot) >= AltarFlareClear + 0.5f)
        && p.Length() <= ArenaReach;

    private Vector2 FinalSpotOf(PartyRole role) => state.ToGrinnaux(FinalSpot(role));

    private Vector2[] StutterStepsOfLiquidHeaven()
    {
        if (liquidHeavenRoute != null) return liquidHeavenRoute;
        var start = state.ToGrinnaux(HeadingOf(state.LiquidHeaven));
        var final = FinalSpotOf(state.LiquidHeaven);
        var leaves = LiquidHeavenDrops.Select(t => t + LeaveAfterDrop).ToArray();
        liquidHeavenRoute = StutterSteps(start, final, LiquidHeavenDrops, leaves, CanDropLiquidHeavenAt, PuddleClear,
            route => OutOfArmedPuddles(Walk(route, leaves), route) && InSafetyInTime(Walk(route, leaves))) ?? [start, .. LiquidHeavenDrops.Skip(1).Select(_ => start), final];
        return liquidHeavenRoute;
    }

    private Vector2[] StutterStepsOfAltarFlare()
    {
        if (altarFlareRoute != null) return altarFlareRoute;
        var liquidHeaven = StutterStepsOfLiquidHeaven();
        var liquidHeavenWalk = Walk(liquidHeaven, LiquidHeavenDrops.Select(t => t + LeaveAfterDrop).ToArray());
        var start = state.ToGrinnaux(HeadingOf(state.AltarFlare));
        var final = FinalSpotOf(state.AltarFlare);
        var leaves = Enumerable.Range(0, AltarFlareDrops.Length).Select(AltarFlareLeaves).ToArray();
        var others = new List<Func<float, Vector2>> { liquidHeavenWalk };
        if (state.Cauterize != state.AltarFlare)
            others.Add(Walk([new Vector2(0f, 18f), FinalSpotOf(state.Cauterize)], [CauterizeBaitLeaves]));
        bool Safe(Vector2[] route)
        {
            var walk = Walk(route, leaves);
            return ClearOfAltarFlares(route, others.Append(walk)) && OutOfArmedPuddles(walk, liquidHeaven) && InSafetyInTime(walk);
        }
        altarFlareRoute = StutterSteps(start, final, AltarFlareDrops, leaves, CanDropAltarFlareAt, 0f, Safe)
            ?? StutterSteps(start, final, AltarFlareDrops, leaves, CanDropAltarFlareClearOfTheParty, 0f, Safe)
            ?? [start, .. AltarFlareDrops.Skip(1).Select(_ => start), final];
        return altarFlareRoute;
    }

    private static Vector2[]? StutterSteps(Vector2 start, Vector2 final, float[] drops, float[] leaves, Func<Vector2, bool> canDrop,
        float stepClear, Func<Vector2[], bool> safe)
    {
        var beam = new List<Vector2[]> { new[] { start } };
        for (var drop = 1; drop < drops.Length; drop++)
        {
            var reach = RunSpeed * (drops[drop] - leaves[drop - 1]) - 1f;
            var next = new List<Vector2[]>();
            foreach (var route in beam)
            {
                var at = route[^1];
                for (var angle = 0; angle < 360; angle += 15)
                foreach (var share in new[] { 0f, 0.3f, 0.55f, 0.8f, 1f })
                {
                    if (share == 0f && angle > 0) continue;
                    var step = MathF.Max(reach * share, MathF.Min(stepClear, reach));
                    var (sin, cos) = MathF.SinCos(angle * MathF.PI / 180f);
                    var to = at + new Vector2(sin, cos) * step;
                    if (!canDrop(to) || route.Any(p => Vector2.Distance(p, to) < stepClear)) continue;
                    next.Add([.. route, to]);
                }
            }
            beam = next.GroupBy(r => (MathF.Round(r[^1].X), MathF.Round(r[^1].Y))).Select(g => g.First())
                .OrderBy(r => Vector2.Distance(r[^1], final)).Take(BeamWidth).ToList();
        }
        return beam.Select(r => (Vector2[])[.. r, final]).FirstOrDefault(safe);
    }

    private static Func<float, Vector2> Walk(Vector2[] route, float[] leaves) => t =>
    {
        var at = route[0];
        for (var leg = 0; leg < route.Length - 1 && leg < leaves.Length; leg++)
        {
            if (t <= leaves[leg]) return at;
            var toward = route[leg + 1] - at;
            var length = toward.Length();
            var walked = RunSpeed * (t - leaves[leg]);
            if (walked < length) return at + toward / length * walked;
            at = route[leg + 1];
        }
        return at;
    };

    private static bool OutOfArmedPuddles(Func<float, Vector2> walk, Vector2[] liquidHeavenRoute)
    {
        for (var t = LiquidHeavenDrops[0]; t < EmptyDimensionResolves; t += 0.1f)
            for (var drop = 0; drop < LiquidHeavenDrops.Length; drop++)
                if (t >= LiquidHeavenDrops[drop] + PuddleArms && Vector2.Distance(walk(t), liquidHeavenRoute[drop]) < PuddleClear)
                    return false;
        return true;
    }

    private static bool InSafetyInTime(Func<float, Vector2> walk)
    {
        for (var t = CauterizeResolves - 0.15f; t <= CauterizeResolves + 0.1f; t += 0.05f)
            foreach (var dragon in SideDragons)
            {
                var aim = Vector2.Normalize(CauterizeBait - dragon);
                var from = walk(t) - dragon;
                var along = Vector2.Dot(from, aim);
                var across = MathF.Abs(from.X * aim.Y - from.Y * aim.X);
                if (along > -1f && along < CauterizeLength + 1f && across < CauterizeHalfWidth + 1f) return false;
            }
        for (var t = EmptyDimensionResolves - 0.1f; t <= EmptyDimensionResolves + 0.1f; t += 0.05f)
            if (Vector2.Distance(walk(t), Grinnaux) > SafeCircle - 0.8f) return false;
        return true;
    }

    private static bool ClearOfAltarFlares(Vector2[] route, IEnumerable<Func<float, Vector2>> walks)
    {
        var all = walks.ToList();
        for (var drop = 0; drop < AltarFlareDrops.Length; drop++)
            for (var t = AltarFlareDrops[drop] + AltarFlareResolves - 0.4f; t <= AltarFlareDrops[drop] + AltarFlareResolves + 0.2f; t += 0.05f)
                if (all.Any(walk => Vector2.Distance(walk(t), route[drop]) < AltarFlareClear))
                    return false;
        return true;
    }

    private IAiMove ByRole(Func<PartyRole, Vector3?> at) =>
        AiMove.Create(Enum.GetValues<PartyRole>().Select(role =>
        {
            if (at(role) is not { } p) return (Vector2?)null;
            heading[role] = p;
            return new Vector2(p.X, p.Z);
        }).ToArray()).NaturalOrder();
}

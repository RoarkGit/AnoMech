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
    private static readonly (float From, float Until) DiveFanAdjusts = (14.0f, 16.5f);
    private static readonly (float From, float Until) MercyFanAdjusts = (19.85f, 23.5f);
    private const float SettledShare = 0.8f;
    private const float StandingStill = 0.5f;
    private const float RestAfterMoving = 1.0f;
    private const float FurthestSlide = 30f;
    private const float DiveFanTightest = 6f;
    private const float DiveFanStretch = 12f;
    private const float MercyConeClear = 19f;
    private const float CleaveNeedsReach = 4f;
    private const float MercyFanStretch = 15f;
    private const float EndgameFrom = 25.05f;
    private const float EndgameUntil = 34f;
    private const float EndgameEvery = 0.2f;
    private const float ChainLightningLands = 32.29f;
    private const float ChainLightningClear = 6f;
    private const float InsideSafeCircle = SafeCircle - 0.8f;
    private const float HazardMargin = 0.8f;
    private const float PuddleLifetime = 11.7f;
    private const float GridStep = 0.5f;
    private const float DodgeReach = 14f;
    private const int StackCandidates = 40;
    private const float WorthReplanningFor = 0.4f;
    private const float HumansSettleBy = 30f;

    private DsrP5WrathState state = null!;
    private SimWorld world = null!;
    private readonly Dictionary<PartyRole, Vector3> heading = new();
    private Dictionary<PartyRole, float> fanBearing = new();
    private Vector2[]? liquidHeavenRoute;
    private Vector2[]? altarFlareRoute;
    private readonly List<Hazard> hazards = new();
    private Dictionary<PartyRole, Vector2> endgame = new();

    private sealed record Hazard(Vector2 Center, float Radius, float From, float Until, bool Flare);

    public void Run(DsrP5WrathState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        heading.Clear();
        lastSeen.Clear();
        stillFor.Clear();
        movedForRoomAt.Clear();
        hazards.Clear();
        endgame = new();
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

        foreach (var drop in AltarFlareDrops) world.Events.Add(drop, () => RememberDrop(state.AltarFlare, drop + AltarFlareResolves, true));
        foreach (var drop in LiquidHeavenDrops) world.Events.Add(drop, () => RememberDrop(state.LiquidHeaven, drop + PuddleArms, false));
        for (var t = EndgameFrom; t <= EndgameUntil; t += EndgameEvery)
        {
            var at = t;
            ai.Move(t, () => ByRole(PlanAroundHazards(at)), jitter: 0f);
        }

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

    private readonly Dictionary<PartyRole, Vector3> lastSeen = new();
    private readonly Dictionary<PartyRole, float> movedForRoomAt = new();

    private Vector3? MakeRoomOnTheWall(PartyRole role)
    {
        if (IsPierceOrLeap(role) || !fanBearing.ContainsKey(role)) return null;
        return SlideAwayFromSettledPlayers(role, p => state.ToVedrfolnir(p), WallRadius, DiveFanFirst - DiveFanStretch, DiveFanLast + DiveFanStretch,
            DiveFanTightest, (_, _) => true, b => { var at = AtBearing(b, WallRadius); return V(at.X, at.Y); });
    }

    private Vector3? MakeRoomForMercy(PartyRole role)
    {
        if (!fanBearing.ContainsKey(role) || state.MarkerOf(role) is not (WrathMarker.Unmarked or WrathMarker.LiquidHeaven)) return null;
        var now = world.Events.Elapsed;
        if (role == fanBearing.Keys.Min()) RememberWherePlayersStand();
        if (IsHumanDriven(role)) return null;
        if (movedForRoomAt.TryGetValue(role, out var moved) && now - moved < RestAfterMoving) return null;
        var players = Enum.GetValues<PartyRole>()
            .Where(r => r != role && IsHumanDriven(r) && stillFor.TryGetValue(r, out var still) && still)
            .Select(r => world.Party.Get(r)!.Position)
            .Where(p => FromThordan(p).Length() >= CleaveNeedsReach)
            .Select(p => ConeBearing(p)).ToList();
        var bots = fanBearing.Where(e => e.Key != role && !IsHumanDriven(e.Key)).Select(e => ConeBearing(GAtBearing(e.Value, MercyFanRadius))).ToList();
        var mine = fanBearing[role];
        bool ClearOf(IEnumerable<float> others, float b) => others.All(o => ConeGap(o, ConeBearing(GAtBearing(b, MercyFanRadius))) >= MercyConeClear);
        if (ClearOf(players, mine) && ClearOf(bots, mine)) return null;
        bool InFan(float b) => b >= MercyFanFirst - MercyFanStretch && b <= MercyFanLast + MercyFanStretch
            && (role != state.LiquidHeaven || CanDropLiquidHeavenAt(AtBearing(b, MercyFanRadius)));
        var mineFromThordan = ConeBearing(GAtBearing(mine, MercyFanRadius));
        var crowder = players.Concat(bots).Where(o => ConeGap(o, mineFromThordan) < MercyConeClear).MinBy(o => ConeGap(o, mineFromThordan));
        var awayUp = crowder is { } c
            ? ConeGap(c, ConeBearing(GAtBearing(mine + 1f, MercyFanRadius))) >= ConeGap(c, mineFromThordan)
            : mine >= (MercyFanFirst + MercyFanLast) / 2f;
        foreach (var free in new Func<float, bool>[] { b => ClearOf(players, b) && ClearOf(bots, b), b => ClearOf(players, b) && ClearOf(crowder is { } c2 ? [c2] : [], b) })
            for (var slide = 1f; slide <= FurthestSlide; slide += 1f)
                foreach (var b in awayUp ? new[] { mine + slide, mine - slide } : new[] { mine - slide, mine + slide })
                {
                    if (!InFan(b) || !free(b)) continue;
                    fanBearing[role] = b;
                    movedForRoomAt[role] = now;
                    return GAtBearing(b, MercyFanRadius);
                }
        return null;
    }

    private Vector2 FromThordan(Vector3 world) => new(world.X, world.Z);

    private float ConeBearing(Vector3 world) => MathF.Atan2(world.Z, world.X) * 180f / MathF.PI;

    private static float SignedConeGap(float from, float to) => (to - from + 540f) % 360f - 180f;

    private static float ConeGap(float a, float b) => MathF.Abs(SignedConeGap(a, b));

    private Vector3? SlideAwayFromSettledPlayers(PartyRole role, Func<Vector3, Vector2> toLocal, float radius, float first, float last, float tightest,
        Func<PartyRole, float, bool> fits, Func<float, Vector3> spotAt)
    {
        var now = world.Events.Elapsed;
        if (role == fanBearing.Keys.Min()) RememberWherePlayersStand();
        if (IsHumanDriven(role)) return null;
        if (movedForRoomAt.TryGetValue(role, out var moved) && now - moved < RestAfterMoving) return null;
        var middle = (first + last) / 2f;
        var settled = fanBearing.Keys.Where(r => r != role && IsSettledPlayer(r, toLocal, radius))
            .Select(r => AroundTheFan(BearingOf(toLocal(world.Party.Get(r)!.Position)), first, last)).ToList();
        var mine = fanBearing[role];
        var bots = fanBearing.Where(e => e.Key != role && !IsHumanDriven(e.Key)).Select(e => e.Value).ToList();
        if (settled.All(h => MathF.Abs(h - mine) >= tightest) && bots.All(o => MathF.Abs(o - mine) >= tightest - 0.5f)) return null;
        bool ClearOfPlayers(float b) => b >= first && b <= last && fits(role, b) && settled.All(h => MathF.Abs(h - b) >= tightest);
        bool ClearOfBots(float b) => bots.All(o => MathF.Abs(o - b) >= tightest);
        var crowder = Crowding(mine, settled.Concat(bots), tightest) ?? middle;
        foreach (var free in new Func<float, bool>[] { b => ClearOfPlayers(b) && ClearOfBots(b), b => ClearOfPlayers(b) && MathF.Abs(b - crowder) >= tightest })
            for (var slide = 1f; slide <= FurthestSlide; slide += 1f)
                foreach (var b in AwayFrom(crowder, mine, slide))
                {
                    if (!free(b)) continue;
                    fanBearing[role] = b;
                    movedForRoomAt[role] = now;
                    return spotAt(b);
                }
        return null;
    }

    private static float? Crowding(float mine, IEnumerable<float> others, float tightest) =>
        others.Where(o => MathF.Abs(o - mine) < tightest).Select(o => (float?)o).MinBy(o => MathF.Abs(o!.Value - mine));

    private static float[] AwayFrom(float crowder, float mine, float slide) =>
        mine >= crowder ? [mine + slide, mine - slide] : [mine - slide, mine + slide];

    private void RememberWherePlayersStand()
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if (world.Party.Get(role) is { } member)
            {
                if (lastSeen.TryGetValue(role, out var before)) stillFor[role] = Vector3.Distance(before, member.Position) <= StandingStill;
                lastSeen[role] = member.Position;
            }
    }

    private readonly Dictionary<PartyRole, bool> stillFor = new();

    private bool IsSettledPlayer(PartyRole role, Func<Vector3, Vector2> toLocal, float radius) =>
        IsHumanDriven(role) && stillFor.TryGetValue(role, out var still) && still
        && toLocal(world.Party.Get(role)!.Position).Length() >= radius * SettledShare;

    private static float AroundTheFan(float bearing, float first, float last)
    {
        var middle = (first + last) / 2f;
        return middle + ((bearing - middle + 540f) % 360f - 180f);
    }

    private static Dictionary<PartyRole, float> WithoutCrossingPaths(Dictionary<PartyRole, Vector2> from, IEnumerable<float> slots,
        Func<float, Vector2> spotOf, Func<PartyRole, float, bool> fits)
    {
        var roles = from.Keys.OrderBy(r => r).ToArray();
        var bearings = slots.OrderBy(b => b).ToArray();
        if (bearings.Length == 0) return new();
        var middle = (bearings[0] + bearings[^1]) / 2f;
        var clockwise = roles.OrderBy(r => AroundTheFan(BearingOf(from[r]), middle, middle)).ThenBy(r => r).ToArray();
        if (clockwise.Select((r, i) => fits(r, bearings[i])).All(ok => ok))
            return clockwise.Select((r, i) => (r, bearings[i])).ToDictionary(e => e.r, e => e.Item2);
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

    private static bool CanDropLiquidHeavenOnEitherSide(Vector2 p) =>
        Vector2.Distance(p, Grinnaux) >= SafeCircle + PuddleClear && p.Length() <= ArenaReach;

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
                route => OutOfArmedPuddles(Walk(route, leaves), route) && InSafetyInTime(Walk(route, leaves)))
            ?? StutterSteps(start, final, LiquidHeavenDrops, leaves, CanDropLiquidHeavenOnEitherSide, PuddleClear,
                route => OutOfArmedPuddles(Walk(route, leaves), route) && InSafetyInTime(Walk(route, leaves)))
            ?? StutterSteps(start, final, LiquidHeavenDrops, leaves, CanDropLiquidHeavenOnEitherSide, PuddleClear,
                route => OutOfArmedPuddles(Walk(route, leaves), route))
            ?? StutterSteps(start, final, LiquidHeavenDrops, leaves, p => p.Length() <= ArenaReach, PuddleClear, _ => true)
            ?? [start, .. LiquidHeavenDrops.Skip(1).Select(_ => start), final];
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
            ?? StutterSteps(start, final, AltarFlareDrops, leaves, p => p.Length() <= ArenaReach, 0f, Safe)
            ?? StutterSteps(start, final, AltarFlareDrops, leaves, p => p.Length() <= ArenaReach, 0f,
                route => ClearOfAltarFlares(route, others.Append(Walk(route, leaves))) && OutOfArmedPuddles(Walk(route, leaves), liquidHeaven))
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

    private void RememberDrop(PartyRole dropper, float from, bool flare)
    {
        if (world.Party.Get(dropper) is not { } member || !member.IsAlive()) return;
        var at = state.ToGrinnaux(member.Position);
        hazards.Add(flare
            ? new Hazard(at, AltarFlareRadius, from, from, true)
            : new Hazard(at, PuddleRadius, from, from - PuddleArms + PuddleLifetime, false));
    }

    private bool IsSettledForEndgame(PartyRole role, float now)
    {
        if (world.Party.Get(role) is not { } member || !member.IsAlive() || !world.Party.IsBotDriven(member)) return false;
        if (role == state.AltarFlare && now < AltarFlareLeaves(AltarFlareDrops.Length - 1)) return false;
        if (role == state.LiquidHeaven && now < LiquidHeavenDrops[^1] + LeaveAfterDrop) return false;
        if (role == state.Cauterize && now < CauterizeBaitLeaves) return false;
        return true;
    }

    private Vector2 PositionOf(PartyRole role) => state.ToGrinnaux(world.Party.Get(role)!.Position);

    private Func<PartyRole, Vector3?> PlanAroundHazards(float now)
    {
        var bots = Enum.GetValues<PartyRole>().Where(r => IsSettledForEndgame(r, now)).ToList();
        if (bots.Count == 0) return _ => null;
        var plan = now < ChainLightningLands ? PlanInsideTheSafeCircle(bots, now) : DodgeTheLastFlares(bots, now);
        return role =>
        {
            if (!plan.TryGetValue(role, out var spot)) return null;
            var current = endgame.TryGetValue(role, out var held) ? held : state.ToGrinnaux(HeadingOf(role));
            if (Vector2.Distance(current, spot) < WorthReplanningFor) return null;
            endgame[role] = spot;
            return G(spot);
        };
    }

    private Dictionary<PartyRole, Vector2> PlanInsideTheSafeCircle(List<PartyRole> bots, float now)
    {
        var others = Enum.GetValues<PartyRole>()
            .Where(r => !bots.Contains(r) && world.Party.Get(r) is { } m && m.IsAlive() && (!IsHumanDriven(r) || now >= HumansSettleBy))
            .ToDictionary(r => r, r => IsHumanDriven(r) ? PositionOf(r) : state.ToGrinnaux(FinalSpot(r)));
        var thunderBots = bots.Where(state.Thunderstruck.Contains).OrderBy(r => r).ToList();
        var stackBots = bots.Except(thunderBots).ToList();
        var thunderOthers = others.Where(e => state.Thunderstruck.Contains(e.Key)).Select(e => e.Value).ToList();
        var grid = GridAround(Grinnaux, InsideSafeCircle).ToList();

        float Unsafe(PartyRole role, Vector2 spot)
        {
            var from = PositionOf(role);
            var inCircle = Vector2.Distance(WalkedBy(from, spot, now, EmptyDimensionResolves), Grinnaux) <= SafeCircle - 0.3f;
            return (Danger(from, spot, now, ChainLightningLands) + (inCircle ? 0f : 1f)) * 1000f;
        }
        Vector2 AtLightning(PartyRole role, Vector2 spot) => WalkedBy(PositionOf(role), spot, now, ChainLightningLands);
        float Crowding(Vector2 at, IEnumerable<Vector2> near) => near.Count(q => Vector2.Distance(at, q) < ChainLightningClear) * 500f;
        float Stay(PartyRole role, Vector2 spot) => Vector2.Distance(spot, endgame.TryGetValue(role, out var held) ? held : state.ToGrinnaux(HeadingOf(role)));

        float StackCost(Vector2 stack) =>
            stackBots.Sum(r => Unsafe(r, stack) + Crowding(AtLightning(r, stack), thunderOthers) + 0.5f * Stay(r, stack)) + Vector2.Distance(stack, Stack);

        var stackSpots = stackBots.Count == 0 ? new List<Vector2> { Stack } : grid.OrderBy(StackCost).Take(StackCandidates).ToList();

        Dictionary<PartyRole, Vector2>? best = null;
        var bestCost = float.MaxValue;
        foreach (var stack in stackSpots)
        {
            var plan = stackBots.ToDictionary(r => r, _ => stack);
            var cost = stackBots.Count == 0 ? 0f : StackCost(stack);
            var placed = new List<Vector2>(others.Values);
            placed.AddRange(stackBots.Select(r => AtLightning(r, stack)));
            foreach (var thunder in thunderBots)
            {
                var nominal = state.ToGrinnaux(FinalSpot(thunder));
                float ThunderCost(Vector2 p) => Unsafe(thunder, p) + Crowding(AtLightning(thunder, p), placed)
                    + Vector2.Distance(p, nominal) + 0.5f * Stay(thunder, p);
                var spot = grid.MinBy(ThunderCost);
                cost += ThunderCost(spot);
                plan[thunder] = spot;
                placed.Add(AtLightning(thunder, spot));
            }
            if (cost >= bestCost) continue;
            bestCost = cost;
            best = plan;
        }
        return best ?? new();
    }

    private static Vector2 WalkedBy(Vector2 from, Vector2 to, float now, float when)
    {
        var length = Vector2.Distance(from, to);
        return length < 1e-3f ? to : from + (to - from) / length * MathF.Min(length, RunSpeed * MathF.Max(0f, when - now));
    }

    private Dictionary<PartyRole, Vector2> DodgeTheLastFlares(List<PartyRole> bots, float now)
    {
        var plan = new Dictionary<PartyRole, Vector2>();
        var grid = GridAround(Grinnaux, DodgeReach).Where(p => p.Length() <= ArenaReach).ToList();
        foreach (var role in bots)
        {
            var from = PositionOf(role);
            var held = endgame.TryGetValue(role, out var h) ? h : state.ToGrinnaux(HeadingOf(role));
            if (Danger(from, held, now, float.MaxValue) == 0f) continue;
            plan[role] = grid.MinBy(p => Danger(from, p, now, float.MaxValue) * 1000f + Vector2.Distance(p, from));
        }
        return plan;
    }

    private float Danger(Vector2 from, Vector2 to, float now, float horizon)
    {
        var length = Vector2.Distance(from, to);
        Vector2 At(float t) => length < 1e-3f ? to : from + (to - from) / length * MathF.Min(length, RunSpeed * MathF.Max(0f, t - now));
        var danger = 0f;
        foreach (var hazard in hazards)
        {
            if (hazard.Until < now || hazard.From > horizon) continue;
            var reach = hazard.Radius + HazardMargin;
            if (hazard.Flare)
            {
                if (Vector2.Distance(At(hazard.From), hazard.Center) < reach) danger += 1f;
                continue;
            }
            if (Vector2.Distance(to, hazard.Center) < reach) danger += 1f;
            var armed = MathF.Max(hazard.From, now);
            if (armed < now + length / RunSpeed && DistanceToSegment(hazard.Center, At(armed), to) < hazard.Radius + 0.3f) danger += 1f;
        }
        return danger;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var t = ab.LengthSquared() < 1e-6f ? 0f : Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f);
        return Vector2.Distance(p, a + ab * t);
    }

    private static IEnumerable<Vector2> GridAround(Vector2 center, float radius)
    {
        for (var x = -radius; x <= radius; x += GridStep)
            for (var y = -radius; y <= radius; y += GridStep)
                if (x * x + y * y <= radius * radius) yield return center + new Vector2(x, y);
    }

    private IAiMove ByRole(Func<PartyRole, Vector3?> at) =>
        AiMove.Create(Enum.GetValues<PartyRole>().Select(role =>
        {
            if (at(role) is not { } p) return (Vector2?)null;
            heading[role] = p;
            return new Vector2(p.X, p.Z);
        }).ToArray()).NaturalOrder();
}

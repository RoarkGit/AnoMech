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
        + "Altar Flare's target loops the left side, Liquid Heaven's the right; stack on Ser Grinnaux, Thunderstruck either side behind him";

    private static readonly Vector2 Stack = new(0f, -5f);
    private static readonly Vector2 ThunderLeft = new(-3.5f, -12.5f);
    private static readonly Vector2 ThunderRight = new(3.5f, -12.5f);
    private const float DiveFanFirst = 64f;
    private const float DiveFanLast = 116f;
    private const float DiveFanGap = 12f;
    private const float DiveFanRadius = 18f;
    private const float MercyFanFirst = 28f;
    private const float MercyFanLast = 103f;
    private const float MercyFanGap = 22f;
    private const float MercyFanRadius = 14f;
    private static readonly Vector2[] LiquidHeavenRoute = [new(11.5f, 8f), new(15f, 4f), new(14.5f, -1f), new(12.5f, -5f), new(9f, -8.5f)];
    private static readonly float[] LiquidHeavenMoves = [25.02f, 26.18f, 27.34f, 28.50f];
    private static readonly float[] AltarFlareMoves = [25.00f, 26.47f, 27.97f];
    private const float CauterizeBaitLeaves = 25.86f;
    private const float AltarFlareRouteEnds = 29.47f;
    private const float LiquidHeavenRouteEnds = 29.66f;

    private DsrP5WrathState state = null!;
    private SimWorld world = null!;
    private readonly Dictionary<PartyRole, Vector3> heading = new();
    private Dictionary<PartyRole, float> fanBearing = new();

    public void Run(DsrP5WrathState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        heading.Clear();
        fanBearing = new();
        var ai = new AiManager(world);

        ai.Automarker(17.23f, MarkThunderstruck);
        ai.Automarker(32.29f, () => new());

        ai.Move(13.0f, () => { FanOutEastOfVedrfolnir(); return ByRole(SpreadBeforeTheDive); }, jitter: 0.8f);
        ai.Move(18.85f, () => { FanOutUnmarkedForMercy(); return ByRole(SpreadForMercy); }, jitter: 0.4f);
        ai.Move(25.00f, () => ByRole(role => IsFreeAfterMercy(role) ? FinalSpot(role) : null));
        ai.Move(CauterizeBaitLeaves, () => ByRole(role => role == state.Cauterize && role != state.AltarFlare ? FinalSpot(role) : null));

        for (var step = 0; step < AltarFlareMoves.Length; step++)
        {
            var next = step;
            var at = next == 0 && state.AltarFlare == state.Cauterize ? CauterizeBaitLeaves : AltarFlareMoves[next];
            ai.Move(at, () => ByRole(role => role == state.AltarFlare ? G(AltarFlareRoute()[next]) : null), jitter: 0f);
        }
        ai.Move(AltarFlareRouteEnds, () => ByRole(role => role == state.AltarFlare ? FinalSpot(role) : null), jitter: 0f);

        for (var step = 0; step < LiquidHeavenMoves.Length; step++)
        {
            var next = step + 1;
            ai.Move(LiquidHeavenMoves[step], () => ByRole(role => role == state.LiquidHeaven ? G(LiquidHeavenRoute[next]) : null), jitter: 0f);
        }
        ai.Move(LiquidHeavenRouteEnds, () => ByRole(role => role == state.LiquidHeaven ? FinalSpot(role) : null), jitter: 0f);
    }

    private Dictionary<PartyRole, Sign> MarkThunderstruck() =>
        new() { [state.Thunderstruck[0]] = Sign.Ignore1, [state.Thunderstruck[1]] = Sign.Ignore2 };

    private Vector3 V(float x, float z) => state.FromVedrfolnir(x, z);

    private Vector3 G(Vector2 p) => state.FromGrinnaux(p.X, p.Y);

    private Vector3 GAtBearing(float degrees, float radius) => G(AtBearing(degrees, radius));

    private static Vector2 AtBearing(float degrees, float radius)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        return new Vector2(sin * radius, -cos * radius);
    }

    private static float BearingOf(Vector2 local) => (MathF.Atan2(local.X, -local.Y) * 180f / MathF.PI + 360f) % 360f;

    private Vector3 HeadingOf(PartyRole role) =>
        heading.TryGetValue(role, out var spot) ? spot : world.Party.Get(role)?.Position ?? Vector3.Zero;

    private void FanOutEastOfVedrfolnir() =>
        fanBearing = FanOut(Enum.GetValues<PartyRole>().Where(r => !IsPierceOrLeap(r))
            .Select(r => (r, BearingOf(state.ToVedrfolnir(HeadingOf(r))))), DiveFanFirst, DiveFanLast, DiveFanGap);

    private void FanOutUnmarkedForMercy() =>
        fanBearing = FanOut(Enum.GetValues<PartyRole>().Where(r => state.MarkerOf(r) == WrathMarker.Unmarked)
            .Select(r => (r, BearingOf(state.ToGrinnaux(HeadingOf(r))))), MercyFanFirst, MercyFanLast, MercyFanGap);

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
        if (role == state.SkywardLeap) return V(-18f, -9f);
        if (role == state.IgnasseTether) return V(-9f, 18f);
        if (role == state.VellguineTether) return V(9f, 18f);
        var east = AtBearing(fanBearing[role], DiveFanRadius);
        return V(east.X, east.Y);
    }

    private Vector3? SpreadForMercy(PartyRole role)
    {
        if (role == state.SkywardLeap) return V(-14f, -13f);
        if (role == state.IgnasseTether) return V(-15f, 8f);
        if (role == state.VellguineTether) return V(-17f, 0f);
        if (role == state.Cauterize) return G(new Vector2(0f, 18f));
        if (role == state.LiquidHeaven) return G(LiquidHeavenRoute[0]);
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

    private Vector2[] AltarFlareRoute() => (state.MarkerOf(state.AltarFlare), state.GrinnauxOnVedrfolnirSide) switch
    {
        (WrathMarker.SkywardLeap, true) => [new(-16f, -4f), new(-12f, 4f), new(-11f, -5f)],
        (WrathMarker.SkywardLeap, false) => [new(-6f, 11f), new(-12f, 4f), new(-14f, -2f)],
        (WrathMarker.IgnasseTether, true) => [new(-7f, 8f), new(-13f, 1f), new(-14f, -5f)],
        (WrathMarker.IgnasseTether, false) => [new(-18f, 0f), new(-16f, 8f), new(-10f, 1f)],
        (WrathMarker.VellguineTether, _) => [new(-12f, 7f), new(-4f, 11f), new(-8f, 3f)],
        _ => [new(-1f, 15f), new(-7f, 8f), new(-13f, 1f)],
    };

    private IAiMove ByRole(Func<PartyRole, Vector3?> at) =>
        AiMove.Create(Enum.GetValues<PartyRole>().Select(role =>
        {
            if (at(role) is not { } p) return (Vector2?)null;
            heading[role] = p;
            return new Vector2(p.X, p.Z);
        }).ToArray()).NaturalOrder();
}

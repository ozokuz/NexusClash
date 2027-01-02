using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the Breaker Fields for the parity screenshot set (see <see cref="ParityShotStaging"/>): a base by day, heaps from near by with a piece taken out, each kind of wreck and Deposit in a row, rings in a
/// Storm with one wreck on its way down, and the whole of the Map.
/// </summary>
internal static class BreakerFieldsStaging
{
    public const string ShotPrefix = "hud_breaker_fields_";
    public const string BaseShot = ShotPrefix + "base";
    public const string HudShot = ShotPrefix + "play";
    public const string HeapsShot = ShotPrefix + "heaps";
    public const string GoodsShot = ShotPrefix + "goods";
    public const string FallShot = ShotPrefix + "fall";
    public const string MapShot = ShotPrefix + "map";

    public static readonly string[] Shots = [BaseShot, HudShot, HeapsShot, GoodsShot, FallShot, MapShot];

    private const int MapSeed = 309841;

    /// <summary>How long it takes for the light and the air of a phase to be all there, in seconds.</summary>
    private const float SettleSeconds = 6f;

    /// <summary>How many metres one notch of the wheel moves the camera.</summary>
    private const float ZoomStep = 3f;

    /// <summary>A base as it stands after a while, in metres from the HQ, each where there is room nearest to that.</summary>
    private static readonly (string Building, float X, float Z)[] _base =
    [
        ("metal_salvage_station", -7f, -5f), ("parts_salvage_station", 7f, -5f), ("purifier", 9f, 3f), ("house", -6f, -11f), ("house", 6f, -11f), ("depot", -9f, 2f), ("barracks", 0f, 10f), ("sawmill", 14f, -4f), ("infirmary", -14f, -6f),
    ];

    /// <summary>Who stands about there.</summary>
    private static readonly (string Unit, float X, float Z)[] _people =
    [
        ("human_worker", 3f, -6f), ("human_worker", 4f, -7f), ("human_worker", -3f, -7f), ("human_worker", -4f, 5f), ("guard", 2f, 5f), ("guard", 3.2f, 5.2f), ("guard", 4.4f, 5f), ("mage", 3f, 6.4f),
    ];

    /// <summary>The Deposits that lie there from the start.</summary>
    private static readonly string[] _deposits = ["metal", "parts", "wood", "crystal", "stone", "salt", "foul_water", "gas"];

    /// <summary>Has the next match scene play Long Combined there.</summary>
    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { Environment = new DefinitionId("breaker_fields"), MapSeed = MapSeed }, LongCombinedStaging.Mode);
        SceneRoutes.EventSeed = 3;
        LongCombinedStaging.Play(settings with { Factions = [new DefinitionId("elarans"), new DefinitionId("clankers")] });
    }

    /// <summary>Stages <paramref name="shotId"/> in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        if (shotId != HudShot && !arena.FogOfWar.IsFullMapRevealEnabled)
        {
            arena.FogOfWar.ToggleFullMapReveal();
        }

        (Vector3 at, float distance) = shotId switch
        {
            BaseShot or HudShot => (StageBase(arena), 44f),
            HeapsShot => (StageHeaps(arena), 26f),
            GoodsShot => (StageGoods(match, arena.PlayerHq.GlobalPosition), 30f),
            FallShot => (StageFall(match, arena.PlayerHq.GlobalPosition), 40f),
            _ => (Vector3.Zero, 44f),
        };
        RtsCameraController camera = arena.CameraController;
        camera.ApplyZoomDelta((camera.CurrentZoomDistance - distance) / ZoomStep);
        return at;
    }

    /// <summary>Brings the light and the air up to date, and hides the HUD where the shot isn't of it.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.StormWeather!.Advance(SettleSeconds);
        nav.Hud!.Visible = shotId == HudShot;
        if (shotId == MapShot)
        {
            WorldLookStaging.LookFromHighUp(nav);
        }
    }

    private static Vector3 StageBase(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        FreeGround room = new(arena);
        foreach ((string building, float x, float z) in _base)
        {
            DefinitionId type = new(building);
            if (room.Near(hq + new Vector3(x, 0f, z), match.Config.GetBuildingFootprint(type)) is Vector3 at)
            {
                EntityId added = MatchStaging.AddFinished(match, SideId.Cyan, type, at);
                if (building.EndsWith("_salvage_station", StringComparison.Ordinal))
                {
                    MatchStaging.AddGoods(match, added, StoreRole.OutTray, [new GoodAmount(new DefinitionId(building[..^"_salvage_station".Length]), 12)]);
                }
            }
        }

        foreach ((string unit, float x, float z) in _people)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId(unit), hq + new Vector3(x, 0f, z));
        }

        match.RunTicks(3 * TickRate.TicksPerSecond);
        return hq + new Vector3(0f, 0f, -1f);
    }

    /// <summary>The edge of a heap near the HQ, where Workers have taken some pieces out.</summary>
    private static Vector3 StageHeaps(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3[] pieces = [.. match.Simulation!.Deposits.Where(deposit => deposit.Fill != null).Select(deposit => deposit.Position.ToGodot())];
        Vector3 edge = pieces.Where(piece => piece.DistanceTo(hq) < 30f).MaxBy(piece => pieces.Count(other => other.DistanceTo(piece) < 12f && other.Z < piece.Z) - (2 * pieces.Count(other => other.DistanceTo(piece) < 9f && other.Z > piece.Z + 2f)));
        MatchStaging.ClearGround(match, edge, 2.6f);
        for (int i = 0; i < 4; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId(i < 2 ? "human_worker" : "guard"), edge + new Vector3((i * 1.3f) - 2f, 0f, 1f));
        }

        match.RunTicks(2);
        return edge;
    }

    /// <summary>All wrecks that fall in one row, what lies there from the start in another, and tin crabs before them.</summary>
    private static Vector3 StageGoods(MatchController match, Vector3 hq)
    {
        Vector3 spot = FreeGround.Cleared(match, hq, 15f);
        string[] kinds = ["wreck_hull", "wreck_hold", "wreck_machine", "wreck_tank"];
        for (int i = 0; i < kinds.Length; i++)
        {
            int kind = Array.FindIndex([.. match.Simulation!.Environment.ComingDeposits!.Kinds], each => each.Fill == new DefinitionId(kinds[i]));
            match.Simulation.StageComing(kind, (spot + new Vector3((i * 6f) - 9f, 0f, -5f)).ToNumerics(), 0.1f);
        }

        for (int i = 0; i < _deposits.Length; i++)
        {
            match.Simulation!.AddDeposit(new DefinitionId(_deposits[i]), (spot + new Vector3((i * 3.4f) - 12f, 0f, 1.5f)).ToNumerics(), 200);
        }

        for (int i = 0; i < 4; i++)
        {
            MatchStaging.SpawnUnit(match, i < 2 ? SideId.Cyan : SideId.Neutral, new DefinitionId(i < 2 ? "human_worker" : "tin_crab"), spot + new Vector3((i * 1.6f) - 2f, 0f, 5f));
        }

        match.RunTicks(TickRate.TicksPerSecond / 2);
        return spot + new Vector3(0f, 0f, -1f);
    }

    /// <summary>A Storm over a base with a ring of each kind, one of them about to be hit.</summary>
    private static Vector3 StageFall(MatchController match, Vector3 hq)
    {
        Vector3 spot = FreeGround.Cleared(match, hq, 15f);
        MatchStaging.SetWeather(match, WeatherPhase.Storm, 40f, number: 4);
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("house"), spot + new Vector3(2f, 0f, 4f));
        for (int i = 0; i < 4; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), spot + new Vector3((i * 1.4f) - 6f, 0f, 5f));
        }

        IReadOnlyList<DefinitionId> fills = [.. match.Simulation!.Environment.ComingDeposits!.Kinds.Select(kind => kind.Fill)];
        string[] kinds = ["wreck_hull", "wreck_hold", "wreck_machine", "wreck_tank"];
        for (int i = 0; i < kinds.Length; i++)
        {
            match.Simulation.StageComing(fills.ToList().IndexOf(new DefinitionId(kinds[i])), (spot + new Vector3((i * 6.5f) - 10f, 0f, i % 2 == 0 ? -4f : -1f)).ToNumerics(), i == 1 ? 0.8f : 20f + (9f * i));
        }

        match.RunTicks(4);
        return spot;
    }
}

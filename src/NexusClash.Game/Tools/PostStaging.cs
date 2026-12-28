using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages beds, watches and gates of Long Combined for the parity screenshot set: an Infirmary and a Service Bay with patients and more on the way, a Watchtower that warns,
/// a Road Gate that is shut to enemies, one that lets its own through, and what is left of a broken one.
/// </summary>
internal static class PostStaging
{
    public const string ShotPrefix = "hud_long_post";
    public const string InfirmaryShot = "hud_long_post_infirmary";
    public const string ServiceBayShot = "hud_long_post_service_bay";
    public const string WatchtowerShot = "hud_long_post_watchtower";
    public const string GateShutShot = "hud_long_post_gate_shut";
    public const string GateLiftedShot = "hud_long_post_gate_lifted";
    public const string GateBrokenShot = "hud_long_post_gate_broken";

    private const int MapSeed = 4242;

    /// <summary>Has the next match scene play Long Combined, as Clankers for their Service Bay and as Elarans for all else.</summary>
    public static void ChooseMatch(string shotId)
    {
        DefinitionId elarans = new("elarans");
        DefinitionId clankers = new("clankers");
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with
        {
            MapSeed = MapSeed,
            Factions = shotId == ServiceBayShot ? [clankers, elarans] : [elarans, clankers],
        };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
    }

    /// <summary>Builds what <paramref name="shotId"/> shows in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        MatchStaging.SetTier(match, SideId.Cyan, TierStaging.Last);
        MatchStaging.SetWeather(match, WeatherPhase.Calm, 300f);
        return shotId switch
        {
            InfirmaryShot => StageBeds(arena, new DefinitionId("infirmary"), At),
            ServiceBayShot => StageBeds(arena, new DefinitionId("service_bay"), At),
            WatchtowerShot => StageWatch(arena, At),
            _ => StageGate(arena, shotId, At),
        };
    }

    /// <summary>Tells again what everybody heard while the HUD had no size yet.</summary>
    public static void Settle(NavSceneRoot nav, string shotId) => nav.Hud!.Notices.Refresh();

    private static Vector3 StageBeds(ArenaBuildResult arena, DefinitionId type, System.Func<float, float, Vector3> at)
    {
        MatchController match = arena.MatchController;
        EntityId beds = MatchStaging.AddFinished(match, SideId.Cyan, type, at(16f, 2f));
        if (match.Definitions!.GetBuilding(type).Care is { ForRobots: false })
        {
            Man(match, beds, at(16f, 5.5f));
        }

        List<EntityId> hurt = [.. Enumerable.Range(0, 6).Select(i => MatchStaging.SpawnUnit(match, SideId.Cyan, i % 2 == 0 ? WorkerOf(match) : FighterOf(match, SideId.Cyan), at(14f + (i * 0.9f), 6f)))];
        hurt.ForEach(unit => MatchStaging.Hurt(match, unit, 25));
        match.RunTicks(12 * TickRate.TicksPerSecond);
        for (int i = 0; i < 2; i++)
        {
            MatchStaging.Hurt(match, MatchStaging.SpawnUnit(match, SideId.Cyan, WorkerOf(match), at(12f + (i * 1.5f), 11f)), 30);
        }

        match.RunTicks(3 * TickRate.TicksPerSecond);
        Select(arena, beds);
        return at(15f, 5f);
    }

    private static Vector3 StageWatch(ArenaBuildResult arena, System.Func<float, float, Vector3> at)
    {
        MatchController match = arena.MatchController;
        EntityId tower = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("watchtower"), at(12f, 8f));
        Man(match, tower, at(12f, 11f));
        for (int i = 0; i < 3; i++)
        {
            EntityId enemy = MatchStaging.SpawnUnit(match, SideId.Orange, FighterOf(match, SideId.Orange), at(28f + i, 22f));
            Give(match, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, [enemy], at(18f + i, 13f).ToNumerics(), 1f, 0.4f));
        }

        match.RunTicks(2 * TickRate.TicksPerSecond);
        Select(arena, tower);
        return at(14f, 11f);
    }

    private static Vector3 StageGate(ArenaBuildResult arena, string shotId, System.Func<float, float, Vector3> at)
    {
        MatchController match = arena.MatchController;
        RoadStaging.Lay(match, RoadKind.Dirt, at(12f, 2f), at(12f, 14f));
        match.RunTicks(45 * TickRate.TicksPerSecond);
        EntityId gate = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("road_gate"), at(12f, 8f));
        Man(match, gate, at(10f, 10f));
        match.RunTicks(TickRate.TicksPerSecond);
        Vector3 middle = match.LastView!.Buildings.Single(building => building.Id == gate).Position.ToGodot();
        Vector3 along = new(0f, 0f, at(0f, 1f).Z - at(0f, 0f).Z);
        if (shotId == GateLiftedShot)
        {
            EntityId own = MatchStaging.SpawnUnit(match, SideId.Cyan, WorkerOf(match), middle + (along * 3f));
            Give(match, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [own], (middle + (along * 0.9f)).ToNumerics(), 1f, 0.1f));
        }
        else
        {
            for (int i = 0; i < 2; i++)
            {
                MatchStaging.SpawnUnit(match, SideId.Orange, FighterOf(match, SideId.Orange), middle + (along * (3f + i)));
            }
        }

        match.RunTicks(3 * TickRate.TicksPerSecond / 2);
        if (shotId == GateBrokenShot)
        {
            Give(match, MatchOrder.DebugDestroy(SideId.Cyan, gate));
            match.RunTicks(TickRate.TicksPerSecond);
        }
        else
        {
            Select(arena, gate);
        }

        return middle;
    }

    /// <summary>Has a Worker go in and start.</summary>
    private static void Man(MatchController match, EntityId building, Vector3 beside)
    {
        EntityId worker = MatchStaging.SpawnUnit(match, SideId.Cyan, WorkerOf(match), beside);
        Give(match, MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, [worker], building));
        match.RunTicks(8 * TickRate.TicksPerSecond);
    }

    private static DefinitionId WorkerOf(MatchController match) => match.Config!.UnitsOf(SideId.Cyan).First(unit => unit.CanGather).DefinitionId;

    private static DefinitionId FighterOf(MatchController match, SideId side) => match.Config!.UnitsOf(side).First(unit => unit.IsCombatUnit).DefinitionId;

    private static void Select(ArenaBuildResult arena, EntityId id)
    {
        if (arena.MatchController.TryGetBuilding(id, out Building? building))
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(building);
        }
    }

    private static void Give(MatchController match, MatchOrder order) => match.Submit(order, outcome =>
    {
        if (!outcome.Succeeded)
        {
            GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
        }
    });
}

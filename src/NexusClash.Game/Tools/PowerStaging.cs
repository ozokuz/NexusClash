using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the power of Long Combined for the parity screenshot set: a network that runs, with one factory out of its reach, one that went dark on
/// the Mineral Planet, a Pylon being placed, and a rival's smoke over the Fog.
/// </summary>
internal static class PowerStaging
{
    public const string ShotPrefix = "hud_long_power";
    public const string ForestShot = ShotPrefix;
    public const string MineralShot = "hud_long_power_out_mineral_planet";
    public const string PlacingShot = "hud_long_power_placing";
    public const string SmokeShot = "hud_long_power_smoke";

    private const int MapSeed = 4242;

    /// <summary>Has the next match scene play Long Combined where <paramref name="shotId"/> is.</summary>
    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with { MapSeed = MapSeed };
        if (shotId == MineralShot)
        {
            settings = settings with { Environment = new DefinitionId("mineral_planet") };
        }

        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
    }

    /// <summary>Stands what <paramref name="shotId"/> is about beside the HQ of <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        MatchStaging.SetTier(match, SideId.Cyan, TierStaging.Last);
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);

        // The HQ's own power reaches the network only where it isn't meant to be dark.
        float away = shotId == MineralShot ? 12f : 0f;
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x + away, 0f, z));
        EntityId Add(string building, float x, float z)
        {
            EntityId added = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId(building), At(x, z));
            if (match.Definitions!.RecipesOf(new DefinitionId(building)) is { Count: > 0 } recipes)
            {
                MatchStaging.AddGoods(match, added, StoreRole.InTray, recipes[0].Inputs.Times(5));
            }

            return added;
        }

        if (shotId == SmokeShot)
        {
            return StageSmoke(match, At(20f, 6f));
        }

        EntityId generator = Add("generator", 10f, 8f);
        Add("pylon", 9f, 4f);
        Add("pylon", 16f, 5f);
        Add("pylon", 23f, 6f);
        Add("clanker_accumulator", 6f, 8f);
        EntityId mill = Add("sawmill", 14f, 0f);
        Add("glassworks", 25f, 1f);
        Add("steelworks", 25f, 11f);
        Add("turret", 19f, 8f);
        Add("sawmill", 17f, 15f);
        match.RunTicks(8 * TickRate.TicksPerSecond);
        EntityId chosen = mill;
        if (shotId == MineralShot)
        {
            match.Submit(MatchOrders.ForBuilding(MatchOrderKind.PauseAutomaticFactory, match.GetBuildings(SideId.Cyan).First(building => building.Id == generator), 1));
            match.RunTicks(1);
            match.Submit(MatchOrders.ForBuilding(MatchOrderKind.PauseAutomaticFactory, match.GetBuildings(SideId.Cyan).First(building => building.Id == generator), 0));

            // Until the Accumulator is empty.
            match.RunTicks(15 * TickRate.TicksPerSecond);
            chosen = generator;
        }

        if (shotId != PlacingShot)
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(building => building.Id == chosen));
        }

        return At(20f, 9f);
    }

    /// <summary>Where the Pylon of <see cref="PlacingShot"/> is held: by the factory that has none.</summary>
    public static Vector3 PlacingSpot(ArenaBuildResult arena)
    {
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        return hq + new Vector3(hq.X < 0f ? 13f : -13f, 0f, hq.Z < 0f ? 12f : -12f);
    }

    /// <summary>The alarm list looks only now and then, so the shot makes it look now.</summary>
    public static void Settle(NavSceneRoot nav, string shotId) => nav.Hud?.Alarms.Refresh();

    /// <summary>A Generator of Orange's at <paramref name="place"/>, on ground a scout of Cyan's saw before it fell.</summary>
    private static Vector3 StageSmoke(MatchController match, Vector3 place)
    {
        EntityId scout = MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, place + new Vector3(3f, 0f, 3f));
        match.RunTicks(2);
        MatchStaging.Damage(match, scout, 10000);
        EntityId generator = MatchStaging.AddFinished(match, SideId.Orange, new DefinitionId("generator"), place);
        MatchStaging.AddGoods(match, generator, StoreRole.InTray, [new GoodAmount(new DefinitionId("coal"), 8)]);
        match.RunTicks(4 * TickRate.TicksPerSecond);
        return place;
    }
}

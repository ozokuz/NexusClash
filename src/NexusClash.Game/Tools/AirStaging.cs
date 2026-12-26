using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the colony life of a world without air for the parity screenshot set: a Worker far out with little left in its tank, an Air Post in the player's hand and one that is out of Ice, and the
/// two kinds of Storm there with the main switch.
/// </summary>
internal static class AirStaging
{
    public const string ShotPrefix = "hud_long_air";
    public const string TankShot = "hud_long_air_tank";
    public const string PlacingShot = "hud_long_air_placing";
    public const string PostShot = "hud_long_air_post";
    public const string FlareShot = "hud_long_air_flare";
    public const string DustShot = "hud_long_air_dust";
    public const string OmenShot = "hud_long_air_omen";

    /// <summary>Which Storms of a round these are.</summary>
    private const int Flare = 1;
    private const int Dust = 3;

    private static readonly DefinitionId _airPost = new("air_post");
    private static readonly DefinitionId _worker = new("human_worker");

    private static Vector3 _spot;

    /// <summary>Has the next match scene play the Elarans in Long Combined on the Mineral Planet.</summary>
    public static void ChooseMatch(string shotId)
    {
        WeatherStaging.ChooseMatch(shotId);
        MatchSettings settings = SceneRoutes.CurrentMatchSettings with { Environment = new DefinitionId("mineral_planet") };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        MatchStaging.SetGoods(match, SideId.Cyan, [.. new[] { "petrified_wood", "stone", "planks", "ore", "ice" }.Select(good => new GoodAmount(new DefinitionId(good), 80))]);
        MatchStaging.AddFinished(match, SideId.Cyan, BuildingIds.WeatherVane, At(9f, 1f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("generator"), At(14f, 1f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("pylon"), At(3f, 11f));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("shelter"), At(8f, 11f));
        EntityId empty = MatchStaging.AddFinished(match, SideId.Cyan, _airPost, At(16f, 9f));
        EntityId full = MatchStaging.AddFinished(match, SideId.Cyan, _airPost, At(20f, 5f));
        MatchStaging.AddGoods(match, full, StoreRole.InTray, [new GoodAmount(new DefinitionId("ice"), 10)]);
        match.RunTicks(2);
        RoadStaging.Lay(match, RoadKind.Dirt, At(3f, 6.5f), At(16f, 6.5f));
        match.RunTicks(40 * TickRate.TicksPerSecond);
        for (int i = 0; i < 6; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, _worker, At(5f + (i * 1.4f), 15f));
        }

        _spot = At(21f, 13f);
        switch (shotId)
        {
            case TankShot:
                EntityId far = MatchStaging.SpawnUnit(match, SideId.Cyan, _worker, At(35f, 14f));
                match.RunTicks(2);
                match.Simulation!.StageAir(far, 21f);
                match.RunTicks(2);
                if (match.TryGetUnit(far, out Unit? worker))
                {
                    arena.PlayerInput.Selection.SelectSingleUnit(worker);
                }

                return At(28f, 11f);
            case PostShot when match.TryGetBuilding(empty, out Building? selected):
                arena.PlayerInput.Selection.SelectSingleBuilding(selected);
                return At(17f, 7f);
            case OmenShot:
                MatchStaging.SetWeather(match, WeatherPhase.Omen, 68f, Flare);
                break;
            case FlareShot or DustShot:
                if (shotId == DustShot)
                {
                    MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("watchtower"), At(18f, 12f));
                }

                MatchStaging.SetWeather(match, WeatherPhase.Omen, 25f, shotId == FlareShot ? Flare : Dust);
                match.RunTicks(31 * TickRate.TicksPerSecond);
                break;
        }

        return shotId == PlacingShot ? At(22f, 9f) : At(10f, 7f);
    }

    /// <summary>Takes an Air Post in hand, once the HUD has its size.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.StormWeather!.Advance(6f);
        if (shotId == PlacingShot && nav.GetViewport().GetCamera3D() is Camera3D camera)
        {
            ParityUiStaging.StagePlacementGhost(nav.Arena!, camera, _spot, _airPost);
            nav.MatchController.RunTicks(1);
        }
    }
}

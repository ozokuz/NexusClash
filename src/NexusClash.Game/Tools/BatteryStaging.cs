using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the batteries of Long Combined for the parity screenshot set: a Charging Station with Robots on its pads and in line, a Cart behind a
/// flat one on the road and one that goes flat soon, in both worlds; how far stations reach while one is placed; and two who carry off a flat enemy.
/// </summary>
internal static class BatteryStaging
{
    public const string ShotPrefix = "hud_long_batteries";
    public const string ForestShot = ShotPrefix;
    public const string MineralShot = "hud_long_batteries_mineral_planet";
    public const string PlacingShot = "hud_long_batteries_placing";
    public const string CarryShot = "hud_long_batteries_carry";

    private const int MapSeed = 4242;

    /// <summary>Has the next match scene play Long Combined on open ground where <paramref name="shotId"/> is.</summary>
    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with { MapSeed = MapSeed };
        if (shotId == MineralShot)
        {
            settings = settings with { Environment = new DefinitionId("mineral_planet") };
        }

        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { Clusters = [], StarterClustersPerSide = 0, ObstacleDensity = 0 } });
    }

    /// <summary>Stands what <paramref name="shotId"/> is about beside the HQ of <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => match.OnGround(hq + (inward * new Vector3(x, 0f, z)));
        match.Submit(MatchOrder.SetHaulers(SideId.Cyan, match.PlayerHq!.Id, 0));
        if (shotId == PlacingShot)
        {
            arena.CameraController.ApplyZoomDelta(-20f);

            // Somebody has to see the ground it is held over.
            MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, At(27f, 14f));
            match.RunTicks(2);
            return At(35f, 19f);
        }

        arena.CameraController.ApplyZoomDelta(4f);
        if (shotId == CarryShot)
        {
            return StageCarry(arena, At(14f, 2f), At(16f, 2f), At(12f, 1.5f), At(11f, 2f));
        }

        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("pylon"), At(9f, 5f));
        EntityId station = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("charging_station"), At(13f, 8f));
        EntityId depot = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("depot"), At(22f, 0f));
        MatchStaging.AddGoods(match, depot, StoreRole.Depot, [new GoodAmount(new DefinitionId("stone"), 60)]);
        RoadStaging.Lay(match, RoadKind.Dirt, At(0f, 0f), At(22f, 0f));
        RoadStaging.Lay(match, RoadKind.Dirt, At(13f, 0f), At(13f, 5f));
        MatchStaging.AddCart(match, SideId.Cyan, depot);
        MatchStaging.AddLine(match, SideId.Cyan, depot, match.PlayerHq.Id, new DefinitionId("stone"), null, 1);
        MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, At(19f, 3f));
        foreach ((float x, int left) in new[] { (9f, 150), (10f, 140), (15f, 160), (16f, 130), (17f, 170) })
        {
            MatchStaging.SetBattery(match, MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.CombatRobot, At(x, 4f)), left);
        }

        EntityId flat = MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, At(15f, 0f));
        match.RunTicks(1);
        MatchStaging.SetBattery(match, flat, 0);
        match.RunTicks(12 * TickRate.TicksPerSecond);

        // One that stays out whatever its battery says, and one with less than a half.
        EntityId stuck = MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.CombatRobot, At(18f, 6f));
        MatchStaging.SetBattery(match, MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.CombatRobot, At(20f, 6f)), 420);
        match.RunTicks(1);
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.SetAutoCharge, SideId.Cyan, [stuck]));
        MatchStaging.SetBattery(match, stuck, 110);
        match.RunTicks(TickRate.TicksPerSecond);
        if (shotId == MineralShot)
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(building => building.Id == station));
        }
        else
        {
            arena.PlayerInput.Selection.SelectSingleUnit(match.GetUnits(SideId.Cyan).First(unit => unit.Id == stuck));
        }

        return At(15f, 4f);
    }

    /// <summary>Where the Charging Station of <see cref="PlacingShot"/> is held.</summary>
    public static Vector3 PlacingSpot(ArenaBuildResult arena)
    {
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        return hq + new Vector3(hq.X < 0f ? 24f : -24f, 0f, hq.Z < 0f ? 14f : -14f);
    }

    /// <summary>Two of Cyan's carry a flat Robot of Orange's home.</summary>
    private static Vector3 StageCarry(ArenaBuildResult arena, Vector3 robot, Vector3 first, Vector3 second, Vector3 lookAt)
    {
        MatchController match = arena.MatchController;
        EntityId flat = MatchStaging.SpawnUnit(match, SideId.Orange, UnitIds.CombatRobot, robot);
        EntityId[] pair = [.. new[] { first, second }.Select(at => MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, at))];
        MatchStaging.SetBattery(match, flat, 0);
        match.RunTicks(1);
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.CarryOff, SideId.Cyan, pair, flat));
        match.RunTicks(4 * TickRate.TicksPerSecond);
        arena.PlayerInput.Selection.SelectSingleUnit(match.GetUnits(SideId.Cyan).First(unit => unit.Id == pair[0]));
        return lookAt;
    }
}

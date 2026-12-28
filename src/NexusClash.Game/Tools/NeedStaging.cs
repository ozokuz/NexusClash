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
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages what Robots want in Long Combined for the parity screenshot set: a Town where they have it all, with the tray of the Charging Station, and one where some have stopped.</summary>
internal static class NeedStaging
{
    public const string ShotPrefix = "hud_long_needs";
    public const string TunedShot = "hud_long_needs_tuned";
    public const string SeizedShot = "hud_long_needs_seized";

    private static readonly DefinitionId _kits = new("maintenance_kits");

    /// <summary>Builds the colony in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => match.OnGround(hq + (inward * new Vector3(x, 0f, z)));
        bool isTuned = shotId == TunedShot;
        MatchStaging.SetTier(match, SideId.Cyan, 1);
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("pylon"), At(6f, 6f));
        EntityId station = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("charging_station"), At(9f, 8f));
        RoadStaging.Lay(match, RoadKind.Dirt, At(0f, 0f), At(9f, 0f));
        RoadStaging.Lay(match, RoadKind.Dirt, At(9f, 0f), At(9f, 5f));
        if (isTuned)
        {
            MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("shelter"), At(20f, 3f));
        }

        foreach ((float x, float z) in new[] { (8f, 1.5f), (10f, -2f), (13f, 2f), (16f, 1f), (17f, 5f), (11f, 4f), (8f, 8f), (9f, -4f) })
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, At(x, z));
        }

        match.RunTicks(1);
        if (isTuned)
        {
            MatchStaging.AddGoods(match, station, StoreRole.InTray, [new GoodAmount(_kits, 14)]);
            match.RunTicks(2 * TickRate.TicksPerSecond);
        }
        else
        {
            MatchStaging.SetCare(match, SideId.Cyan, -300);
            for (int cycle = 0; cycle < 3; cycle++)
            {
                MatchStaging.SetWeather(match, WeatherPhase.Calm);
                match.RunTicks(3 * TickRate.TicksPerSecond);
                MatchStaging.SetWeather(match, WeatherPhase.Storm, 0.05f);
                match.RunTicks(2);
            }

            match.RunTicks(TickRate.TicksPerSecond);
        }

        if (isTuned)
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(building => building.Id == station));
        }
        else if (match.Simulation!.Units.FirstOrDefault(unit => unit.HasSeized) is { } stopped)
        {
            arena.PlayerInput.Selection.SelectSingleUnit(match.GetUnits(SideId.Cyan).First(unit => unit.Id == stopped.Id));
        }

        return At(11f, 4f);
    }

    /// <summary>Opens the panel that says why.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.Hud!.Panels.Open(HudPanelTable.Mood);
        nav.Hud.Notices.Refresh();
    }
}

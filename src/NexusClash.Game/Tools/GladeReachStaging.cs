using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Glades;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages what Glades show beside other things for the parity screenshot set: the card of one under the forecast of an Omen, how far the Nail reaches, and a Pylon held near a Pocket Star at home.</summary>
internal static class GladeReachStaging
{
    public const string ShotPrefix = "hud_wilds";
    public const string OmenShot = "hud_wilds_omen";
    public const string NailShot = "hud_wilds_nail";
    public const string StarShot = "hud_wilds_star";

    public static readonly string[] Shots = [OmenShot, NailShot, StarShot];

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        GladeView glade = GladeStaging.AddNearCyan(match, new DefinitionId(shotId switch { NailShot => "nail", StarShot => "chained_star", _ => "stuck_merchant" }), new DefinitionId("thicket"));
        EntityId[] workers = GladeStaging.SpawnAtEdge(match, SideId.Cyan, glade, 5);
        GladeStaging.OpenUp(match, SideId.Cyan, glade, workers);
        EntityId camp = GladeStaging.StageCamp(match, SideId.Cyan, glade, workers[..4]);
        if (shotId == OmenShot)
        {
            MatchStaging.SetWeather(match, WeatherPhase.Omen, 68f, 1);
            arena.PlayerInput.PickGlade(glade.Id);
            return glade.Position.ToGodot();
        }

        if (shotId == NailShot)
        {
            DefinitionId kind = new("nail");
            GladeStaging.Choose(match, SideId.Cyan, camp, new DefinitionId("keep"));
            GladeStaging.RunUntil(match, () => match.LastView!.Buildings.Any(building => building.Definition == kind), 400);
            if (match.TryGetBuilding(match.LastView!.Buildings.First(building => building.Definition == kind).Id, out Building? nail))
            {
                arena.PlayerInput.Selection.SelectSingleBuilding(nail);
            }

            return glade.Position.ToGodot();
        }

        GladeStaging.Choose(match, SideId.Cyan, camp, new DefinitionId("put_out"));
        GladeStaging.RunUntil(match, () => match.LastView!.Glades!.Burdens.Count > 0, 400);
        match.Submit(MatchOrder.CarryBurden(SideId.Cyan, [workers[4]], match.LastView!.Glades!.Burdens[0].Id));
        GladeStaging.RunUntil(match, () => match.LastView!.Glades!.Burdens is [{ IsAtWork: true, At.IsNone: false }, ..], 200);
        return match.GetHq(SideId.Cyan)!.GlobalPosition;
    }

    /// <summary>Where the Pylon of <see cref="StarShot"/> is held: so near the HQ that only the star feeds it.</summary>
    public static Vector3 PlacingSpot(ArenaBuildResult arena)
    {
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        return hq + new Vector3(hq.X < 0f ? 7f : -7f, 0f, 0f);
    }
}

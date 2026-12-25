using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages a small colony of Long Combined for the parity screenshot set: a Depot, a Sawmill nobody collects from, a hungry Brickworks and a
/// half supplied Construction site, each with its Goods on pallets, and one of them selected.
/// </summary>
internal static class LongStoresStaging
{
    public const string TraysShot = "hud_long_trays";
    public const string DepotShot = "hud_long_depot";
    public const string SiteShot = "hud_long_site";

    public static bool IsStoresShot(string shotId) => shotId is TraysShot or DepotShot or SiteShot;

    /// <summary>Stands the colony beside the HQ of <paramref name="arena"/>, selects what <paramref name="shotId"/> is about and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        EntityId depot = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("depot"), hq + (inward * new Vector3(9f, 0f, 1f)));
        EntityId mill = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), hq + (inward * new Vector3(16f, 0f, 5f)));
        EntityId brickworks = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("brickworks"), hq + (inward * new Vector3(1f, 0f, 10f)));
        MatchStaging.AddGoods(match, depot, StoreRole.Depot, Goods(("planks", 48), ("stone", 34), ("ore", 21), ("bricks", 9)));
        MatchStaging.AddGoods(match, mill, StoreRole.InTray, Goods(("wood", 12)));
        MatchStaging.AddGoods(match, mill, StoreRole.OutTray, Goods(("planks", 20), ("sawdust", 5)));
        MatchStaging.AddGoods(match, brickworks, StoreRole.OutTray, Goods(("bricks", 4)));
        EntityId site = MatchStaging.AddSite(match, SideId.Cyan, new DefinitionId("toolmaker"), hq + (inward * new Vector3(17f, 0f, -3f)));
        MatchStaging.AddGoods(match, site, StoreRole.Site, Goods(("planks", 16), ("stone", 3)));

        EntityId chosen = shotId == DepotShot ? depot : shotId == SiteShot ? site : mill;
        arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(building => building.Id == chosen));
        return hq + (inward * new Vector3(9f, 0f, 3f));
    }

    private static GoodAmounts Goods(params (string Good, int Amount)[] goods) => [.. goods.Select(each => new GoodAmount(new DefinitionId(each.Good), each.Amount))];
}

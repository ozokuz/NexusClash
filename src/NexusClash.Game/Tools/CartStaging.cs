using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages Carts on lines for the parity screenshot set: a small colony with a few, and one that jams, each as it is and with the flow view over it.
/// </summary>
internal static class CartStaging
{
    public const string SmallShot = "hud_long_carts";
    public const string SmallFlowShot = "hud_long_carts_flow";
    public const string JammedShot = "hud_long_carts_jam";
    public const string JammedFlowShot = "hud_long_carts_jam_flow";

    public static readonly string[] Shots = [SmallShot, SmallFlowShot, JammedShot, JammedFlowShot];

    private static readonly DefinitionId _depot = new("depot");

    private const int MapSeed = 4242;

    /// <summary>Has the next match scene play Long Combined on open ground, so that no Deposit stands where a road is to go.</summary>
    public static void ChooseMatch()
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with { MapSeed = MapSeed };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { Clusters = [], StarterClustersPerSide = 0, ObstacleDensity = 0 } });
    }

    /// <summary>Builds the colony of <paramref name="shotId"/>, runs its Carts for a while and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        bool isJammed = shotId is JammedShot or JammedFlowShot;
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));

        // Enough of what leaves each of them for as long as the shot runs, and room for what comes.
        EntityId home = match.PlayerHq!.Id;
        MatchStaging.SetGoods(match, SideId.Cyan, []);
        MatchStaging.AddGoods(match, home, StoreRole.Depot, [new GoodAmount(Id("planks"), isJammed ? 180 : 120)]);
        EntityId east = Depot(At(20f, 0f), "ore", "bricks");
        EntityId north = Depot(At(10f, 15f), "stone", "ore");
        RoadStaging.Lay(match, RoadKind.Dirt, At(0f, 0f), At(20f, 0f));
        RoadStaging.Lay(match, RoadKind.Dirt, At(10f, 0f), At(10f, 15f));
        MatchStaging.AddLine(match, SideId.Cyan, home, east, Id("planks"), Id("ore"), isJammed ? 9 : 3);
        MatchStaging.AddLine(match, SideId.Cyan, north, home, Id("stone"), null, isJammed ? 9 : 2);
        if (isJammed)
        {
            EntityId far = Depot(At(20f, 15f), "bricks");
            RoadStaging.Lay(match, RoadKind.Dirt, At(10f, 10f), At(20f, 10f));
            RoadStaging.Lay(match, RoadKind.Dirt, At(20f, 10f), At(20f, 15f));
            MatchStaging.AddLine(match, SideId.Cyan, far, home, Id("bricks"), Id("planks"), 9);
            MatchStaging.AddLine(match, SideId.Cyan, north, east, Id("ore"), Id("bricks"), 8);
        }

        EntityId[] yards = [home, east, north];
        int carts = isJammed ? 34 : 5;
        for (int i = 0; i < carts; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, At(6f + (i % 9), 8f + (i / 9)));
            if (i > 0)
            {
                MatchStaging.AddCart(match, SideId.Cyan, yards[i % yards.Length]);
            }
        }

        match.Submit(MatchOrder.SetHaulers(SideId.Cyan, home, 0));
        match.RunTicks((isJammed ? 28 : 36) * TickRate.TicksPerSecond);
        if (shotId == SmallShot)
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(match.PlayerHq);
        }

        return At(9f, 4f);

        EntityId Depot(Vector3 at, params string[] goods)
        {
            EntityId added = MatchStaging.AddFinished(match, SideId.Cyan, _depot, at);
            MatchStaging.AddGoods(match, added, StoreRole.Depot, [.. goods.Select(good => new GoodAmount(Id(good), isJammed ? 95 : 90))]);
            return added;
        }
    }

    public static void Settle(NavSceneRoot nav, string shotId) => nav.Hud!.Flow.IsKept = shotId is SmallFlowShot or JammedFlowShot;

    private static DefinitionId Id(string good) => new(good);
}

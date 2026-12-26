using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages what Industry and Logistics teach, at work in a match: the drives with shared crews and a pit, and the posts, Tracks and convoys on the way to a Common Store.</summary>
internal static class KnowHowStaging
{
    public const string ShotPrefix = "hud_long_know_how";
    public const string DrivesShot = "hud_long_know_how_drives";
    public const string RoadsShot = "hud_long_know_how_roads";

    /// <summary>Has the next match scene play Long Combined on open ground.</summary>
    public static void ChooseMatch(string shotId) => LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(onMineralPlanet: false), LongCombinedStaging.WithoutDeposits);

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = LongCombinedStaging.InwardFromHq(arena);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        EntityId Add(string id, float x, float z) => MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId(id), At(x, z));
        void Fill(EntityId building, StoreRole role, string good, int amount) => MatchStaging.AddGoods(match, building, role, [new GoodAmount(new DefinitionId(good), amount)]);
        void Give(MatchOrder order) => match.Submit(order, outcome =>
        {
            if (!outcome.Succeeded)
            {
                GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
            }
        });

        MatchStaging.SetTier(match, SideId.Cyan, 3);
        match.Simulation!.StageTechnologies(SideId.Cyan, [.. new[] { "swing_crews", "second_seam", "waystations", "rough_tracks", "convoys", "common_store", "rush_order" }.Select(id => new DefinitionId(id))]);
        EntityId home = match.PlayerHq!.Id;
        if (shotId == DrivesShot)
        {
            Add("great_wheel", 9.5f, 0.5f);
            EntityId driven = Add("sawmill", 13f, 0f);
            Add("sawmill", 9f, 4f);
            EntityId boiler = Add("boiler_house", 18f, 9f);
            EntityId first = Add("glassworks", 13f, 9f);
            EntityId second = Add("sawmill", 18f, 14f);
            Fill(boiler, StoreRole.InTray, "coal", 6);
            Fill(driven, StoreRole.InTray, "wood", 10);
            Fill(second, StoreRole.InTray, "wood", 10);
            Give(MatchOrder.SetPressure(SideId.Cyan, boiler, true));
            Give(MatchOrder.ShareCrew(SideId.Cyan, second, first));
            Give(MatchOrder.Rush(SideId.Cyan, driven));
            match.RunTicks(40 * TickRate.TicksPerSecond);
            Select(boiler);
            return At(14f, 7f);
        }

        EntityId store = Add("common_store", 18f, 6f);
        Add("sawmill", 18f, 12f);
        Fill(store, StoreRole.Depot, "wood", 30);
        EntityId depot = Add("depot", 26f, 0f);
        Fill(home, StoreRole.Depot, "planks", 90);
        Fill(home, StoreRole.Depot, "wood", 60);
        RoadStaging.Lay(match, RoadKind.Track, At(0f, 0f), At(26f, 0f));
        EntityId post = Add("waystation", 9f, 5f);
        Give(MatchOrder.StockShelf(SideId.Cyan, post, new DefinitionId("wood"), true));
        Give(MatchOrder.StockShelf(SideId.Cyan, post, new DefinitionId("planks"), true));
        EntityId line = MatchStaging.AddLine(match, SideId.Cyan, home, depot, new DefinitionId("planks"), null, 3);
        for (int i = 0; i < 6; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, UnitIds.Worker, At(4f + i, 8f));
            if (i < 3)
            {
                MatchStaging.AddCart(match, SideId.Cyan, home);
            }
        }

        Give(MatchOrder.SetConvoy(SideId.Cyan, line, match.Simulation.Mode.Carts!.Convoy!.Departures[0]));
        match.RunTicks(67 * TickRate.TicksPerSecond);
        Select(post);
        return At(14f, 4f);

        void Select(EntityId building) => arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(each => each.Id == building));
    }
}

using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages what Survival, Exploration and Statecraft teach, at work in a match: what stands out a Storm, and a border with a Sounding Line, posts and a levy.</summary>
internal static class SettlementStaging
{
    public const string ShotPrefix = "hud_long_settlement";
    public const string StormShot = "hud_long_settlement_storm";
    public const string BorderShot = "hud_long_settlement_border";
    public const string LevyShot = "hud_long_settlement_levy";

    private static readonly DefinitionId _worker = new("human_worker");

    /// <summary>Has the next match scene play Long Combined as Elarans on open ground.</summary>
    public static void ChooseMatch(string shotId) => LongCombinedStaging.Play(LongCombinedStaging.SettingsFor(onMineralPlanet: false) with { Factions = [new("elarans"), new("clankers")] }, LongCombinedStaging.WithoutDeposits);

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = LongCombinedStaging.InwardFromHq(arena);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        EntityId Add(string id, float x, float z) => MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId(id), At(x, z));
        EntityId home = match.PlayerHq!.Id;
        MatchStaging.SetTier(match, SideId.Cyan, 3);
        match.Simulation!.StageTechnologies(SideId.Cyan, [.. new[]
        {
            "ration_cards", "storm_cellars", shotId == StormShot ? "storm_catchers" : "lee_walls", "field_camps", "sounding_line", "border_stones", shotId == LevyShot ? "citizen_levy" : "standing_army",
        }.Select(id => new DefinitionId(id))]);
        if (shotId == StormShot)
        {
            EntityId house = Add("barracks", 12f, 2f);
            MatchStaging.AddGoods(match, Add("depot", 7f, 8f), StoreRole.Depot, [new GoodAmount(new DefinitionId("stone"), 20)]);
            Give(MatchOrder.DigCellar(SideId.Cyan, house));
            Give(MatchOrder.ChooseRations(SideId.Cyan, 0));
            Add("storm_pole", 16f, 2f);
            EntityId basin = Add("storm_basin", 12f, 8f);
            Add("field_camp", 17f, 8f);
            MatchStaging.SetWeather(match, WeatherPhase.Calm, 600f);
            match.RunTicks(32 * TickRate.TicksPerSecond);
            MatchStaging.SetWeather(match, WeatherPhase.Storm, 0f);
            match.RunTicks(70 * TickRate.TicksPerSecond);
            Select(basin);
            return At(12f, 5f);
        }

        if (shotId == LevyShot)
        {
            EntityId mill = Add("sawmill", 10f, 4f);
            MatchStaging.AddGoods(match, mill, StoreRole.InTray, [new GoodAmount(new DefinitionId("wood"), 10)]);
            for (int i = 0; i < 6; i++)
            {
                MatchStaging.SpawnUnit(match, SideId.Cyan, _worker, At(5f + i, 8f));
            }

            match.RunTicks(TickRate.TicksPerSecond);
            Give(MatchOrder.CallLevy(SideId.Cyan));
            match.RunTicks(3 * TickRate.TicksPerSecond);
            Select(home);
            return At(5f, 4f);
        }

        foreach ((float x, float z) in new[] { (24f, -4f), (21f, 5f), (17f, 14f) })
        {
            Add("border_stone", x, z);
        }

        EntityId line = Add("sounding_line", 8f, 9f);
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => MatchStaging.SpawnUnit(match, SideId.Cyan, _worker, At(5f + i, 7f)))];
        Give(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, crew, line));
        EntityId depot = Add("front_depot", 15f, 3f);
        EntityId[] fighters = [.. Enumerable.Range(0, 4).Select(i => MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId(i < 2 ? "guard" : "mage"), At(10f + i, 4f)))];
        Give(MatchOrder.ForUnits(MatchOrderKind.TakePost, SideId.Cyan, fighters, depot));

        match.RunTicks(40 * TickRate.TicksPerSecond);
        Select(depot);
        return At(14f, 5f);

        void Select(EntityId building) => arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(each => each.Id == building));
        void Give(MatchOrder order) => match.Submit(order, outcome =>
        {
            if (!outcome.Succeeded)
            {
                GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
            }
        });
    }
}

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

/// <summary>Stages the late technologies of Survival at work in a match.</summary>
internal static class SurvivalStaging
{
    public const string ShotPrefix = "hud_long_survival";
    public const string EngineShot = "hud_long_survival_engine";

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = LongCombinedStaging.InwardFromHq(arena);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        EntityId Add(string id, float x, float z) => MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId(id), At(x, z));
        MatchStaging.SetTier(match, SideId.Cyan, 3);
        MatchStaging.SetWeather(match, WeatherPhase.Calm, 200f);
        Learn("storm_catchers", "weather_engine");
        AddPower();
        EntityId engine = Add("weather_engine", 14f, 4f);
        Add("storm_pole", 19f, 8f);
        match.RunTicks(3 * TickRate.TicksPerSecond);
        Give(MatchOrder.PullLever(SideId.Cyan, engine, WeatherLever.WorseNorth));
        match.RunTicks(TickRate.TicksPerSecond);
        Select(engine);
        return At(14f, 6f);

        void Learn(params string[] technologies) => match.Simulation!.StageTechnologies(SideId.Cyan, [.. technologies.Select(id => new DefinitionId(id))]);

        void AddPower()
        {
            MatchStaging.AddGoods(match, Add("generator_large", 7f, 10f), StoreRole.InTray, [new GoodAmount(new DefinitionId("coal"), 20)]);
            Add("pylon", 10f, 7f);
        }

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

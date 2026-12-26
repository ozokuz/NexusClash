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
    public const string DomeShot = "hud_long_survival_dome";
    public const string HarvestShot = "hud_long_survival_harvest";

    public const string StretcherShot = "hud_long_survival_stretcher";

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = LongCombinedStaging.InwardFromHq(arena);
        Vector3 At(float x, float z) => hq + (inward * new Vector3(x, 0f, z));
        EntityId Add(string id, float x, float z) => MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId(id), At(x, z));
        MatchStaging.SetTier(match, SideId.Cyan, shotId == HarvestShot ? 1 : shotId == StretcherShot ? 2 : 3);
        MatchStaging.SetWeather(match, WeatherPhase.Calm, 200f);
        if (shotId == DomeShot)
        {
            Learn("great_dome");
            AddPower();
            Add("pylon", 17f, 4f);
            Add("commons", 14f, 8f);
            Add("shelter", 20f, 8f);
            EntityId dome = Add("great_dome", 17f, 6f);
            foreach (Vector3 place in new[] { At(15f, 4f), At(19f, 4f), At(18f, 3f), At(21f, 5f) })
            {
                MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), place);
            }

            match.RunTicks(2 * TickRate.TicksPerSecond);
            MatchStaging.SetWeather(match, WeatherPhase.Storm, 60f);
            match.RunTicks(4 * TickRate.TicksPerSecond);
            Select(dome);
            return At(17f, 4f);
        }

        if (shotId == StretcherShot)
        {
            Learn("stretcher_teams");
            Add("infirmary", 20f, 8f);
            EntityId camp = Add("field_camp", 15f, 3f);
            EntityId inBed = MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("guard"), At(14f, 5f));
            MatchStaging.Hurt(match, inBed, 0);
            match.RunTicks(1);
            Give(MatchOrder.FetchWounded(SideId.Cyan, [MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), At(14f, 6f))], inBed));
            match.RunTicks(8 * TickRate.TicksPerSecond);
            EntityId carried = MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("guard"), At(25f, 4f));
            foreach (EntityId fallen in new[] { carried, MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("guard"), At(23f, 1f)), MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), At(20f, 1f)) })
            {
                MatchStaging.Hurt(match, fallen, 0);
            }

            match.RunTicks(1);
            Give(MatchOrder.FetchWounded(SideId.Cyan, [MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), At(25f, 5f))], carried));
            match.RunTicks(TickRate.TicksPerSecond);
            Select(camp);
            return At(20f, 3f);
        }

        if (shotId == HarvestShot)
        {
            Learn("storm_harvest");
            Add("depot", 12f, 5f);
            EntityId ripe = Add("stormweed_field", 17f, 7f);
            EntityId other = Add("stormweed_field", 17f, 3f);
            MatchStaging.SetWeather(match, WeatherPhase.Storm, 4f);
            match.RunTicks((4 * TickRate.TicksPerSecond) + 2);
            foreach (EntityId field in new[] { ripe, other })
            {
                MatchStaging.AddGoods(match, field, StoreRole.OutTray, [new GoodAmount(new DefinitionId("stormweed"), 28)]);
            }

            for (int i = 0; i < 6; i++)
            {
                MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), At(14f, 2f + i));
            }

            Add("stormweed_field", 21f, 7f);
            match.RunTicks(4 * TickRate.TicksPerSecond);
            Select(ripe);
            return At(17f, 5f);
        }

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

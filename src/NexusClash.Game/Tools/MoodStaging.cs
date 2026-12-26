using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Weather;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages moods of Long Combined for the parity screenshot set: a proud Town with a stocked Commons, and a Capital where people grumble or walked out.</summary>
internal static class MoodStaging
{
    public const string ShotPrefix = "hud_long_mood";
    public const string ProudShot = "hud_long_mood_proud";
    public const string GrumblingShot = "hud_long_mood_grumbling";
    public const string WalkoutShot = "hud_long_mood_walkout";

    private static readonly DefinitionId _bread = new("bread");
    private static readonly DefinitionId _clothes = new("clothes");
    private static readonly DefinitionId _brandy = new("brandy");
    private static readonly DefinitionId _jewels = new("jewels");

    /// <summary>Builds the colony in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        bool isProud = shotId == ProudShot;
        MatchStaging.SetTier(match, SideId.Cyan, isProud ? 1 : 3);
        EntityId commons = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("commons"), hq + (inward * new Vector3(9f, 0f, 1f)));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("house"), hq + (inward * new Vector3(9f, 0f, 9f)));
        MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("house"), hq + (inward * new Vector3(4f, 0f, 9f)));
        match.RunTicks(1);
        MatchStaging.AddGoods(match, arena.PlayerHq.Id, StoreRole.Depot, [new GoodAmount(_bread, 60), new GoodAmount(_brandy, 8)]);
        if (isProud)
        {
            foreach (DefinitionId good in new[] { _bread, _clothes, _brandy, _jewels })
            {
                Give(match, MatchOrder.SetShelf(SideId.Cyan, commons, good, isOn: true));
            }

            match.RunTicks(1);
            MatchStaging.AddGoods(match, commons, StoreRole.InTray, [new GoodAmount(_bread, 12), new GoodAmount(_clothes, 9), new GoodAmount(_brandy, 4)]);
        }

        for (int cycle = 0; cycle < (isProud ? 2 : shotId == WalkoutShot ? 1 : 0); cycle++)
        {
            RunCycle(match);
        }

        if (shotId == WalkoutShot)
        {
            match.RunTicks(12 * TickRate.TicksPerSecond);
            Give(match, MatchOrder.AnswerWish(SideId.Cyan, isGranted: true));
            match.RunTicks(TickRate.TicksPerSecond);
        }

        if (shotId == GrumblingShot)
        {
            match.RunTicks(12 * TickRate.TicksPerSecond);
        }

        if (isProud && match.TryGetBuilding(commons, out Building? selected))
        {
            arena.PlayerInput.Selection.SelectSingleBuilding(selected);
        }

        return hq + (inward * new Vector3(5f, 0f, 4f));
    }

    /// <summary>Opens the panel that says why, which a Walkout does by itself.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId == ProudShot)
        {
            nav.Hud!.Mood.Toggle();
        }

        nav.Hud!.Alarms.Refresh();
    }

    private static void RunCycle(MatchController match)
    {
        MatchStaging.SetWeather(match, WeatherPhase.Calm);
        match.RunTicks(10 * TickRate.TicksPerSecond);
        MatchStaging.SetWeather(match, WeatherPhase.Storm, 0.05f);
        match.RunTicks(2);
    }

    private static void Give(MatchController match, MatchOrder order) => match.Submit(order, outcome =>
    {
        if (!outcome.Succeeded)
        {
            GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
        }
    });
}

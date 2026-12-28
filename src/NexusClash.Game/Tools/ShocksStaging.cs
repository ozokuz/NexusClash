using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages a shock at the player's base with a Station it slows selected, one more under Cover and a Weather Vane: announced and read, or while it lasts, in each world.</summary>
internal static class ShocksStaging
{
    private const int MostSeconds = 700;

    /// <summary>How long after its start a shock is shown, for its light and weather to be all there.</summary>
    private const float SettleSeconds = 6f;

    public static bool IsShockShot(string shotId) => shotId is MarketStaging.ForecastShot or MarketStaging.WetWeekShot or MarketStaging.FlareShot;

    /// <summary>Plays on to the forecast or the shock, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, SideId own, string shotId)
    {
        MatchController match = arena.MatchController;
        DefinitionId slowed = new(shotId == MarketStaging.FlareShot ? "ice_station" : "wood_station");
        Building station = Add(arena, own, slowed, new Vector3(-3f, 0f, 9f));
        Building covered = Add(arena, own, slowed, new Vector3(3f, 0f, 9f));
        Add(arena, own, BuildingIds.WeatherVane, new Vector3(8f, 0f, 6f));
        MatchStaging.SetGoods(match, own, [new GoodAmount(new DefinitionId("planks"), 20), new GoodAmount(new DefinitionId("stone"), 4)]);
        RunTo(match, isHitting: false);
        match.Submit(MatchOrder.CoverBuilding(own, covered.Id, new DefinitionId("planks")));
        if (shotId == MarketStaging.ForecastShot)
        {
            match.Submit(MatchOrder.ReadForecast(own));
        }
        else
        {
            RunTo(match, isHitting: true);
        }

        match.RunTicks(2 * TickRate.TicksPerSecond);
        arena.PlayerInput.Selection.SelectSingleBuilding(station);
        return arena.PlayerHq.GlobalPosition + new Vector3(0f, 0f, 13f);
    }

    /// <summary>Brings the panels and the weather up to date once the HUD has its size.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId == MarketStaging.ForecastShot)
        {
            nav.Hud!.Panels.Open(HudPanelTable.Forecasts);
        }

        nav.ShockWeather!.Advance(SettleSeconds);
    }

    private static Building Add(ArenaBuildResult arena, SideId own, DefinitionId definition, Vector3 offset)
    {
        MatchController match = arena.MatchController;
        EntityId id = match.Simulation!.AddBuilding(own, definition, (arena.PlayerHq.GlobalPosition + offset).ToNumerics());
        match.RunTicks(1);
        return match.TryGetBuilding(id, out Building? building) ? building : throw new System.InvalidOperationException($"\"{definition}\" has no scene in the match.");
    }

    private static void RunTo(MatchController match, bool isHitting)
    {
        for (int second = 0; second < MostSeconds && (isHitting ? match.LastView!.Shocks!.Current == null : match.LastView!.Shocks!.Forecast == null); second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }
    }
}

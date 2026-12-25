using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages Claims in Short Economy for the parity screenshot set (see <see cref="ParityShotStaging"/>).</summary>
internal static class ClaimsStaging
{
    /// <summary>A stake waiting for its Goods, a building for sale and the HQ's Charter.</summary>
    public const string ClaimsShot = "hud_claims";

    /// <summary>Has the next match scene play Short Economy.</summary>
    public static void ChooseShortEconomy() =>
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("short_economy")));

    /// <summary>Stages the shot in <paramref name="arena"/> and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        SideId side = SideId.Cyan;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Building? sold = ParityUiStaging.PlaceCompleted(match, new DefinitionId("warehouse"), hq + new Vector3(8f, 0f, 0f));
        MatchStaging.SetGoods(match, side, default);
        LandStaging.Stake(match, side, BuildingIds.RobotFactory, hq + new Vector3(2f, 0f, 9f));
        if (sold != null)
        {
            match.Submit(MatchOrder.OfferBuilding(side, sold.Id, 300));
        }

        arena.PlayerInput.Selection.SelectSingleBuilding(arena.PlayerHq);
        match.RunTicks(1);
        return hq + new Vector3(6f, 0f, 1f);
    }
}

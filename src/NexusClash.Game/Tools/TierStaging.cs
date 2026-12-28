using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages the Tiers of Long Combined for the parity screenshot set: an Outpost with its locked cards, a Bill half paid with a choice, an HQ that is closed, the
/// needs of a Capital, the tower of a rival's Town in the Fog, and the HQs of all four Tiers side by side for the living and the Clankers.
/// </summary>
internal static class TierStaging
{
    public const string ShotPrefix = "hud_long_tier";
    public const string OutpostShot = "hud_long_tier_outpost";
    public const string BillShot = "hud_long_tier_bill";
    public const string ClosedShot = "hud_long_tier_closed";
    public const string NeedsShot = "hud_long_tier_needs";
    public const string RivalShot = "hud_long_tier_rival";
    public const string LooksShot = "hud_long_tier_looks";
    public const string FogShot = "hud_long_tier_fog";

    /// <summary>The number of the last Tier, at which everything is open.</summary>
    public const int Last = 3;

    private const int MapSeed = 4242;
    private const int MachinesPage = 4;

    /// <summary>Has the next match scene play Long Combined with the Elarans against the Clankers, or the Clankers for their own needs.</summary>
    public static void ChooseMatch(string shotId)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with { MapSeed = MapSeed };
        DefinitionId elarans = new("elarans");
        DefinitionId clankers = new("clankers");
        settings = settings with { Factions = shotId == NeedsShot ? [clankers, elarans] : [elarans, clankers] };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
    }

    /// <summary>Brings the HQ of <paramref name="arena"/> as far as <paramref name="shotId"/> shows it, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Building hq = arena.PlayerHq;
        if (shotId == LooksShot)
        {
            return StageLooks(arena);
        }

        if (shotId == FogShot)
        {
            Vector3 town = match.OrangeHq!.GlobalPosition;
            MatchStaging.SetTier(match, SideId.Orange, 2);
            match.RunTicks(TickRate.TicksPerSecond);
            return town;
        }

        int tier = shotId switch { BillShot or RivalShot => 1, NeedsShot => 2, _ => 0 };
        if (tier > 0)
        {
            MatchStaging.SetTier(match, SideId.Cyan, tier);
        }

        if (shotId == RivalShot)
        {
            MatchStaging.SetTier(match, SideId.Orange, 2);
        }

        match.RunTicks(2);
        if (shotId is BillShot or ClosedShot or NeedsShot)
        {
            Give(match, MatchOrder.StartUpgrade(SideId.Cyan, hq.Id));
            match.RunTicks(1);
        }

        BuildRights rights = match.Definitions!.RightsOf(match.Config.FactionOf(SideId.Cyan).Id, match.Config.Mode);
        ValueList<BillLineRecord> bill = rights.Tiers[tier + 1].Bill;
        if (shotId == ClosedShot)
        {
            match.Simulation!.StageSafeStorms(SideId.Cyan, storms: 1);
            MatchStaging.AddGoods(match, hq.Id, StoreRole.Bill, [.. bill.Select(line => line.Choices[0])]);
            match.RunTicks(20 * TickRate.TicksPerSecond);
        }
        else if (shotId is BillShot or NeedsShot)
        {
            MatchStaging.AddGoods(match, hq.Id, StoreRole.Bill, [.. bill.Select((line, i) => line.Choices[0] with { Amount = line.Choices[0].Amount * (3 - i % 3) / 3 })]);
            match.RunTicks(1);
        }

        arena.PlayerInput.Selection.SelectSingleBuilding(hq);
        return hq.GlobalPosition;
    }

    /// <summary>Shows the page with the most locked cards, and tells again what everybody heard while the HUD had no size yet.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        nav.Hud!.BuildBar.ShowPage(MachinesPage);
        nav.Hud.Notices.Refresh();
    }

    /// <summary>Stands every look in a row: the living in front, the Clankers behind.</summary>
    private static Vector3 StageLooks(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 inward = new(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
        Vector3 middle = hq + (inward * new Vector3(14f, 0f, 9f));
        for (int tier = 0; tier <= Last; tier++)
        {
            foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
            {
                TierLook look = match.Config.TierLookOf(side, tier)!.Instantiate<TierLook>();
                match.AddChild(look);
                look.GlobalPosition = middle + new Vector3((tier - 1.5f) * 5f, 0f, side == SideId.Cyan ? 3f : -3f);
                foreach (MeshInstance3D mesh in look.SideMeshes)
                {
                    mesh.MaterialOverride = SidePaletteResource.Default.Of(side).BuildingMaterial;
                }
            }
        }

        for (int i = 0; i < 6; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("human_worker"), middle + new Vector3((i - 2.5f) * 3f, 0f, 6.5f));
        }

        match.RunTicks(2);
        return middle;
    }

    private static void Give(MatchController match, MatchOrder order) => match.Submit(order, outcome =>
    {
        if (!outcome.Succeeded)
        {
            GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
        }
    });
}

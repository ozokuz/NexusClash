using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages what Sides do about each other: a free port with an ear in a rival's building beside it, a vote at the Assembly Table, a Cart that was taken, and a colony.</summary>
internal static class StatecraftStaging
{
    public const string ShotPrefix = "hud_long_statecraft";
    public const string PortShot = "hud_long_statecraft_port";
    public const string VoteShot = "hud_long_statecraft_vote";
    public const string MarqueShot = "hud_long_statecraft_marque";
    public const string ColonyShot = "hud_long_statecraft_colony";

    /// <summary>Opens the panel with the vote.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        if (shotId == VoteShot)
        {
            nav.Hud!.Panels.Open(HudPanelTable.Trade);
        }
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        Vector3 inward = LongCombinedStaging.InwardFromHq(arena);
        Vector3 At(float x, float z) => arena.PlayerHq.GlobalPosition + (inward * new Vector3(x, 0f, z));
        EntityId Add(string id, float x, float z, SideId side = SideId.Cyan) => MatchStaging.AddFinished(match, side, new DefinitionId(id), At(x, z));
        MatchStaging.SetTier(match, SideId.Cyan, 3);
        match.Simulation!.StageTechnologies(SideId.Cyan, [.. new[] { "paid_ears", shotId == MarqueShot ? "letters_of_marque" : "free_port", "the_assembly", "daughter_colony", "boiler_houses" }.Select(id => new DefinitionId(id))]);
        MatchStaging.AddGoods(match, match.PlayerHq!.Id, StoreRole.Depot, [new GoodAmount(new DefinitionId("planks"), 60)]);
        EntityId shown;
        Vector3 at = At(13f, 5f);
        switch (shotId)
        {
            case VoteShot:
                shown = Add("assembly_table", 13f, 5f);
                match.RunTicks(2);
                Give(MatchOrder.CallAssembly(SideId.Cyan, shown, new DefinitionId("safe_roads")));
                break;
            case MarqueShot:
                shown = Add("waystation", 11f, 9f);
                EntityId depot = Add("depot", 17f, 3f, SideId.Orange);
                EntityId fighter = MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId("guard"), At(13f, 7f));
                EntityId cart = match.Simulation.AddCart(SideId.Orange, depot);
                match.RunTicks(2);
                Give(MatchOrder.ForUnits(MatchOrderKind.TakeCart, SideId.Cyan, [fighter], cart));
                match.RunTicks(10 * TickRate.TicksPerSecond);
                break;
            case ColonyShot:
                shown = Add("elaran_hq", 22f, 6f);
                at = At(19f, 3f);
                match.RunTicks(2);
                Give(MatchOrder.FoundColony(SideId.Cyan, shown, new DefinitionId("wind_and_water")));
                break;
            default:
                shown = Add("market_post", 12f, 5f);
                EntityId mill = Add("sawmill", 19f, 5f, SideId.Orange);
                MatchStaging.AddGoods(match, mill, StoreRole.OutTray, [new GoodAmount(new DefinitionId("planks"), 6)]);
                match.RunTicks(2 * TickRate.TicksPerSecond);
                Give(MatchOrder.SetPort(SideId.Cyan, shown, opens: true));
                Give(MatchOrder.BuyEar(SideId.Cyan, mill));
                break;
        }

        match.RunTicks(2 * TickRate.TicksPerSecond);
        arena.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(each => each.Id == shown));
        return at;

        void Give(MatchOrder order) => match.Submit(order, outcome =>
        {
            if (!outcome.Succeeded)
            {
                GD.PushError($"{order.Kind} was refused: {outcome.Rejection}.");
            }
        });
    }
}

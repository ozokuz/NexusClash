using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Ui.Hud.Auctions;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages the Auction House of Short Economy: an auction the player is in with a building in hand, or a Patent of their own opened to offer a licence.</summary>
internal static class AuctionStaging
{
    private const int MostSeconds = 600;

    /// <summary>Plays on to the auction, or until the player has won it, and returns the point to look at: the player's base, or the Auction House.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, SideId own, SideId rival, bool isBidding)
    {
        MatchController match = arena.MatchController;
        RunToAuction(match);
        Bid(match, isBidding ? own : rival);
        Bid(match, isBidding ? rival : own);
        RunToEnd(match);
        if (isBidding)
        {
            RunToAuction(match);
            Bid(match, rival);
            Bid(match, own);
            Bid(match, rival);
            return arena.PlayerHq.GlobalPosition + new Vector3(2f, 0f, 5f);
        }

        arena.PlayerInput.Selection.SelectSingleBuilding(arena.PlayerHq);
        return match.LastView!.Market!.Exchange!.Position.ToGodot() + new Vector3(0f, 0f, 1f);
    }

    /// <summary>Puts a building in the player's hand, or opens the Patent, once the HUD has its size.</summary>
    public static void Settle(NavSceneRoot nav, bool isBidding)
    {
        nav.Hud!.Panels.Open(HudPanelTable.Deals);
        if (isBidding)
        {
            ArenaBuildResult arena = nav.Arena!;
            ParityUiStaging.StagePlacementGhost(arena, arena.CameraController.GetViewport().GetCamera3D(), arena.PlayerHq.GlobalPosition + new Vector3(6f, 0f, 6f), BuildingIds.RobotFactory);
        }
        else
        {
            nav.Hud.Deals.AuctionBar.PatentButtons[0].OnPressed();
        }
    }

    /// <summary>Gives the player every Patent but a rival's three, folds a building of its up and chooses another to run without a crew. One of the two is selected.</summary>
    public static Vector3 StageEveryPatent(ArenaBuildResult arena, SideId[] sides, bool looksAtFolded)
    {
        MatchController match = arena.MatchController;
        CardRecord[] patents = [.. match.Definitions!.ModeOrDefault(match.Config.Mode).Economy!.Patents!.Catalogue];
        for (int i = 0; i < patents.Length; i++)
        {
            match.Simulation!.GivePatent(patents[i].Id, i % 4 == 2 ? sides[1] : sides[0]);
        }

        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Building? folded = Finish(new DefinitionId("warehouse"), new Vector3(7f, 0f, 4f));
        Building? run = Finish(BuildingIds.MetalFactory, new Vector3(1f, 0f, 7f));
        match.RunTicks(1);
        if (folded != null && run != null)
        {
            match.Submit(MatchOrder.MoveBuilding(sides[0], folded.Id, match.Simulation!.BuildGrid.Near(match.Definitions.GetBuilding(folded.Type), (hq + new Vector3(12f, 0f, 9f)).ToNumerics(), BuildRotation.Deg0)));
            match.Submit(MatchOrder.ChooseBuilding(sides[0], new DefinitionId("self_winding_engine"), run.Id, true));
            arena.PlayerInput.Selection.SelectSingleBuilding(looksAtFolded ? folded : run);
        }

        match.RunTicks(TickRate.TicksPerSecond);
        return (looksAtFolded && folded != null ? folded : arena.PlayerHq).GlobalPosition;

        Building? Finish(DefinitionId type, Vector3 from)
        {
            MatchStaging.SetGoods(match, sides[0], match.Config.GetBuildingCost(type));
            return ParityUiStaging.PlaceCompleted(match, type, hq + from);
        }
    }

    /// <summary>Opens the Patent that asks for a Good, with one picked, when <paramref name="isOpen"/>.</summary>
    public static void SettleEveryPatent(NavSceneRoot nav, bool isOpen)
    {
        if (!isOpen)
        {
            return;
        }

        nav.Hud!.Panels.Open(HudPanelTable.Deals);

        AuctionBar bar = nav.Hud.Deals.AuctionBar;
        bar.PatentButtons.First(button => button.Patent!.Patent == new DefinitionId("makers_mark")).OnPressed();
        bar.Naming.Pick(4);
    }

    private static void RunToAuction(MatchController match)
    {
        for (int second = 0; second < MostSeconds && match.Simulation!.AuctionHouse!.Current == null; second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }
    }

    private static void RunToEnd(MatchController match)
    {
        for (int second = 0; second < MostSeconds && match.Simulation!.AuctionHouse!.Current != null; second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }
    }

    private static void Bid(MatchController match, SideId side)
    {
        AuctionHouse house = match.Simulation!.AuctionHouse!;
        match.Submit(MatchOrder.Bid(side, house.Current!.Id, match.Simulation.NextBid));
        match.RunTicks(1);
    }
}

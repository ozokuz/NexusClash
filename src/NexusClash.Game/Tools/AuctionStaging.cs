using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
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
        nav.Hud!.Deals.Refresh();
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

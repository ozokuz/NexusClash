using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Notices;
using NexusClash.Ui.Screens;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages a minute of Short Economy with four Sides in which much goes on at once: an auction, a shock, a Map event, contracts and Schemes. As the player finds it, with one panel opened from its notice, and as a Spectator sees it.</summary>
internal static class BusyMinuteStaging
{
    public const string ShotPrefix = "hud_busy";
    public const string PlayerShot = "hud_busy_minute";
    public const string PanelShot = "hud_busy_minute_panel";
    public const string SpectatorShot = "hud_busy_minute_spectator";

    private const int MostSeconds = 900;

    public static readonly string[] Shots = [PlayerShot, PanelShot, SpectatorShot];

    public static void ChooseMatch(string shotId)
    {
        SceneRoutes.EventSeed = 5;
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with
        {
            Format = MatchFormat.FreeForAllFour,
            Seats = MatchSeats.Of(shotId == SpectatorShot ? SeatOccupant.Bot : SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
        }, new DefinitionId("short_economy")));
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        SideId[] sides = [.. match.LastView!.Sides.Select(side => side.Side)];
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        foreach (SideId side in sides)
        {
            MatchStaging.SetGoods(match, side, StagedGoods.Of(60, 48, 20, 24, 0));
            match.GiveDebugOrder(MatchOrder.DebugExploreMap(side));
        }

        Building factory = ParityUiStaging.PlaceCompleted(match, BuildingIds.RobotFactory, hq + new Vector3(1.5f, 0f, 8.5f))!;
        MatchStaging.AddFinished(match, sides[0], new DefinitionId("warehouse"), hq + new Vector3(9f, 0f, 2f));
        MatchStaging.AddFinished(match, sides[0], new DefinitionId("sawmill"), hq + new Vector3(-8f, 0f, 5f));
        for (int second = 0; second < MostSeconds && !IsBusy(match); second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
        }

        for (int i = 0; i < 2; i++)
        {
            if (match.LastView!.Market!.Contracts.FirstOrDefault(contract => contract.Side == null) is { } open)
            {
                match.Submit(MatchOrder.SignContract(sides[i], open.Id));
                match.RunTicks(1);
            }
        }

        MatchStaging.SpawnUnit(match, sides[1], UnitIds.Worker, factory.GlobalPosition + new Vector3(4f, 0f, 1f));
        DefinitionId strike = new("strike");
        match.Simulation!.GiveScheme(sides[1], strike);
        match.Submit(MatchOrder.PlayScheme(sides[1], strike, factory.Id));
        foreach (SideId side in sides[1..3])
        {
            AuctionHouse house = match.Simulation.AuctionHouse!;
            if (house.Current is { } lot)
            {
                match.Submit(MatchOrder.Bid(side, lot.Id, match.Simulation.NextBid));
                match.RunTicks(1);
            }
        }

        match.RunTicks(TickRate.TicksPerSecond);
        return hq + new Vector3(2f, 0f, 5f);
    }

    /// <summary>Clicks the notice of the auction in the shot with a panel.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        NoticeList notices = nav.Hud!.Notices;
        notices.Refresh();
        if (shotId == PanelShot && notices.Rows.FirstOrDefault(row => row.Notice!.Key.StartsWith("auction ", System.StringComparison.Ordinal)) is NoticeRow auction)
        {
            auction.Head.EmitSignal(BaseButton.SignalName.Pressed);
        }
    }

    private static bool IsBusy(MatchController match) => match.LastView is { AuctionHouse.Current: not null, Shocks: { Forecast: not null } or { Current: not null }, Events.Current: not null };
}

using System;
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
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Notices;
using NexusClash.Ui.Hud.Spectator;
using NexusClash.Ui.Screens;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages a minute of Short Economy with four Sides in which much goes on at once: an auction, a shock, a Map event, contracts and Schemes. As the player finds it, with one panel opened from its notice, and as a Spectator sees it: also with the details of a Side, minimised, with eight Sides, which no Format has yet, and in a Replay.</summary>
internal static class BusyMinuteStaging
{
    public const string ShotPrefix = "hud_busy";
    public const string PlayerShot = "hud_busy_minute";
    public const string PanelShot = "hud_busy_minute_panel";
    public const string SpectatorShot = "hud_busy_minute_spectator";

    public const string SideShot = "hud_busy_minute_spectator_side";
    public const string ShortShot = "hud_busy_minute_spectator_short";
    public const string EightShot = "hud_busy_minute_spectator_eight";
    public const string LargeShot = "hud_busy_minute_150";
    public const string LargeSpectatorShot = "hud_busy_minute_spectator_150";
    public const string ReplayShot = "hud_busy_minute_spectator_replay";

    private const int ReplaySeconds = 60;
    private const int MostSeconds = 900;

    public static readonly string[] Shots = [PlayerShot, PanelShot, SpectatorShot, SideShot, ShortShot, EightShot, ReplayShot, LargeShot, LargeSpectatorShot];

    /// <summary>The UI scale for <paramref name="shotId"/>: two of them show the largest.</summary>
    public static float UiScaleOf(string shotId) => shotId is LargeShot or LargeSpectatorShot ? 1.5f : 1f;

    public static void ChooseMatch(string shotId)
    {
        SceneRoutes.EventSeed = 5;
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with
        {
            Format = MatchFormat.FreeForAllFour,
            Seats = MatchSeats.Of(shotId.StartsWith(SpectatorShot, StringComparison.Ordinal) ? SeatOccupant.Bot : SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot, SeatOccupant.Bot),
        }, new DefinitionId("short_economy")));
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        MatchController match = arena.MatchController;
        if (shotId == ReplayShot)
        {
            return arena.PlayerHq.GlobalPosition;
        }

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

    /// <summary>Plays the first minute of the match to record it, and for the shot of a Replay plays that back.</summary>
    public static NavSceneRoot BuildMatch(Node parent, string shotId)
    {
        NavSceneRoot nav = ParityUiStaging.BuildMatch(parent);
        if (shotId != ReplayShot)
        {
            return nav;
        }

        nav.MatchController.RunTicks(ReplaySeconds * TickRate.TicksPerSecond);
        Replay replay = nav.ReplayRecorder!.Snapshot()!;
        parent.RemoveChild(nav);
        nav.QueueFree();
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.LoadReplay(replay);
        NavSceneRoot played = ParityUiStaging.BuildMatch(parent);
        played.MatchController.RunTicks(ReplaySeconds / 2 * TickRate.TicksPerSecond);
        return played;
    }

    /// <summary>Clicks the notice of the auction in the shot with a panel.</summary>
    public static void Settle(NavSceneRoot nav, string shotId)
    {
        NoticeList notices = nav.Hud!.Notices;
        notices.Refresh();
        if (shotId == PanelShot && notices.Rows.FirstOrDefault(row => row.Notice!.Key.StartsWith("auction ", StringComparison.Ordinal)) is NoticeRow auction)
        {
            auction.Head.EmitSignal(BaseButton.SignalName.Pressed);
        }

        SideLinesView lines = nav.Hud.SideLines;
        switch (shotId)
        {
            case SideShot:
                lines.Lines[0].EmitSignal(BaseButton.SignalName.Pressed);
                break;
            case ShortShot:
                lines.MinimiseButton.InvokeClick();
                break;
            case EightShot:
                SideStanding[] now = [.. nav.MatchController.LastView!.Sides.Select(side => SideStanding.Of(nav.MatchController.LastView, side))];
                (string Name, string Colour)[] more = [("Gold", "#e0b020"), ("Azure", "#3f78e0"), ("Crimson", "#c02a3c"), ("Violet", "#8a55d8")];
                lines.SetProcess(false);
                lines.Show("Worth", [.. now, .. more.Select((side, i) => new SideStanding((SideId)(i + now.Length), side.Name, Color.FromHtml(side.Colour), $"{2840 - (i * 573)}", IsDefeated: i == 1))]);
                break;
        }
    }

    private static bool IsBusy(MatchController match) => match.LastView is { AuctionHouse.Current: not null, Shocks: { Forecast: not null } or { Current: not null }, Events.Current: not null };
}

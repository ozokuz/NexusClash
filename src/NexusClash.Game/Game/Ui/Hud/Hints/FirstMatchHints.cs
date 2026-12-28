using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Buyouts;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Hints;

/// <summary>
/// Explains land, selling, buying out, Schemes, auctions and shocks, what a colony needs, research, Glades, Map events and neutral peoples to a player at the moment each first happens to them, once ever on this machine. Authored in
/// first_match_hint.tscn: one hint at a time, until it is closed or its time is up. A click on one that speaks of a panel opens that. Spectators and Replays get none.
/// </summary>
public sealed partial class FirstMatchHints : Node
{
    public const string Claim = "claim";
    public const string Sale = "sale";
    public const string Charter = "charter";
    public const string FinalCall = "final_call";
    public const string Tell = "tell";
    public const string Auction = "auction";
    public const string Forecast = "forecast";

    /// <summary>Every hint there is.</summary>
    public static readonly IReadOnlyList<string> All = [Claim, Sale, Charter, FinalCall, Tell, Auction, Forecast, Omen, Hunger, Tier, LowAir, Study, Breakthrough, Fork,
        WhiteStones, GladeCall, GladeOpen, ForbiddenOpen, Relic, Rumour, EventCall, Neighbours, Envoy, Renown];

    private const float DurationSeconds = 30f;

    [Export] private UiPanel _panel = null!;
    [Export] private Label _title = null!;
    [Export] private UiKeyedText _text = null!;
    [Export] private UiButton _close = null!;

    private readonly Queue<(string Title, string Text, HudPanelDefinition? About)> _waiting = new();
    private MatchController? _match;
    private SideLandView? _landBefore;
    private float _secondsLeft;

    /// <summary>Raised when another hint shows, or none any more.</summary>
    public event Action? Changed;

    /// <summary>Raised by a click on a hint that speaks of a panel.</summary>
    public event Action<HudPanelDefinition>? PanelAsked;

    /// <summary>The panel that the hint speaks of; null for none.</summary>
    public HudPanelDefinition? About { get; private set; }

    public UiPanel Panel => _panel;
    public UiButton CloseButton => _close;
    public bool IsVisible => _panel.Visible;
    public string Title => IsVisible ? _title.Text : string.Empty;
    public string Text => IsVisible ? _text.PlainText : string.Empty;

    private EconomyRecord? Economy => _match?.Definitions?.ModeOrDefault(_match.Config.Mode).Economy;

    public override void _Ready()
    {
        _close.Pressed += Next;
        _panel.GuiInput += input =>
        {
            if (About is HudPanelDefinition about && input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            {
                PanelAsked?.Invoke(about);
            }
        };
    }

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.ViewUpdated -= Follow;
            _match.BuyoutNews -= Hear;
            _match.AuctionNews -= HearAuction;
            _match.BatteryNews -= HearAir;
            _match.ResearchNews -= HearResearch;
            _match.GladeNews -= HearGlade;
            _match.MapEventNews -= HearMapEvent;
            _match.NeutralNews -= HearNeighbours;
            _match.EffectsCleared -= Clear;
            _match.MatchEnded -= ClearAtEnd;
        }

        _match = match;
        Clear();
        if (match != null)
        {
            match.ViewUpdated += Follow;
            match.BuyoutNews += Hear;
            match.AuctionNews += HearAuction;
            match.BatteryNews += HearAir;
            match.ResearchNews += HearResearch;
            match.GladeNews += HearGlade;
            match.MapEventNews += HearMapEvent;
            match.NeutralNews += HearNeighbours;
            match.EffectsCleared += Clear;
            match.MatchEnded += ClearAtEnd;
        }
    }

    /// <summary>What a click on the hint does; empty for one that speaks of no panel.</summary>
    public TooltipContent Tooltip() => About == null ? new TooltipContent() : new TooltipContent { Title = About.Name, Body = "Click to open this panel." };

    /// <summary>The player sold something, or set a line that will.</summary>
    public void HearSale() => Explain(Sale, "Your first sale",
        $"Every Good you sell lowers its price, which only climbs back slowly. Sell some of this and some of that. Click a Good in the Market {KeyText.Of(GameActions.ToggleMarket)} for a line that sells for you, whenever the price is above yours.", HudPanelTable.Market);

    public override void _Process(double delta)
    {
        if (!IsVisible)
        {
            return;
        }

        if (GameSettings.From(this) is { Hints.Value: false })
        {
            _waiting.Clear();
            Next();
        }
        else if ((_secondsLeft -= (float)delta) <= 0f)
        {
            Next();
        }
    }

    private void Follow(MatchView view)
    {
        FollowLand(view);
        FollowSchemes(view);
        FollowColony(view);
        FollowResearch(view);
        FollowGlades(view);
        FollowMapEvents(view);
        if (view.Shocks?.Forecast is ForecastView forecast && _match!.ControlledSeat != null)
        {
            Explain(Forecast, "The first forecast",
                $"In {BuyoutText.Clock((long)(forecast.HitsInSeconds * TickRate.TicksPerSecond))} a shock hits everybody. Pay in the Forecasts {KeyText.Of(GameActions.ToggleForecasts)} to read how hard it will be, or wait and see. Select a building it would slow to put Cover on it.", HudPanelTable.Forecasts);
        }
    }

    /// <summary>A Tell at a building where the player already sees what was done to it. Of any other the hint would give away that it is there.</summary>
    private void FollowSchemes(MatchView view)
    {
        if (_match!.ControlledSeat == null)
        {
            return;
        }

        foreach (TellView tell in view.Tells)
        {
            if (tell.Place == TellPlace.Building && view.Cards.Any(card => card.Id == tell.Id))
            {
                Explain(Tell, "The first Tell",
                    $"Somebody played {MatchConfig.GetCardDisplayName(tell.Scheme)} on you and left something behind. Click it within {BuyoutText.Clock((long)(tell.SecondsLeft * TickRate.TicksPerSecond))} to find out who: they pay you what it cost. Of some Schemes nobody tells you, so look around.");
            }
        }
    }

    private void HearAuction(TickEvent news)
    {
        if (news is AuctionOpened && _match!.ControlledSeat != null)
        {
            Explain(Auction, "The first auction",
                $"Everybody bids for the same lot: press {KeyText.Of(GameActions.Bid)} to bid, or look at the lot in the auctions {KeyText.Of(GameActions.ToggleDeals)} first. Only the winner pays. A Patent is a rule that holds for its owner alone.", HudPanelTable.Deals);
        }
    }

    /// <summary>Follows the player's own Claims, which no event tells of.</summary>
    private void FollowLand(MatchView view)
    {
        SideLandView? before = _landBefore;
        SideLandView? now = view.Land != null && _match!.ControlledSeat is SideId player ? view.SideOf(player)?.Land : null;
        _landBefore = now;
        if (now == null || before == null || Economy?.Land is not LandRecord rules)
        {
            return;
        }

        if (now.ClaimsInUse > before.ClaimsInUse)
        {
            Explain(Claim, "Your first Claim",
                $"This place is yours, and nobody else can build on it. You use {now.ClaimsInUse} of your {now.Claims} Claims. Taking the building down or selling it frees its Claim. A stake without a building is only safe for {BuyoutText.Clock(rules.StakeSeconds * TickRate.TicksPerSecond)}.");
        }

        if (now.Charters > before.Charters)
        {
            Explain(Charter, "Your first Charter", $"It brought you {rules.ClaimsPerCharter} more Claims. The next Charter costs more, so also look at what others have for sale: your HQ lists it.");
        }
        else if (now.ClaimsInUse >= now.Claims && now.Charters < rules.Charters.Count)
        {
            Explain(Charter, "No Claim is free", $"Select your HQ and raise a Charter there. It brings {rules.ClaimsPerCharter} more Claims. Or take down a building that no longer pays.");
        }
    }

    private void Hear(TickEvent news)
    {
        if (news is not FinalCallStarted call || _match!.ControlledSeat is not SideId player || Economy?.Buyouts is not BuyoutRecord rules)
        {
            return;
        }

        string shares = $"{rules.SharesNeeded} of the Shares of {SideNames.Of(call.Side)}";
        Explain(FinalCall, "The first Final Call", call.Side == player
            ? $"{SideNames.Of(call.Buyer)} has {rules.SharesNeeded} of your Shares. Take one back in the Sides panel {KeyText.Of(GameActions.ToggleRivals)} before the clock runs out, or you become its Branch."
            : call.Buyer == player
                ? $"You have {shares}. Keep them until the clock runs out and it becomes your Branch. Anyone can stop it by taking one from you."
                : $"{SideNames.Of(call.Buyer)} has {shares}. When the clock runs out it owns that Side. Anyone can stop it by taking a Share from {SideNames.Of(call.Buyer)}, and so can you in the Sides panel {KeyText.Of(GameActions.ToggleRivals)}.",
            call.Buyer == player ? null : HudPanelTable.Rivals);
    }

    private bool IsNew(string hint) => _match is { IsSpectating: false, EffectsSuppressed: false } && GameSettings.From(this) is { Hints.Value: true } settings && !settings.HasSeenHint(hint);

    /// <param name="about">The panel that <paramref name="text"/> sends the player to; null for none.</param>
    private void Explain(string hint, string title, string text, HudPanelDefinition? about = null)
    {
        if (!IsNew(hint))
        {
            return;
        }

        GameSettings.From(this)!.SetHintSeen(hint);
        _waiting.Enqueue((title, text, about));
        if (!IsVisible)
        {
            Next();
        }
    }

    private void Next()
    {
        bool isMore = _waiting.TryDequeue(out (string Title, string Text, HudPanelDefinition? About) hint);
        if (isMore)
        {
            UiKit.SetText(_title, hint.Title);
            _text.Source = hint.Text;
            _secondsLeft = DurationSeconds;
        }

        About = hint.About;
        _panel.MouseDefaultCursorShape = About == null ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand;
        UiKit.SetActive(_panel, isMore);
        Changed?.Invoke();
    }

    private void Clear()
    {
        _landBefore = null;
        _tierBefore = null;
        _waiting.Clear();
        Next();
    }

    private void ClearAtEnd(MatchResult result) => Clear();
}

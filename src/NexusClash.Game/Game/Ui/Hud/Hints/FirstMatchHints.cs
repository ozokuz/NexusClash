using System;
using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Buyouts;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Hints;

/// <summary>
/// Explains land, selling and buying out to a player at the moment each first happens to them, once ever on this machine. Authored in
/// first_match_hint.tscn: one hint at a time, until it is closed or its time is up. Spectators and Replays get none.
/// </summary>
public sealed partial class FirstMatchHints : Node
{
    public const string Claim = "claim";
    public const string Sale = "sale";
    public const string Charter = "charter";
    public const string FinalCall = "final_call";

    /// <summary>Every hint there is.</summary>
    public static readonly IReadOnlyList<string> All = [Claim, Sale, Charter, FinalCall];

    private const float DurationSeconds = 30f;

    [Export] private UiPanel _panel = null!;
    [Export] private Label _title = null!;
    [Export] private Label _text = null!;
    [Export] private UiButton _close = null!;

    private readonly Queue<(string Title, string Text)> _waiting = new();
    private MatchController? _match;
    private SideLandView? _landBefore;
    private float _secondsLeft;

    public UiPanel Panel => _panel;
    public UiButton CloseButton => _close;
    public bool IsVisible => _panel.Visible;
    public string Title => IsVisible ? _title.Text : string.Empty;
    public string Text => IsVisible ? _text.Text : string.Empty;

    private EconomyRecord? Economy => _match?.Definitions?.ModeOrDefault(_match.Config.Mode).Economy;

    public override void _Ready() => _close.Pressed += Next;

    public override void _ExitTree() => Bind(null);

    public void Bind(MatchController? match)
    {
        if (_match != null && IsInstanceValid(_match))
        {
            _match.ViewUpdated -= Follow;
            _match.BuyoutNews -= Hear;
            _match.EffectsCleared -= Clear;
            _match.MatchEnded -= ClearAtEnd;
        }

        _match = match;
        Clear();
        if (match != null)
        {
            match.ViewUpdated += Follow;
            match.BuyoutNews += Hear;
            match.EffectsCleared += Clear;
            match.MatchEnded += ClearAtEnd;
        }
    }

    /// <summary>The player sold something, or set a line that will.</summary>
    public void HearSale() => Tell(Sale, "Your first sale",
        "Every Good you sell lowers its price, which only climbs back slowly. Sell some of this and some of that. A line under the Good sells for you, whenever the price is above yours.");

    public override void _Process(double delta)
    {
        if (IsVisible && (_secondsLeft -= (float)delta) <= 0f)
        {
            Next();
        }
    }

    /// <summary>Follows the player's own Claims, which no event tells of.</summary>
    private void Follow(MatchView view)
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
            Tell(Claim, "Your first Claim",
                $"This place is yours, and nobody else can build on it. You use {now.ClaimsInUse} of your {now.Claims} Claims. Taking the building down or selling it frees its Claim. A stake without a building is only safe for {BuyoutText.Clock(rules.StakeSeconds * TickRate.TicksPerSecond)}.");
        }

        if (now.Charters > before.Charters)
        {
            Tell(Charter, "Your first Charter", $"It brought you {rules.ClaimsPerCharter} more Claims. The next Charter costs more, so also look at what others have for sale: your HQ lists it.");
        }
        else if (now.ClaimsInUse >= now.Claims && now.Charters < rules.Charters.Count)
        {
            Tell(Charter, "No Claim is free", $"Select your HQ and raise a Charter there. It brings {rules.ClaimsPerCharter} more Claims. Or take down a building that no longer pays.");
        }
    }

    private void Hear(TickEvent news)
    {
        if (news is not FinalCallStarted call || _match!.ControlledSeat is not SideId player || Economy?.Buyouts is not BuyoutRecord rules)
        {
            return;
        }

        string shares = $"{rules.SharesNeeded} of the Shares of {SideNames.Of(call.Side)}";
        Tell(FinalCall, "The first Final Call", call.Side == player
            ? $"{SideNames.Of(call.Buyer)} has {rules.SharesNeeded} of your Shares. Take one back in the list of Sides before the clock runs out, or you become its Branch."
            : call.Buyer == player
                ? $"You have {shares}. Keep them until the clock runs out and it becomes your Branch. Anyone can stop it by taking one from you."
                : $"{SideNames.Of(call.Buyer)} has {shares}. When the clock runs out it owns that Side. Anyone can stop it by taking a Share from {SideNames.Of(call.Buyer)}, and so can you.");
    }

    private void Tell(string hint, string title, string text)
    {
        if (_match is not { IsSpectating: false, EffectsSuppressed: false } || GameSettings.From(this) is not GameSettings settings || settings.HasSeenHint(hint))
        {
            return;
        }

        settings.SetHintSeen(hint);
        _waiting.Enqueue((title, text));
        if (!IsVisible)
        {
            Next();
        }
    }

    private void Next()
    {
        bool isMore = _waiting.TryDequeue(out (string Title, string Text) hint);
        if (isMore)
        {
            UiKit.SetText(_title, hint.Title);
            UiKit.SetText(_text, hint.Text);
            _secondsLeft = DurationSeconds;
        }

        UiKit.SetActive(_panel, isMore);
    }

    private void Clear()
    {
        _landBefore = null;
        _waiting.Clear();
        Next();
    }

    private void ClearAtEnd(MatchResult result) => Clear();
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Factions.Rules;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.RuleStates;

/// <summary>
/// The Rule states on the HUD, authored in rule_states.tscn as a panel: those of the player's own Side, and below them what the player knows of the others (every Side for a Spectator).
/// It knows no rule by name: what to show comes with the <see cref="MatchView"/>, the words and icons from each
/// Faction's <see cref="RuleDefinition"/>.
/// </summary>
public sealed partial class RuleStatesView : Node
{
    [Export] private Container _ownList = null!;

    /// <summary>What parts the own Side's from the others'.</summary>
    [Export] private Control _line = null!;
    [Export] private Container _othersList = null!;
    [Export] private PackedScene _entryScene = null!;

    private readonly List<RuleStateEntry> _own = [];
    private readonly List<RuleStateEntry> _others = [];
    private RuleChoicesPanel? _choices;
    private MatchController? _match;
    private MatchView? _shown;

    // Whose choices are open: the state's rule and status.
    private (DefinitionId Rule, DefinitionId Status)? _open;

    /// <summary>The own states that ask for a choice, by rule and status.</summary>
    private (DefinitionId Rule, DefinitionId Status)[] _asking = [];

    /// <summary>The own Side's states, in order.</summary>
    public IReadOnlyList<RuleStateEntry> Own => _own;

    /// <summary>The other Sides' states, Side by Side in Seat order.</summary>
    public IReadOnlyList<RuleStateEntry> Others => _others;

    /// <summary>The choices on offer beside the panel; empty while they are closed.</summary>
    public IReadOnlyList<RuleChoiceButton> Choices => _choices?.Choices ?? [];

    /// <summary>Whether any Side has a state now.</summary>
    public bool HasStates => _own.Count + _others.Count > 0;

    /// <summary>Whether a Faction in this match has a rule with states, though there may be none just now.</summary>
    public bool MayHaveStates => _match != null && GodotObject.IsInstanceValid(_match) && !_match.HasMatchEnded
        && _shown?.Sides.Any(side => _match.Config?.GetRule(side.Side, OathsRecord.Rule) != null || _match.Config?.GetRule(side.Side, HoardRecord.Rule) != null) == true;

    /// <summary>Raised when a state of the player's asks for a choice that it didn't before.</summary>
    public event Action? ChoiceOffered;

    /// <summary>Has <paramref name="choices"/> show what the player may choose.</summary>
    public void ShowChoicesIn(RuleChoicesPanel choices)
    {
        _choices = choices;
        choices.Chosen += Choose;
    }

    public void CloseChoices()
    {
        _open = null;
        _choices?.Close();
    }

    /// <summary>Shows the states in <paramref name="match"/>'s views from now on.</summary>
    public void Bind(MatchController? match)
    {
        _match = match;
        _open = null;
        _shown = null;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_match != null && GodotObject.IsInstanceValid(_match) && !ReferenceEquals(_match.LastView, _shown))
        {
            Refresh();
        }
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && GodotObject.IsInstanceValid(_match) ? _match : null;
        _shown = match?.LastView;
        SideId? local = match is { IsSpectating: false } ? match.LocalSide : null;
        List<(SideId Side, RuleStateView State)> own = [];
        List<(SideId Side, RuleStateView State)> others = [];
        foreach (SideView side in _shown?.Sides ?? [])
        {
            (side.Side == local ? own : others).AddRange(side.RuleStates.Select(state => (side.Side, state)));
        }

        ShowStates(match, own, _own, _ownList, isOwn: true);
        ShowStates(match, others, _others, _othersList, isOwn: false);
        UiKit.SetActive(_ownList, own.Count > 0);
        UiKit.SetActive(_othersList, others.Count > 0);
        UiKit.SetActive(_line, own.Count > 0 && others.Count > 0);
        ShowChoices(match, own);
        (DefinitionId, DefinitionId)[] asking = [.. own.Where(entry => entry.State.CanChoose).Select(entry => (entry.State.Rule, entry.State.Status))];
        bool isNew = asking.Except(_asking).Any();
        _asking = asking;
        if (isNew)
        {
            ChoiceOffered?.Invoke();
        }
    }

    private void ShowStates(MatchController? match, List<(SideId Side, RuleStateView State)> states, List<RuleStateEntry> entries, Container list, bool isOwn)
    {
        while (entries.Count > states.Count)
        {
            RuleStateEntry last = entries[^1];
            entries.RemoveAt(entries.Count - 1);
            list.RemoveChild(last);
            last.QueueFree();
        }

        while (entries.Count < states.Count)
        {
            RuleStateEntry entry = _entryScene.Instantiate<RuleStateEntry>();
            int index = entries.Count;
            entry.ChoiceRequested += () => ToggleChoices(index);
            list.AddChild(entry);
            entries.Add(entry);
        }

        for (int i = 0; i < states.Count; i++)
        {
            (SideId side, RuleStateView state) = states[i];
            entries[i].ShowState(state, match?.Config?.GetRule(side, state.Rule), side, isOwn);
        }
    }

    private void ToggleChoices(int ownIndex)
    {
        if (_match == null || _shown?.SideOf(_match.LocalSide)?.RuleStates is not { } states || ownIndex >= states.Count)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        (DefinitionId Rule, DefinitionId Status) asked = (states[ownIndex].Rule, states[ownIndex].Status);
        _open = _open == asked ? null : asked;
        Refresh();
    }

    /// <summary>Shows the choices of the open state, or closes them when it no longer offers any.</summary>
    private void ShowChoices(MatchController? match, List<(SideId Side, RuleStateView State)> own)
    {
        (SideId side, RuleStateView? state) = own.Find(entry => (entry.State.Rule, entry.State.Status) == _open && entry.State.CanChoose);
        if (match == null || state is not { Choices.Count: > 0 })
        {
            CloseChoices();
            return;
        }

        _choices?.Show(state, match.Config?.GetRule(side, state.Rule));
    }

    private void Choose(DefinitionId choice)
    {
        if (_match is not MatchController match || !HudOrders.Give(this, match, MatchOrder.Choose(match.LocalSide, choice)))
        {
            return;
        }

        CloseChoices();
    }
}

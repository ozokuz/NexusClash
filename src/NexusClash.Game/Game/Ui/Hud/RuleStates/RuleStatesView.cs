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
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.RuleStates;

/// <summary>
/// The Rule states on the HUD, authored in rule_states.tscn: a panel for the player's own Side, one for what
/// the player knows of the others (every Side for a Spectator), and the choices of a state that asks for one.
/// It knows no rule by name: what to show comes with the <see cref="MatchView"/>, the words and icons from each
/// Faction's <see cref="RuleDefinition"/>.
/// </summary>
public sealed partial class RuleStatesView : Node
{
    [Export] private Control _ownPanel = null!;
    [Export] private Container _ownList = null!;
    [Export] private Control _othersPanel = null!;
    [Export] private GridContainer _othersList = null!;
    [Export] private Control _choicePanel = null!;
    [Export] private Label _choiceTitle = null!;
    [Export] private Container _choiceList = null!;
    [Export] private PackedScene _entryScene = null!;
    [Export] private PackedScene _choiceScene = null!;

    private readonly List<RuleStateEntry> _own = [];
    private readonly List<RuleStateEntry> _others = [];
    private readonly List<RuleChoiceButton> _choices = [];
    private MatchController? _match;
    private MatchView? _shown;

    // Whose choices are open: the state's rule and status.
    private (DefinitionId Rule, DefinitionId Status)? _open;

    /// <summary>The own Side's states, in order.</summary>
    public IReadOnlyList<RuleStateEntry> Own => _own;

    /// <summary>The other Sides' states, Side by Side in Seat order.</summary>
    public IReadOnlyList<RuleStateEntry> Others => _others;

    /// <summary>The choices on offer in the open panel; empty while it is closed.</summary>
    public IReadOnlyList<RuleChoiceButton> Choices => _choicePanel.Visible ? _choices : [];

    public Control OwnPanel => _ownPanel;
    public Control OthersPanel => _othersPanel;
    public Control ChoicePanel => _choicePanel;

    /// <summary>How many of the other Sides' states stand side by side.</summary>
    public int OthersColumns { get => _othersList.Columns; set => _othersList.Columns = value; }

    /// <summary>How high the others' panel is with its states below each other; 0 while it is hidden.</summary>
    public float OthersHeightInOneColumn => !_othersPanel.Visible ? 0f
        : _othersPanel.GetCombinedMinimumSize().Y - _othersList.GetCombinedMinimumSize().Y
            + _others.Sum(entry => entry.GetCombinedMinimumSize().Y) + ((_others.Count - 1) * _othersList.GetThemeConstant("v_separation"));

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
        UiKit.SetActive(_ownPanel, own.Count > 0);
        UiKit.SetActive(_othersPanel, others.Count > 0);
        ShowChoices(match, own);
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

    /// <summary>Shows the choices of the open state, or closes the panel when it no longer offers any.</summary>
    private void ShowChoices(MatchController? match, List<(SideId Side, RuleStateView State)> own)
    {
        (SideId side, RuleStateView? state) = own.Find(entry => (entry.State.Rule, entry.State.Status) == _open && entry.State.CanChoose);
        if (match == null || state is not { Choices.Count: > 0 })
        {
            _open = null;
            UiKit.SetActive(_choicePanel, false);
            return;
        }

        RuleDefinition? rule = match.Config?.GetRule(side, state.Rule);
        UiKit.SetText(_choiceTitle, rule?.StatusOf(state.Status)?.ChoicePrompt);
        if (!_choices.Select(choice => choice.Choice).SequenceEqual(state.Choices))
        {
            MakeChoices(state, rule);
        }

        UiKit.SetActive(_choicePanel, true);
    }

    private void MakeChoices(RuleStateView state, RuleDefinition? rule)
    {
        foreach (RuleChoiceButton old in _choices)
        {
            _choiceList.RemoveChild(old.Button);
            old.Button.QueueFree();
        }

        _choices.Clear();
        foreach (DefinitionId choice in state.Choices)
        {
            UiButton button = _choiceScene.Instantiate<UiButton>();
            _choiceList.AddChild(button);
            RuleChoiceButton view = button.GetNode<RuleChoiceButton>("%RuleChoiceLogic");
            view.ShowChoice(choice, rule?.SubjectOf(choice));
            button.Pressed += () => Choose(choice);
            _choices.Add(view);
        }
    }

    private void Choose(DefinitionId choice)
    {
        if (_match is not MatchController match || LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false })
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        match.Submit(MatchOrder.Choose(match.LocalSide, choice), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        _open = null;
        UiKit.SetActive(_choicePanel, false);
    }
}

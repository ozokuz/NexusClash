using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Peoples;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.MapEvents;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Peoples;

/// <summary>The neutral peoples of the match, authored in peoples_panel.tscn: a tab for each, and below it what it wants, gives and thinks of every Side, with the buttons for what a player can do there.</summary>
public sealed partial class PeoplesPanel : PanelContainer
{
    [Export] private Container _tabs = null!;
    [Export] private Label _name = null!;
    [Export] private Label _story = null!;
    [Export] private Container _list = null!;
    [Export] private PackedScene _tabScene = null!;
    [Export] private PackedScene _rowScene = null!;

    private readonly List<UiButton> _tabButtons = [];
    private readonly List<EventRow> _rows = [];
    private readonly List<string> _tips = [];
    private MatchController? _match;
    private HumanPlayerInput? _input;
    private MatchView? _shown;
    private int _open;

    /// <summary>Raised when the camera shall go there.</summary>
    public event Action<Vector3>? LookAsked;

    public bool IsOpen => Visible;

    /// <summary>True in a match where peoples live.</summary>
    public bool HasPeoples => _match != null && IsInstanceValid(_match) && _match.LastView?.Peoples.Count > 0;

    /// <summary>A button for each people, in the order of the view.</summary>
    public IReadOnlyList<UiButton> Tabs => _tabButtons;

    /// <summary>The rows shown.</summary>
    public IReadOnlyList<EventRow> Rows => [.. _rows.Where(row => row.Visible)];

    public string Title => _name.Text;

    public void Bind(MatchController? match, HumanPlayerInput? input)
    {
        (_match, _input) = (match, input);
        (_shown, _open) = (null, 0);
        Visible = false;
    }

    public void Toggle()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Visible = !Visible && HasPeoples;
        Refresh();
    }

    /// <summary>Shows the people with number <paramref name="index"/>.</summary>
    public void Open(int index)
    {
        _open = index;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (Visible && !ReferenceEquals(_match?.LastView, _shown))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        if (!Visible || _match?.LastView is not { Peoples.Count: > 0 } view || RulesOf(_match) is not PeoplesRecord rules)
        {
            return;
        }

        _shown = view;
        _open = Mathf.Min(_open, view.Peoples.Count - 1);
        ShowTabs(view);
        PeopleView people = view.Peoples[_open];
        if (MatchConfig.FindPeople(people.People) is not NeutralPeopleDefinition words)
        {
            return;
        }

        UiKit.SetText(_name, words.DisplayName);
        UiKit.SetText(_story, words.Fill(words.Description));
        ShowRows([.. new PeopleRows(people, words, rules, _match, _match.ControlledSeat == null ? null : _input).All()]);
    }

    private static PeoplesRecord? RulesOf(MatchController match) => match.Definitions?.ModeOrDefault(match.Config.Mode).Events?.Peoples;

    private void ShowTabs(MatchView view)
    {
        for (int i = _tabButtons.Count; i < view.Peoples.Count; i++)
        {
            int index = i;
            UiButton tab = _tabScene.Instantiate<UiButton>();
            _tabs.AddChild(tab);
            tab.Pressed += () => Open(index);
            _tabButtons.Add(tab);
        }

        for (int i = 0; i < _tabButtons.Count; i++)
        {
            bool isThere = i < view.Peoples.Count;
            UiKit.SetActive(_tabButtons[i], isThere);
            if (isThere)
            {
                _tabButtons[i].Text = MatchConfig.GetPeopleDisplayName(view.Peoples[i].People);
                _tabButtons[i].Interactable = i != _open;
            }
        }
    }

    private void ShowRows(PeopleRow[] rows)
    {
        for (int i = 0; i < Math.Max(rows.Length, _rows.Count); i++)
        {
            if (i == _rows.Count)
            {
                int index = i;
                EventRow row = _rowScene.Instantiate<EventRow>();
                _list.AddChild(row);
                UiKit.AddTooltip(row, () => new TooltipContent { Title = _tips[index].Length > 0 ? _rows[index].Title : null, Body = _tips[index].Length > 0 ? _tips[index] : null });
                _rows.Add(row);
                _tips.Add(string.Empty);
            }

            UiKit.SetActive(_rows[i], i < rows.Length);
            if (i < rows.Length)
            {
                _rows[i].Show(rows[i].Text);
                _tips[i] = rows[i].Tip;
            }
        }
    }

    private void OnClosePressed() => Toggle();

    private void OnLookPressed()
    {
        if (_match?.LastView is { Events: MapEventsView events } view && _open < view.Peoples.Count)
        {
            LookAsked?.Invoke(events.Grounds[view.Peoples[_open].Ground].Position.ToGodot());
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Mood;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The shelf of a Commons, authored in commons_bar.tscn: for its own player a button for each comfort that puts it on the shelf or takes it off, and one for the
/// door. A rival only reads what is on it, or that the door is locked.
/// </summary>
public sealed partial class CommonsBar : VBoxContainer
{
    [Export] private Label _title = null!;
    [Export] private Container _rowsRoot = null!;
    [Export] private PackedScene _rowScene = null!;
    [Export] private UiButton _doorButton = null!;

    private readonly List<UiButton> _rows = [];
    private BuildingView? _building;
    private MatchController? _match;
    private DefinitionId[] _comforts = [];

    public string TitleText => IsVisibleInTree() ? _title.Text : string.Empty;
    public UiButton DoorButton => _doorButton;

    /// <summary>The button for <paramref name="comfort"/>; null when there is none.</summary>
    public UiButton? ButtonOf(DefinitionId comfort) => System.Array.IndexOf(_comforts, comfort) is >= 0 and int index ? _rows[index] : null;

    public override void _Ready() => UiKit.AddTooltip(_doorButton, () => _building?.Commons is { IsLocked: true }
        ? new TooltipContent { Title = "Open the door", Body = "Every rival who sees the Commons sees again what is on its shelf." }
        : new TooltipContent { Title = "Lock the door", Body = "No rival sees what is on the shelf. Your people have their comforts all the same." });

    /// <summary>Shows the shelf of <paramref name="building"/>, with buttons when the player <paramref name="controls"/> it; hides for anything but a Commons.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (building.Commons is not CommonsView commons || match?.Config is not MatchConfig config)
        {
            Clear();
            return;
        }

        (_building, _match) = (building, match);
        _comforts = controls ? [.. match.LastView?.SideOf(building.Side)?.Mood?.Comforts.Select(comfort => comfort.Good) ?? []] : [];
        int rows = config.Buildings.Find(building.Definition)?.ShelfRows ?? 0;
        string names = string.Join(", ", commons.Rows.Select(config.Goods.GetDisplayName));
        UiKit.SetText(_title, commons.People is int people ? $"On the shelf ({commons.Rows.Count} of {rows} rows), for {MoodText.People(people)} near it"
            : commons.IsLocked ? "The door is locked: nobody sees the shelf"
            : names.Length > 0 ? $"On its shelf: {names}" : "Its shelf is empty");
        while (_rows.Count < _comforts.Length)
        {
            UiButton added = _rowScene.Instantiate<UiButton>();
            int index = _rows.Count;
            _rowsRoot.AddChild(added);
            added.Pressed += () => PressRow(index);
            UiKit.AddTooltip(added, () => RowTooltip(index));
            _rows.Add(added);
        }

        UiKit.SetActive(_rowsRoot, _comforts.Length > 0);
        for (int i = 0; i < _rows.Count; i++)
        {
            UiKit.SetActive(_rows[i], i < _comforts.Length);
            if (i < _comforts.Length)
            {
                bool isOn = commons.Rows.Contains(_comforts[i]);
                _rows[i].Text = config.Goods.GetDisplayName(_comforts[i]);
                _rows[i].ThemeTypeVariation = isOn ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
                _rows[i].Interactable = isOn || commons.Rows.Count < rows;
            }
        }

        UiKit.SetActive(_doorButton, controls);
        _doorButton.Text = commons.IsLocked ? "Open the door" : "Lock the door";
        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the button in commons_bar.tscn.</summary>
    public void OnDoorPressed()
    {
        if (_building is { Commons: CommonsView commons } building)
        {
            HudOrders.Give(this, _match, MatchOrder.LockCommons(building.Side, building.Id, !commons.IsLocked));
        }
    }

    private void PressRow(int index)
    {
        if (_building is { Commons: CommonsView commons } building && index < _comforts.Length)
        {
            HudOrders.Give(this, _match, MatchOrder.SetShelf(building.Side, building.Id, _comforts[index], !commons.Rows.Contains(_comforts[index])));
        }
    }

    private TooltipContent RowTooltip(int index)
    {
        if (_building?.Commons is not CommonsView commons || index >= _comforts.Length || _match?.LastView?.SideOf(_building.Side)?.Mood is not MoodView mood
            || _match.Config.MoodOf(_building.Side) is not MoodDefinition rules || rules.ComfortOf(_comforts[index]) is not ComfortDefinition comfort)
        {
            return new TooltipContent();
        }

        string name = _match.Config.Goods.GetDisplayName(_comforts[index]);
        ComfortView had = mood.Comforts[index];
        bool isOn = commons.Rows.Contains(_comforts[index]);
        string kind = comfort.IsLuxury ? $" A luxury: the same one alone counts {rules.OldLuxuryHalves * 50}% from its second cycle on." : string.Empty;
        string flat = comfort.GoesFlat ? " What is left of it after a Storm has gone flat." : string.Empty;
        return new TooltipContent
        {
            Title = isOn ? $"Take {name} off the shelf" : $"Put {name} on the shelf",
            Body = $"One does for {MoodText.People(comfort.PeoplePerGood)} from one Storm to the next.{kind}{flat} After {rules.HabitCycles} cycles in a row it is a habit: people miss it whenever it is gone.",
            Warning = had.IsHabit ? $"{name} is a habit already." : null!,
        };
    }
}

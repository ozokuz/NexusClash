using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// Who is inside a selected building in the selection panel: how many crew it and how fast that makes it work, how many wait there for a Storm to pass,
/// a row for each of them that lets that one out, and a button that lets everyone out.
/// </summary>
public sealed partial class SelectionPanelView
{
    [Export] private VBoxContainer _crewRoot = null!;
    [Export] private Label _crewText = null!;
    [Export] private VBoxContainer _crewRows = null!;
    [Export] private PackedScene _crewRowScene = null!;
    [Export] private UiButton _releaseAllButton = null!;

    private readonly List<UiButton> _crewRowButtons = [];
    private EntityId[] _shownCrew = [];

    /// <summary>Raised when the player lets Units out of a building; no Units means its whole crew.</summary>
    public event Action<Building, IReadOnlyList<EntityId>>? CrewReleaseRequested;

    /// <summary>"Crew 2/3, speed 100%", "Sheltering 4/12"; empty when the selected building takes neither.</summary>
    public string CrewText => _crewRoot.Visible ? _crewText.Text : string.Empty;

    /// <summary>A button for each Unit inside, which lets that one out; disabled for a viewer who doesn't control the building.</summary>
    public IReadOnlyList<UiButton> CrewRows => _crewRoot.Visible ? _crewRowButtons : [];
    public UiButton ReleaseAllButton => _releaseAllButton;

    /// <summary>Shows the crew inside <paramref name="interior"/>; nothing for a building without one, or Units.</summary>
    /// <param name="hasSpeed">False for one where all that counts is that somebody is there.</param>
    private void RefreshCrew(InteriorView? interior, bool isMine, bool hasSpeed = true)
    {
        bool isShown = interior is { CrewSpeed: not null } or { ShelterPlaces: > 0 };
        UiKit.SetActive(_crewRoot, isShown);
        if (!isShown)
        {
            return;
        }

        int sheltering = interior!.Units.Count(unit => unit.IsSheltering);
        int working = interior.Units.Count(unit => unit is { IsSheltering: false, HurtSeconds: null });
        string crewLine = interior.CrewSpeed is float speed ? $"Crew {working}/{interior.Places}{(hasSpeed ? $", speed {Mathf.RoundToInt(speed * 100f)}%" : string.Empty)}" : string.Empty;
        string text = interior.ShelterPlaces > 0 ? $"{crewLine}{(crewLine.Length > 0 ? "\n" : string.Empty)}Sheltering {sheltering}/{interior.ShelterPlaces}" : crewLine;
        int hungry = interior.Units.Count(unit => unit.IsHungry);
        text = hungry > 0 ? $"{text}\n{hungry} hungry, {(hungry == 1 ? "who works" : "who work")} slower" : text;
        UiKit.SetText(_crewText, interior.IsClosed ? $"{text}\n{ClosedText()}" : text);
        EntityId[] inside = [.. interior.Units.Select(unit => unit.Id)];
        if (!inside.SequenceEqual(_shownCrew))
        {
            _shownCrew = inside;
            MakeCrewRows(interior);
        }

        for (int i = 0; i < _crewRowButtons.Count; i++)
        {
            _crewRowButtons[i].Interactable = isMine;
            string name = NameOf(interior.Units[i].Definition);
            _crewRowButtons[i].Text = interior.Units[i].HurtSeconds is float hurt ? PostText.Release(name, hurt) : WorkshopText.Release(name, interior.Units[i].RestSeconds);
        }

        UiKit.SetActive(_releaseAllButton, isMine && inside.Length > 0);
    }

    private void MakeCrewRows(InteriorView interior)
    {
        foreach (UiButton old in _crewRowButtons)
        {
            _crewRows.RemoveChild(old);
            old.QueueFree();
        }

        _crewRowButtons.Clear();
        foreach (InsideUnitView unit in interior.Units)
        {
            UiButton row = _crewRowScene.Instantiate<UiButton>();
            row.Name = $"CrewRow_{unit.Id}";
            _crewRows.AddChild(row);
            EntityId id = unit.Id;
            row.Pressed += () => RequestRelease([id]);
            _crewRowButtons.Add(row);
        }
    }

    /// <summary>Connected to the Release all button in selection_panel.tscn.</summary>
    public void OnReleaseAllClicked() => RequestRelease([]);

    private void RequestRelease(IReadOnlyList<EntityId> units)
    {
        if (_selection?.SelectedBuilding is Building building)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            CrewReleaseRequested?.Invoke(building, units);
        }
    }
}

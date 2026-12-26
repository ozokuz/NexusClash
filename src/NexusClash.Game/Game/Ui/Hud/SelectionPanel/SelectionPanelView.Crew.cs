using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// Who is inside a selected building in the selection panel: how many crew it and how fast that makes it work, how many wait there for a Storm to pass,
/// a row for each of the crew that lets that one out, one for all who shelter of a kind, and a button that lets everyone out. People of the player in another Side's Shelter are shown the same way.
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
    private InsideUnitView[][] _crewGroups = [];

    /// <summary>Raised when the player lets Units out of a building; no Units means its whole crew.</summary>
    public event Action<Building, IReadOnlyList<EntityId>>? CrewReleaseRequested;

    /// <summary>"Crew 2/3, speed 100%", "Sheltering 4/12"; empty when the selected building takes neither.</summary>
    public string CrewText => _crewRoot.Visible ? _crewText.Text : string.Empty;

    /// <summary>A button for each of the crew, and for each kind of those who shelter, which lets one out; disabled for a viewer who doesn't control the building.</summary>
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
        _crewGroups = [.. interior.Units.GroupBy(unit => unit is { IsSheltering: true, HurtSeconds: null } ? (unit.Definition, unit.IsGuest, EntityId.None) : (unit.Definition, unit.IsGuest, unit.Id)).Select(group => group.ToArray())];
        EntityId[] inside = [.. _crewGroups.Select(group => group[0].Id)];
        if (!inside.SequenceEqual(_shownCrew))
        {
            _shownCrew = inside;
            MakeCrewRows();
        }

        for (int i = 0; i < _crewRowButtons.Count; i++)
        {
            InsideUnitView first = _crewGroups[i][0];
            _crewRowButtons[i].Interactable = isMine && first is { IsGuest: false, WaitsFor: null };
            string name = NameOf(first.Definition);
            _crewRowButtons[i].Text = first.IsGuest ? $"Guests: {name}{Times(_crewGroups[i].Length)}"
                : first.WaitsFor is { } remedy ? PostText.Waits(name, (_match?.Config.Goods ?? MatchGoods.Shipped).GetDisplayName(remedy))
                : first.HurtSeconds is float hurt ? PostText.Release(name, hurt)
                : $"{WorkshopText.Release(name, first.IsSheltering ? 0f : first.RestSeconds)}{Times(_crewGroups[i].Length)}";
        }

        UiKit.SetActive(_releaseAllButton, isMine && _crewRowButtons.Exists(row => row.Interactable));
    }

    private void MakeCrewRows()
    {
        foreach (UiButton old in _crewRowButtons)
        {
            _crewRows.RemoveChild(old);
            old.QueueFree();
        }

        _crewRowButtons.Clear();
        for (int i = 0; i < _crewGroups.Length; i++)
        {
            int index = i;
            UiButton row = _crewRowScene.Instantiate<UiButton>();
            row.Name = $"CrewRow_{_crewGroups[i][0].Id}";
            _crewRows.AddChild(row);
            row.Pressed += () => RequestRelease([_crewGroups[index][0].Id]);
            _crewRowButtons.Add(row);
        }
    }

    private static string Times(int count) => count > 1 ? $" (1 of {count})" : string.Empty;

    /// <summary>The player's people inside another Side's <paramref name="building"/>, as far as places there are kept for them; null when there are none.</summary>
    private InteriorView? LodgersIn(BuildingView building)
    {
        if (_match?.ControlledSeat is not SideId own || own == building.Side || _match.LastView?.SideOf(own)?.Offers is not OffersView offers)
        {
            return null;
        }

        LodgingView[] kept = [.. offers.Lodgings.Where(lodging => !lodging.IsHost && lodging.Rooms.Contains(building.Id))];
        return kept.Length == 0 ? null : new InteriorView(0, IsClosed: false, [.. kept.SelectMany(lodging => lodging.Lodgers).Where(lodger => lodger.Building == building.Id).Select(lodger => lodger.Unit)])
        {
            ShelterPlaces = kept.Sum(lodging => lodging.Places),
        };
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

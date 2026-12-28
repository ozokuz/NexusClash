using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Reasons;

namespace NexusClash.Ui.Hud;

/// <summary>What stands still, in the HUD: the signs over buildings, and the panel with the causes. A click on either selects the building, whose panel tells the chain.</summary>
public sealed partial class ArenaHudController
{
    [Export] private StandstillSigns _signs = null!;
    [Export] private AlarmList _alarms = null!;

    public StandstillSigns StandstillSigns => _signs;
    public AlarmList Alarms => _alarms;

    private void ListenForAlarms()
    {
        _signs.BuildingPicked += id => SelectStopped(id);
        _alarms.BuildingPicked += id =>
        {
            if (SelectStopped(id) is Building building)
            {
                LookAt(building.GlobalPosition);
            }
        };
    }

    private void BindReasons(MatchController? match)
    {
        _signs.Bind(match);
        _alarms.Bind(match);
    }

    private Building? SelectStopped(EntityId id)
    {
        if (_boundMatch?.TryGetBuilding(id, out Building? building) != true)
        {
            return null;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _selectionManager?.SelectSingleBuilding(building);
        return building;
    }
}

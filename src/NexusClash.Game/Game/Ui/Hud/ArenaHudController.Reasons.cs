using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Ui.Hud.Reasons;

namespace NexusClash.Ui.Hud;

/// <summary>What stands still, in the HUD: the signs over buildings, and the alarms below the Stockpile bar, or below the Rule states when those reach further down. A click on either selects the building, whose panel tells the chain.</summary>
public sealed partial class ArenaHudController
{
    [Export] private StandstillSigns _signs = null!;
    [Export] private AlarmList _alarms = null!;

    private Vector2 _alarmsCorner;

    public StandstillSigns StandstillSigns => _signs;
    public AlarmList Alarms => _alarms;

    private void MakeRoomForAlarms()
    {
        _alarmsCorner = new Vector2(_alarms.OffsetLeft, _alarms.OffsetTop);
        _signs.BuildingPicked += id => SelectStopped(id);
        _alarms.BuildingPicked += id =>
        {
            if (SelectStopped(id) is Building building)
            {
                ReasonPlaces.JumpTo(this, building.GlobalPosition);
            }
        };
        foreach (Control panel in new[] { _ruleStatesRoot, _ruleStates.OwnPanel, _ruleStates.OthersPanel, _stockpileBar.Panel, _power })
        {
            panel.ItemRectChanged += PlaceAlarms;
            panel.VisibilityChanged += PlaceAlarms;
        }

        PlaceAlarms();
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

    private void PlaceAlarms()
    {
        float top = _alarmsCorner.Y;
        foreach (Control panel in new[] { _stockpileBar.Panel, _power, _ruleStates.OwnPanel, _ruleStates.OthersPanel })
        {
            top = panel.Visible ? Mathf.Max(top, panel.GetGlobalRect().End.Y + RuleStatesGap) : top;
        }

        MoveTo(_alarms, new Vector2(_alarmsCorner.X, top));
    }
}

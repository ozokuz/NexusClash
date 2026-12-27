using System.Linq;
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
    [Export] private Control _idleFinderRoot = null!;

    private const float PlentyOfRoom = 60f;
    private const int FewestButtonsInARow = 3;

    private Vector2 _alarmsCorner;
    private Vector2 _idleFinderCorner;

    public StandstillSigns StandstillSigns => _signs;
    public AlarmList Alarms => _alarms;

    private void MakeRoomForAlarms()
    {
        _alarmsCorner = new Vector2(_alarms.OffsetLeft, _alarms.OffsetTop);
        _idleFinderCorner = new Vector2(_idleFinderRoot.OffsetLeft, _idleFinderRoot.OffsetTop);
        _signs.BuildingPicked += id => SelectStopped(id);
        _alarms.BuildingPicked += id =>
        {
            if (SelectStopped(id) is Building building)
            {
                ReasonPlaces.JumpTo(this, building.GlobalPosition);
            }
        };
        _alarms.DealPicked += other =>
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _trade.OpenFor(other);
        };
        foreach (Control panel in new[] { _ruleStatesRoot, _ruleStates.OwnPanel, _ruleStates.OthersPanel, _stockpileBar.Panel, _spectatorPanel.Panel, _power, _topLeftButtons })
        {
            panel.ItemRectChanged += PlaceAlarms;
            panel.VisibilityChanged += PlaceAlarms;
        }

        _idleFinderRoot.Resized += PlaceAlarms;
        _panels.LayoutChanged += PlaceAlarms;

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

    /// <summary>Puts the buttons in the corner into as few rows as keep them clear of the Stockpile bar or a Spectator's panel, which begins at <paramref name="bar"/>, and into fewer again only once there is plenty of room.</summary>
    /// <returns>True for more than one row.</returns>
    private bool FoldButtons(float bar)
    {
        Control[] shown = [.. _topLeftButtons.GetChildren().OfType<Control>().Where(button => button.Visible)];
        int before = _topLeftButtons.Columns;
        int columns = Mathf.Max(shown.Length, FewestButtonsInARow);
        for (int rows = 2; columns > FewestButtonsInARow && _topLeftButtons.Position.X + WidthOf(columns) + (columns <= before ? RuleStatesGap : PlentyOfRoom) > bar; rows++)
        {
            columns = Mathf.Max(FewestButtonsInARow, Mathf.CeilToInt(shown.Length / (float)rows));
        }

        _topLeftButtons.Columns = columns;
        return shown.Length > columns;

        float WidthOf(int count) => Enumerable.Range(0, count).Sum(column => shown.Where((_, i) => i % count == column).Select(button => button.GetCombinedMinimumSize().X).DefaultIfEmpty().Max())
            + (_topLeftButtons.GetThemeConstant("h_separation") * (count - 1));
    }

    private void PlaceAlarms()
    {
        float top = _alarmsCorner.Y;
        foreach (Control panel in new[] { _stockpileBar.Panel, _power, _ruleStates.OwnPanel, _ruleStates.OthersPanel })
        {
            top = panel.Visible ? Mathf.Max(top, panel.GetGlobalRect().End.Y + RuleStatesGap) : top;
        }

        // A Faction with many kinds of Units has no room for their counts beside a long list of Goods. They come back only once there is
        // plenty, as the list gets wider and narrower with its numbers.
        float gap = _idleFinderRoot.OffsetTop == _idleFinderCorner.Y ? RuleStatesGap : PlentyOfRoom;
        float end = _idleFinderCorner.X + _idleFinderRoot.GetCombinedMinimumSize().X + gap;
        float bar = new Control[] { _stockpileBar.Panel, _spectatorPanel.Panel }.Where(panel => panel.Visible).Select(panel => panel.GetGlobalRect().Position.X).DefaultIfEmpty(float.MaxValue).Min();
        // In two rows the buttons take the place of the counts.
        bool isFolded = FoldButtons(bar);
        bool isCramped = isFolded || end > bar;
        // The panels keep clear of the counts, and the Rule states of the panels: so the counts don't follow those down.
        MoveTo(_idleFinderRoot, isCramped ? new Vector2(_idleFinderCorner.X, Mathf.Max(top - _ruleStatesDrop, _idleFinderCorner.Y)) : _idleFinderCorner);
        top += isCramped ? _idleFinderRoot.GetCombinedMinimumSize().Y + RuleStatesGap : 0f;
        MoveTo(_alarms, _panels.Below(new Rect2(_alarmsCorner.X, top, _alarms.GetCombinedMinimumSize())).Position);
    }
}

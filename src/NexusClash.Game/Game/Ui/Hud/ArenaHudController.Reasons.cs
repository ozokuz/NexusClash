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

    private const float PlentyOfRoom = 60f;
    private const int ButtonsInARow = 5;
    private const int ButtonsWhenFolded = 3;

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
        _alarms.DealPicked += other =>
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _trade.OpenFor(other);
        };
        foreach (Control panel in new[] { _ruleStatesRoot, _ruleStates.OwnPanel, _ruleStates.OthersPanel, _stockpileBar.Panel, _power, _topLeftButtons })
        {
            panel.ItemRectChanged += PlaceAlarms;
            panel.VisibilityChanged += PlaceAlarms;
        }

        _idleFinderRoot.Resized += PlaceAlarms;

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

    /// <summary>Puts the buttons in the corner into two rows where one would reach under the Stockpile bar, which begins at <paramref name="bar"/>, and back into one once there is plenty of room.</summary>
    /// <returns>True for two rows.</returns>
    private bool FoldButtons(float bar)
    {
        Control[] shown = [.. _topLeftButtons.GetChildren().OfType<Control>().Where(button => button.Visible)];
        float oneRow = shown.Sum(button => button.GetCombinedMinimumSize().X) + (_topLeftButtons.GetThemeConstant("h_separation") * (shown.Length - 1));
        float gap = _topLeftButtons.Columns == ButtonsInARow ? RuleStatesGap : PlentyOfRoom;
        bool isFolded = _topLeftButtons.Position.X + oneRow + gap > bar;
        _topLeftButtons.Columns = isFolded ? ButtonsWhenFolded : ButtonsInARow;
        return isFolded && shown.Length > ButtonsWhenFolded;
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
        float gap = _idleFinderSpot == _idleFinderCorner ? RuleStatesGap : PlentyOfRoom;
        float end = _idleFinderCorner.X + _idleFinderRoot.GetCombinedMinimumSize().X + gap;
        bool isBarBeside = _stockpileBar.Panel.Visible && !_market.Panel.Visible;
        float bar = _stockpileBar.Panel.GetGlobalRect().Position.X;
        // In two rows the buttons take the place of the counts.
        bool isFolded = FoldButtons(isBarBeside ? bar : float.MaxValue);
        bool isCramped = isFolded || (isBarBeside && end > bar);
        _idleFinderSpot = isCramped ? new Vector2(_idleFinderCorner.X, top) : _idleFinderCorner;
        PlaceAroundMarket();
        top += isCramped ? _idleFinderRoot.GetCombinedMinimumSize().Y + RuleStatesGap : 0f;
        MoveTo(_alarms, new Vector2(_alarmsCorner.X, top));
    }
}

using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.World;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Hud.Weather;

/// <summary>The patience all Sides share, authored in patience_board.tscn: the number, what each Side took, gave and planted, and a button for each thing the player can give.</summary>
public sealed partial class PatienceBoard : PanelContainer
{
    [Export] private Label _title = null!;
    [Export] private Label _deeds = null!;

    /// <summary>One for each thing a world takes; those it has no use for stay hidden.</summary>
    [Export] private UiButton[] _gives = [];

    private MatchController? _match;
    private SideId _side;
    private ValueList<PatienceCare> _cares = [];

    public string Title => _title.Text;
    public string Deeds => _deeds.Text;
    public System.Collections.Generic.IReadOnlyList<UiButton> Gives => _gives;

    public override void _Ready()
    {
        for (int i = 0; i < _gives.Length; i++)
        {
            int index = i;
            _gives[i].Pressed += () => Give(index);
        }
    }

    public void Clear()
    {
        _match = null;
        UiKit.SetActive(this, false);
    }

    public void Refresh(MatchController match, MatchView view, PatienceView patience, PatienceDefinition words)
    {
        if (_match != match)
        {
            _match = match;
            _cares = words.ToRecord().Cares;
        }

        UiKit.SetActive(this, true);
        UiKit.SetText(_title, $"{words.DisplayName} {patience.Left} of 100");
        UiKit.SetText(_deeds, string.Join("\n", view.Sides.Select(side => $"{(match.Controls(side.Side) ? "You" : SideNames.Of(side.Side))}: {PatienceText.DeedsOf(patience, side.Side, match.Config)}")));
        bool mayGive = match.ControlledSeat is SideId;
        _side = match.ControlledSeat ?? SideId.Neutral;
        for (int i = 0; i < _gives.Length; i++)
        {
            bool isThere = mayGive && i < _cares.Count;
            UiKit.SetActive(_gives[i], isThere);
            if (isThere)
            {
                _gives[i].Text = PatienceText.Give(_cares[i], view.Sides.Count, match.Config);
            }
        }
    }

    private void Give(int index)
    {
        if (_match != null)
        {
            HudOrders.Give(this, _match, MatchOrder.GivePatience(_side, _cares[index].Good));
        }
    }
}

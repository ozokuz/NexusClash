using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Buyouts;
using NexusClash.World;

namespace NexusClash.Ui.World;

/// <summary>
/// The clock of a running Final Call over the HQ of the Side it is on, in its buyer's colour (final_call_clock.tscn). It stands there only for who knows
/// where the HQ is: the rivals panel shows every Final Call to everybody.
/// </summary>
public sealed partial class FinalCallClocks : Node
{
    [Export] private PackedScene _clockScene = null!;

    /// <summary>How far above an HQ's ground its clock hangs, in metres.</summary>
    [Export] private float _height;

    private readonly List<Label3D> _clocks = [];
    private MatchController? _match;
    private MatchView? _shown;

    /// <summary>The clocks that hang somewhere now.</summary>
    public IEnumerable<Label3D> Shown => _clocks.Where(clock => clock.Visible);

    public void Bind(MatchController? match) => (_match, _shown) = (match, null);

    public override void _Process(double delta)
    {
        if (_match == null || !IsInstanceValid(_match) || ReferenceEquals(_match.LastView, _shown))
        {
            return;
        }

        _shown = _match.LastView;
        int used = 0;
        if (_shown is { Buyouts: BuyoutsView buyouts } view && _match.Definitions is MatchDefinitions definitions)
        {
            foreach (FinalCall call in buyouts.FinalCalls)
            {
                foreach (BuildingView hq in view.Buildings.Where(building => building.Side == call.Side && definitions.GetBuilding(building.Definition).IsHq))
                {
                    ShowClock(used++, call, hq.Position.ToGodot(), view.Tick);
                }
            }
        }

        for (int i = used; i < _clocks.Count; i++)
        {
            _clocks[i].Visible = false;
        }
    }

    private void ShowClock(int index, FinalCall call, Vector3 at, long tick)
    {
        if (index == _clocks.Count)
        {
            Label3D made = _clockScene.Instantiate<Label3D>();
            AddChild(made);
            _clocks.Add(made);
        }

        Label3D clock = _clocks[index];
        clock.GlobalPosition = at + (Vector3.Up * _height);
        clock.Text = $"{BuyoutText.Clock(call.EndsAt - tick)}\n{BuyoutText.Offer(call.Buyer, call.Side, _match!.ControlledSeat)}";
        clock.Modulate = SidePaletteResource.Default.Of(call.Buyer).Colour;
        clock.Visible = true;
    }
}

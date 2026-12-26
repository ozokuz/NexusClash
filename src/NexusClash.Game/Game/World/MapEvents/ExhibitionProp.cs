using System;
using System.Linq;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.MapEvents;

namespace NexusClash.World.MapEvents;

/// <summary>The stage of the Exhibition with a table for each Side. A cloth lies on what was brought until it is over; then everybody sees what it was, and the medal.</summary>
public sealed partial class ExhibitionProp : MapEventProp
{
    [Export] private Node3D[] _tables = [];
    [Export] private Node3D _medal = null!;
    [Export] private PackedScene _crate = null!;
    [Export] private StandardMaterial3D _tint = null!;
    [Export] private float _staySeconds = 12f;

    private MatchController? _match;
    private SideId[] _sides = [];
    private int _amount;
    private bool _hasShown;

    public override void Show(MapEventView mapEvent, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(match);
        _match = match;
        _amount = MatchConfig.FindMapEvent(mapEvent.Event)?.Contest?.ToRecord() is ShowInSecret rules ? rules.Amount : 0;
        _sides = [.. match.LastView!.Sides.Select(side => side.Side)];
        if (mapEvent.Contest is ShowInSecretView view)
        {
            _hasShown = view.Crates.Any(crate => crate.Side == match.LocalSide);
            for (int i = 0; i < _tables.Length; i++)
            {
                _tables[i].Visible = i < _sides.Length;
                ClothOf(i).Visible = i < _sides.Length && view.Crates.Any(crate => crate.Side == _sides[i]);
            }
        }
    }

    /// <summary>The finest there is: whoever wants to show another takes a button of the board.</summary>
    public override EventWork? WorkAt(Vector3 point) =>
        _match == null || _hasShown || ShowInSecretBoard.ChoicesOf(_match, _amount).FirstOrDefault() is not GoodRecord good ? null : new BringWork(good.Id);

    public override void Leave()
    {
        if (_match?.LastView?.Events?.Last?.Contest is not ShowInSecretView { Crates.Count: > 0 } view)
        {
            base.Leave();
            return;
        }

        _hasShown = true;
        foreach (ShownCrate crate in view.Crates)
        {
            int table = Array.IndexOf(_sides, crate.Side);
            if (table < 0 || table >= _tables.Length || crate.Good is not DefinitionId good)
            {
                continue;
            }

            ClothOf(table).Visible = false;
            Node3D shown = _crate.Instantiate<Node3D>();
            _tables[table].GetNode("GoodsPoint").AddChild(shown);
            if (shown.FindChild("Goods", recursive: true, owned: false) is MeshInstance3D goods)
            {
                var tint = (StandardMaterial3D)_tint.Duplicate();
                tint.AlbedoColor = _match.Config.GetGoodDefinition(good)?.BarColor ?? Colors.White;
                goods.MaterialOverride = tint;
            }

            if (crate.Side == view.Finest)
            {
                _medal.Visible = true;
                _medal.GlobalPosition = _tables[table].GetNode<Node3D>("GoodsPoint").GlobalPosition + new Vector3(0f, 0.7f, 0f);
            }
        }

        Tween tween = CreateTween();
        tween.TweenInterval(_staySeconds);
        tween.TweenCallback(Callable.From(QueueFree));
    }

    private Node3D ClothOf(int table) => _tables[table].GetNode<Node3D>("Cloth");
}

using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Carts;

/// <summary>Draws the Carts the local viewer's <see cref="MatchView"/> holds and the signs at crossings.</summary>
public sealed partial class CartViews : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _cartScene = null!;
    [Export] private PackedScene _signScene = null!;

    /// <summary>Where a sign stands beside the middle of its crossing, out of the way of the Carts.</summary>
    [Export] private Vector3 _signOffset;

    private readonly Dictionary<EntityId, CartVisual> _carts = [];
    private readonly Dictionary<int, Node3D> _signs = [];
    private readonly HashSet<EntityId> _gone = [];
    private long _shownTick;

    /// <summary>The Carts that are drawn now, by their id.</summary>
    public IReadOnlyDictionary<EntityId, CartVisual> Carts => _carts;

    /// <summary>The signs that are drawn now, by the cell of their crossing.</summary>
    public IReadOnlyDictionary<int, Node3D> Signs => _signs;

    public static CartViews? FindFor(MatchController? match) => match?.GetNodeOrNull<CartViews>("%Carts");

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }
    }

    private void Draw(MatchView view)
    {
        if (view.Carts is not CartsView shown || _matchController is not MatchController match)
        {
            return;
        }

        float seconds = (view.Tick - _shownTick) * TickRate.TickSeconds;
        _shownTick = view.Tick;
        _gone.Clear();
        _gone.UnionWith(_carts.Keys);
        foreach (CartView cart in shown.Carts)
        {
            if (!_gone.Remove(cart.Id))
            {
                CartVisual made = _cartScene.Instantiate<CartVisual>();
                AddChild(made);
                _carts.Add(cart.Id, made);
            }

            _carts[cart.Id].ShowView(cart, cart.Load is { } load ? match.Config.Goods.Find(load.Good) : null, seconds);
        }

        foreach (EntityId id in _gone)
        {
            _carts[id].QueueFree();
            _carts.Remove(id);
        }

        DrawSigns(match, shown.Crossings);
    }

    private void DrawSigns(MatchController match, IEnumerable<CrossingView> crossings)
    {
        HashSet<int> gone = [.. _signs.Keys];
        foreach (CrossingView crossing in crossings)
        {
            if (crossing.FirstAlongX is not bool alongX)
            {
                continue;
            }

            if (!gone.Remove(crossing.Cell))
            {
                Node3D sign = _signScene.Instantiate<Node3D>();
                AddChild(sign);
                _signs.Add(crossing.Cell, sign);
                sign.Position = CenterOf(match, crossing.Cell) + _signOffset;
            }

            _signs[crossing.Cell].Rotation = new Vector3(0f, alongX ? Mathf.Pi / 2f : 0f, 0f);
        }

        foreach (int cell in gone)
        {
            _signs[cell].QueueFree();
            _signs.Remove(cell);
        }
    }

    /// <summary>The middle of <paramref name="cell"/> of the Build grid, on the ground.</summary>
    public static Vector3 CenterOf(MatchController match, int cell)
    {
        System.ArgumentNullException.ThrowIfNull(match);
        var grid = BuildGrid.For(match.StartSettings());
        return match.OnGround(grid.CellCenter(cell % grid.CellsX, cell / grid.CellsX).ToGodot());
    }
}

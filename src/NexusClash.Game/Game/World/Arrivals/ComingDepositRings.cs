using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Arrivals;

/// <summary>Draws a ring where each Deposit will come down that everybody was told of, through any fog.</summary>
public sealed partial class ComingDepositRings : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _ringScene = null!;

    private readonly Dictionary<EntityId, ComingDepositRing> _rings = [];

    /// <summary>The rings drawn now, by id.</summary>
    public IReadOnlyDictionary<EntityId, ComingDepositRing> Rings => _rings;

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
        if (view.ComingDeposits.Count == 0 && _rings.Count == 0)
        {
            return;
        }

        foreach (EntityId gone in _rings.Keys.Where(id => view.ComingDeposits.All(coming => coming.Id != id)).ToArray())
        {
            _rings[gone].QueueFree();
            _rings.Remove(gone);
        }

        foreach (ComingDepositView coming in view.ComingDeposits)
        {
            Environments.FillDefinition? fill = _matchController!.Config.FindFill(coming.Fill);
            if (!_rings.TryGetValue(coming.Id, out ComingDepositRing? ring))
            {
                ring = _ringScene.Instantiate<ComingDepositRing>();
                AddChild(ring);
                ring.Begin(coming, fill, _matchController);
                _rings.Add(coming.Id, ring);
            }

            ring.ShowView(coming, fill);
        }
    }
}

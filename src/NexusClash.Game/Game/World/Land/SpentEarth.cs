using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Land;

/// <summary>
/// Leaves bare earth where a Deposit was used up. It goes by what the viewer saw last, so it gives nothing away about one out of sight, and it goes again when the Deposit comes back or
/// a Replay jumps to before.
/// </summary>
public sealed partial class SpentEarth : Node
{
    private readonly LandMesh _land;
    private readonly HashSet<Vector2> _shown = [];
    private MatchController? _match;

    public SpentEarth(LandMesh land)
    {
        _land = land;
        Name = nameof(SpentEarth);
    }

    /// <summary>The middles of the bare patches.</summary>
    public IReadOnlyCollection<Vector2> Shown => _shown;

    public void Follow(MatchController match)
    {
        _match = match;
        _match.ViewUpdated += Draw;
    }

    public override void _ExitTree()
    {
        if (_match != null)
        {
            _match.ViewUpdated -= Draw;
            _match = null;
        }
    }

    private void Draw(MatchView view)
    {
        HashSet<Vector2> spent = [.. view.Deposits.Where(deposit => deposit.IsDepleted).Select(deposit => MapSpots.Flat(deposit.Position))];
        if (spent.SetEquals(_shown))
        {
            return;
        }

        foreach (Vector2 spot in _shown.Except(spent).ToArray())
        {
            _shown.Remove(spot);
            _land.SetSpent(spot, false);
        }

        foreach (Vector2 spot in spent.Except(_shown).ToArray())
        {
            _shown.Add(spot);
            _land.SetSpent(spot, true);
        }

        _land.RedrawBeyond();
    }
}

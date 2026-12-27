using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Tracks (<see cref="RoadsRecord.Track"/>): roads that are there as soon as they are drawn, for nothing, and grow over when nobody has used
/// them for a while. Carts go at a walk there, and one that a Storm finds on it is stuck until the ground is dry again.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often somebody on a Track is noticed: nobody crosses a cell in less.</summary>
    private const int TrackLookTicks = 5;

    /// <summary>How often Tracks that nobody uses go.</summary>
    private const int TrackGoneTicks = 60;

    /// <summary>True for a Cart on a Track while the ground is soft: no cover helps it, but a Ruin that turns every Storm away keeps the ground dry.</summary>
    internal bool IsBogged(CartState cart) => (IsStormOn || MudNow != null) && IsOnTrack(cart) && !IsStormTurned(cart.Position);

    private bool IsOnTrack(CartState cart) => _roads is { HasTracks: true } roads && cart.IsOnRoad && roads.At(cart.Position).Kind == RoadKind.Track;

    /// <summary>True when roads of <paramref name="kind"/> lie there as soon as <paramref name="side"/> has drawn them.</summary>
    private bool LaysAtOnce(SideId side, RoadKind kind) => LaysAtOnce(side) || Mode.Roads!.Of(kind).DigSeconds <= 0f;

    private void TickTracks(RoadNetwork roads)
    {
        if (!roads.HasTracks || _tick % TrackLookTicks != 0 || roads.Rules.Track is not RoadKindRecord rules)
        {
            return;
        }

        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Mover.IsMoving && roads.Grid.TryCellAt(unit.Position, out int x, out int z))
            {
                roads.NoteUse(roads.IndexOf(x, z));
            }
        }

        foreach (CartState cart in _fleet?.Carts ?? [])
        {
            for (int step = cart.Front - CartState.Length; cart.IsOnRoad && step <= cart.Reserved; step++)
            {
                roads.NoteUse(cart.Route[SimMath.Max(0, step) / 2]);
            }
        }

        roads.AgeTracks(TrackLookTicks, (int)TicksOf(rules.LastsSeconds), _tick % TrackGoneTicks == 0);
    }
}

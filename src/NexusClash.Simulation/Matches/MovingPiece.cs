using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>One of the pieces of a fill that every Storm moves (<see cref="MovingFillRecord"/>).</summary>
/// <param name="Place">Where it lies, or lay when somebody cleared it.</param>
/// <param name="Piece">The Deposit that stands there. Once that is cleared, the next Storm makes another.</param>
public sealed record MovingPiece(Vector3 Place, EntityId Piece)
{
    internal static MovingPiece Walk(IStateWalker walker, MovingPiece? moving)
    {
        Vector3 place = moving?.Place ?? default;
        int piece = moving?.Piece.Value ?? 0;
        walker.Walk(ref place);
        walker.Walk(ref piece);
        return moving ?? new MovingPiece(place, new EntityId(piece));
    }
}

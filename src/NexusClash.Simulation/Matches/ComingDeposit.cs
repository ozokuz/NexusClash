using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>A Deposit that is announced and not there yet (<see cref="ComingDepositsRecord"/>). Nobody can move it any more, and nothing comes down anywhere else.</summary>
/// <param name="Kind">Which of the kinds it is, by its place in the list.</param>
/// <param name="Place">The middle of its ring.</param>
/// <param name="Storm">The number of the Storm that brings it; 0 for none.</param>
/// <param name="At">The tick in which it comes; for one of a Storm how many ticks after that broke, and -1 for one that isn't sold yet.</param>
/// <param name="For">The Side near whose HQ it comes, or who bought it; null for nobody's.</param>
/// <param name="IsOwned">True when only that Side may take from it.</param>
/// <param name="Hits">The building it is meant to flatten (<see cref="EvenLoss"/>); none when its ring was laid on nobody's.</param>
/// <param name="Told">Which Sides have heard of it, a bit for each.</param>
/// <param name="Moves">For a piece of a fill that moves here (<see cref="MovingFillRecord"/>) its number, from 1; 0 for a Deposit that comes, whose kind counts then.</param>
public sealed record ComingDeposit(EntityId Id, int Kind, Vector3 Place, int Storm, long At, SideId? For = null, bool IsOwned = false, EntityId Hits = default, int Told = 0, int Moves = 0)
{
    internal static ComingDeposit Walk(IStateWalker walker, ComingDeposit? coming)
    {
        int id = coming?.Id.Value ?? 0;
        int kind = coming?.Kind ?? 0;
        Vector3 place = coming?.Place ?? default;
        int storm = coming?.Storm ?? 0;
        long at = coming?.At ?? 0;
        SideId? side = Economy.AuctionHouse.WalkSide(walker, coming?.For);
        bool isOwned = coming?.IsOwned ?? false;
        int hits = coming?.Hits.Value ?? 0;
        int told = coming?.Told ?? 0;
        int moves = coming?.Moves ?? 0;
        walker.Walk(ref id);
        walker.Walk(ref kind);
        walker.Walk(ref place);
        walker.Walk(ref storm);
        walker.Walk(ref at);
        walker.Walk(ref isOwned);
        walker.Walk(ref hits);
        walker.Walk(ref told);
        walker.Walk(ref moves);
        return coming ?? new ComingDeposit(new EntityId(id), kind, place, storm, at, side, isOwned, new EntityId(hits), told, moves);
    }
}

/// <summary>A Deposit that came and isn't used up.</summary>
/// <param name="Owner">The only Side that may take from it; null for everybody.</param>
/// <param name="IsTorn">True once somebody tore at it: what was inside is lost.</param>
internal sealed record CameDeposit(EntityId Deposit, int Kind, SideId? Owner, bool IsTorn)
{
    public static CameDeposit Walk(IStateWalker walker, CameDeposit? came)
    {
        int deposit = came?.Deposit.Value ?? 0;
        int kind = came?.Kind ?? 0;
        SideId? owner = Economy.AuctionHouse.WalkSide(walker, came?.Owner);
        bool isTorn = came?.IsTorn ?? false;
        walker.Walk(ref deposit);
        walker.Walk(ref kind);
        walker.Walk(ref isTorn);
        return came ?? new CameDeposit(new EntityId(deposit), kind, owner, isTorn);
    }
}

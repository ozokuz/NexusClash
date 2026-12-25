using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>A Scheme that hit a rival: who sent it, and until when its Tell gives that away. It is remembered for as long as it keeps others off its target.</summary>
/// <param name="Id">The id of the <see cref="CardInPlay"/> too, which may end sooner than the Tell.</param>
/// <param name="Sender">A secret until the hit is exposed.</param>
/// <param name="Victim">Whose building it hit, or which Side; null for one that hit nobody more than others, whose Tell is anybody's.</param>
/// <param name="Paid">What the sender paid for the Scheme.</param>
/// <param name="StartsAt">The tick in which it begins to work, from which the times count in which nobody can do it again.</param>
/// <param name="TellUntil">The first tick in which it is too late to look into its Tell.</param>
public sealed record SchemeHit(
    EntityId Id, DefinitionId Scheme, SideId Sender, SideId? Victim, CardTarget Target, Credits Paid, long StartsAt, long TellUntil, bool IsExposed = false)
{
    internal static SchemeHit Walk(IStateWalker walker, SchemeHit? hit)
    {
        const int Nobody = -1;
        int id = hit?.Id.Value ?? 0;
        DefinitionId scheme = hit?.Scheme ?? default;
        int sender = (int)(hit?.Sender ?? default);
        int victim = (int?)hit?.Victim ?? Nobody;
        var target = CardTarget.Walk(walker, hit?.Target ?? default);
        long paid = hit?.Paid.Hundredths ?? 0;
        long startsAt = hit?.StartsAt ?? 0;
        long tellUntil = hit?.TellUntil ?? 0;
        bool isExposed = hit?.IsExposed ?? false;
        walker.Walk(ref id);
        walker.Walk(ref scheme);
        walker.Walk(ref sender);
        walker.Walk(ref victim);
        walker.Walk(ref paid);
        walker.Walk(ref startsAt);
        walker.Walk(ref tellUntil);
        walker.Walk(ref isExposed);
        return hit ?? new SchemeHit(new EntityId(id), scheme, (SideId)sender, victim == Nobody ? null : (SideId)victim, target, new Credits(paid), startsAt, tellUntil, isExposed);
    }
}

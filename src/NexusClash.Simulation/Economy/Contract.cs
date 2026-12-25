using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// A contract on the board: whoever signs it hands over <paramref name="Amount"/> of <paramref name="Good"/> before tick <paramref name="DueAt"/>
/// for <paramref name="Each"/> a piece, or pays the <paramref name="Penalty"/>. Everybody sees all of it, the signature included.
/// </summary>
/// <param name="Side">Who signed it; null while it is open.</param>
public sealed record Contract(EntityId Id, DefinitionId Good, int Amount, Credits Each, Credits Penalty, long DueAt, SideId? Side)
{
    /// <summary>What it pays in all.</summary>
    public Credits Pays => new(Each.Hundredths * Amount);

    internal static Contract Walk(IStateWalker walker, Contract? contract)
    {
        const int Open = -1;
        int id = contract?.Id.Value ?? 0;
        DefinitionId good = contract?.Good ?? default;
        int amount = contract?.Amount ?? 0;
        long each = contract?.Each.Hundredths ?? 0;
        long penalty = contract?.Penalty.Hundredths ?? 0;
        long dueAt = contract?.DueAt ?? 0;
        int side = (int?)contract?.Side ?? Open;
        walker.Walk(ref id);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref each);
        walker.Walk(ref penalty);
        walker.Walk(ref dueAt);
        walker.Walk(ref side);
        return contract ?? new Contract(new EntityId(id), good, amount, new Credits(each), new Credits(penalty), dueAt, side == Open ? null : (SideId)side);
    }
}

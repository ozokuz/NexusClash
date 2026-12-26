using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>A contract that is drawn but not on the board yet. Only Sides with a head start know of it, and nobody can sign it.</summary>
/// <param name="TermTicks">How long whoever signs it will have, counted from when it is put up.</param>
/// <param name="ComesAt">The tick in which it is put up as things stand. A signature or an offer that runs out can still move that.</param>
public sealed record ComingContract(DefinitionId Good, int Amount, Credits Each, Credits Penalty, long TermTicks, long ComesAt)
{
    /// <summary>What it will pay in all.</summary>
    public Credits Pays => new(Each.Hundredths * Amount);

    internal static ComingContract Walk(IStateWalker walker, ComingContract? contract)
    {
        DefinitionId good = contract?.Good ?? default;
        int amount = contract?.Amount ?? 0;
        long each = contract?.Each.Hundredths ?? 0;
        long penalty = contract?.Penalty.Hundredths ?? 0;
        long term = contract?.TermTicks ?? 0;
        long comesAt = contract?.ComesAt ?? 0;
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref each);
        walker.Walk(ref penalty);
        walker.Walk(ref term);
        walker.Walk(ref comesAt);
        return contract ?? new ComingContract(good, amount, new Credits(each), new Credits(penalty), term, comesAt);
    }
}

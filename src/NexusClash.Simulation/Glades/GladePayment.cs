using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>What <paramref name="Side"/> put down for a Choice that Sides pay for together (<see cref="GladeChoiceRecord.LeastShare"/>).</summary>
public readonly record struct GladePayment(DefinitionId Choice, SideId Side, GoodAmount Paid)
{
    internal static GladePayment Walk(IStateWalker walker, GladePayment payment)
    {
        (DefinitionId choice, int side, DefinitionId good, int amount) = (payment.Choice, (int)payment.Side, payment.Paid.Good, payment.Paid.Amount);
        walker.Walk(ref choice);
        walker.Walk(ref side);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        return new GladePayment(choice, (SideId)side, new GoodAmount(good, amount));
    }
}

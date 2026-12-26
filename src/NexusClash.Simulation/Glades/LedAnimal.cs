using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>One of a herd that walks out of <paramref name="Glade"/> to the HQ of <paramref name="Side"/>, whose answer was <paramref name="Choice"/>. What it brings there is <paramref name="PerMille"/> thousandths of what that says. It stands until tick <paramref name="SetsOffAt"/>.</summary>
internal readonly record struct LedAnimal(EntityId Unit, EntityId Glade, DefinitionId Choice, SideId Side, int PerMille, long SetsOffAt)
{
    public static LedAnimal Walk(IStateWalker walker, LedAnimal animal)
    {
        int unit = animal.Unit.Value;
        int glade = animal.Glade.Value;
        DefinitionId choice = animal.Choice;
        int side = (int)animal.Side;
        int perMille = animal.PerMille;
        long setsOffAt = animal.SetsOffAt;
        walker.Walk(ref unit);
        walker.Walk(ref glade);
        walker.Walk(ref choice);
        walker.Walk(ref side);
        walker.Walk(ref perMille);
        walker.Walk(ref setsOffAt);
        return new LedAnimal(new EntityId(unit), new EntityId(glade), choice, (SideId)side, perMille, setsOffAt);
    }
}

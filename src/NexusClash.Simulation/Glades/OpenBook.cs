using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary><paramref name="Reader"/> sees all that <paramref name="Owner"/> has for the rest of the match (<see cref="Events.Effects.ReadRivalBooks"/>).</summary>
internal readonly record struct OpenBook(SideId Reader, SideId Owner)
{
    public static OpenBook Walk(IStateWalker walker, OpenBook book)
    {
        (int reader, int owner) = ((int)book.Reader, (int)book.Owner);
        walker.Walk(ref reader);
        walker.Walk(ref owner);
        return new OpenBook((SideId)reader, (SideId)owner);
    }
}

using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>What something that happens again and again keeps time with. Resources hold the numbers: append only.</summary>
public enum BeatKind
{
    /// <summary>A number of seconds.</summary>
    Seconds = 0,

    /// <summary>The first tick of each Storm.</summary>
    StormStart = 1,

    /// <summary>The first tick after each Storm.</summary>
    StormEnd = 2,
}

/// <summary>Something that goes on in a Glade: the <see cref="Events.Effects.Repeat"/> number <paramref name="Number"/> of its contents.</summary>
/// <param name="Winner">Whose answer began it; Neutral for what began by itself.</param>
/// <param name="Next">The tick it is due next, or the number of the Storm it waits for.</param>
/// <param name="Left">How often it still comes; below 0 for until something ends it.</param>
internal readonly record struct GladeBeat(int Number, SideId Winner, long Next, int Left)
{
    public static GladeBeat Walk(IStateWalker walker, GladeBeat beat)
    {
        int number = beat.Number;
        int winner = (int)beat.Winner;
        long next = beat.Next;
        int left = beat.Left;
        walker.Walk(ref number);
        walker.Walk(ref winner);
        walker.Walk(ref next);
        walker.Walk(ref left);
        return new GladeBeat(number, (SideId)winner, next, left);
    }
}

/// <summary>Somebody out of a Glade who works for a Side until Storm number <paramref name="UntilStorm"/> begins.</summary>
internal readonly record struct LentWorker(EntityId Unit, int UntilStorm)
{
    public static LentWorker Walk(IStateWalker walker, LentWorker lent)
    {
        int unit = lent.Unit.Value;
        int storm = lent.UntilStorm;
        walker.Walk(ref unit);
        walker.Walk(ref storm);
        return new LentWorker(new EntityId(unit), storm);
    }
}

/// <summary>What the people of <paramref name="Side"/> are glad of: worth <paramref name="Steps"/> steps on its mood until <paramref name="Until"/>.</summary>
internal readonly record struct GladeThanks(SideId Side, int Steps, long Until)
{
    public static GladeThanks Walk(IStateWalker walker, GladeThanks thanks)
    {
        int side = (int)thanks.Side;
        int steps = thanks.Steps;
        long until = thanks.Until;
        walker.Walk(ref side);
        walker.Walk(ref steps);
        walker.Walk(ref until);
        return new GladeThanks((SideId)side, steps, until);
    }
}

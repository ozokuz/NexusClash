using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>Something one Side did to another that a court in a Glade remembers: Goods it stole, what a building it destroyed was made of, or what a Scheme cost.</summary>
/// <param name="Tick">When.</param>
/// <param name="Good">What was lost; null for <paramref name="Amount"/> hundredths of a Credit.</param>
internal readonly record struct Harm(long Tick, SideId By, SideId Victim, DefinitionId? Good, int Amount)
{
    internal static Harm Walk(IStateWalker walker, Harm harm)
    {
        long tick = harm.Tick;
        int by = (int)harm.By;
        int victim = (int)harm.Victim;
        bool isGood = harm.Good != null;
        DefinitionId good = harm.Good ?? default;
        int amount = harm.Amount;
        walker.Walk(ref tick);
        walker.Walk(ref by);
        walker.Walk(ref victim);
        walker.Walk(ref isGood);
        if (isGood)
        {
            walker.Walk(ref good);
        }

        walker.Walk(ref amount);
        return new Harm(tick, (SideId)by, (SideId)victim, isGood ? good : null, amount);
    }
}

/// <summary>Who sits in the chair of a court for <paramref name="Side"/>, and the tick from which that one may forbid all attacks again.</summary>
internal readonly record struct CourtSeat(SideId Side, long ReadyAt, int Seconds)
{
    internal static CourtSeat Walk(IStateWalker walker, CourtSeat seat)
    {
        int side = (int)seat.Side;
        long readyAt = seat.ReadyAt;
        int seconds = seat.Seconds;
        walker.Walk(ref side);
        walker.Walk(ref readyAt);
        walker.Walk(ref seconds);
        return new CourtSeat((SideId)side, readyAt, seconds);
    }
}

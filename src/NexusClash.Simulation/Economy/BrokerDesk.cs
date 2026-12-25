using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>What one Side has going with its broker. Private: only the Side itself and Spectators see it.</summary>
public sealed class BrokerDesk
{
    internal BrokerDesk(SideId side)
    {
        Side = side;
    }

    public SideId Side { get; }

    /// <summary>What it has borrowed; null when nothing.</summary>
    public Loan? Loan { get; internal set; }

    /// <summary>The rival whose lines it reads; null when none.</summary>
    public SideId? Watched { get; private set; }

    /// <summary>The rival it changes to at <see cref="ChangesAt"/>; null when it isn't changing.</summary>
    public SideId? Next { get; private set; }

    /// <summary>The tick from which it reads the lines of <see cref="Next"/>.</summary>
    public long ChangesAt { get; private set; }

    /// <summary>Turns to <paramref name="rival"/>: at once when it reads nobody's lines yet, and at <paramref name="changesAt"/> otherwise.</summary>
    internal void Watch(SideId rival, long changesAt)
    {
        if (Watched == null || Watched == rival)
        {
            Watched = rival;
            Next = null;
            ChangesAt = 0;
        }
        else if (Next != rival)
        {
            Next = rival;
            ChangesAt = changesAt;
        }
    }

    internal void StopWatching()
    {
        Watched = null;
        Next = null;
        ChangesAt = 0;
    }

    internal void Tick(long tick)
    {
        if (Next is SideId next && tick >= ChangesAt)
        {
            Watched = null;
            Watch(next, 0);
        }
    }

    internal void Walk(IStateWalker walker)
    {
        Watched = Walked(walker, Watched);
        Next = Walked(walker, Next);
        long changesAt = ChangesAt;
        walker.Walk(ref changesAt);
        ChangesAt = changesAt;

        bool owes = Loan != null;
        walker.Walk(ref owes);
        if (!owes)
        {
            Loan = null;
            return;
        }

        DefinitionId good = Loan?.Good ?? default;
        int amount = Loan?.Amount ?? 0;
        long deposit = Loan?.Deposit.Hundredths ?? 0;
        long dueAt = Loan?.DueAt ?? 0;
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref deposit);
        walker.Walk(ref dueAt);
        Loan = walker.IsReading ? new Loan(good, amount, new Credits(deposit), dueAt) : Loan;
    }

    private static SideId? Walked(IStateWalker walker, SideId? side)
    {
        int seat = side is SideId known ? (int)known : -1;
        walker.Walk(ref seat);
        return seat < 0 ? null : (SideId)seat;
    }
}

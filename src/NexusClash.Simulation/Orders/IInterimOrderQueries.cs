namespace NexusClash.Simulation.Orders;

/// <summary>
/// What order validation still asks the game while the match result lives there (#19). The game's
/// match controller implements it; a match without one never ends and has no Defeated Side.
/// </summary>
public interface IInterimOrderQueries
{
    /// <summary>True once the match has a result: every order is refused.</summary>
    bool HasMatchEnded { get; }

    /// <summary>True when <paramref name="side"/> is Defeated: its orders are refused.</summary>
    bool IsDefeated(SideId side);
}

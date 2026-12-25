using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Views;

/// <summary>What a Side has going with its broker, as itself and Spectators know it.</summary>
/// <param name="HasOffice">True while it has a finished Broker's Office.</param>
/// <param name="Watched">The rival whose lines it reads; null when none.</param>
/// <param name="Next">The rival it changes to; null when it isn't changing.</param>
/// <param name="ChangesAt">The tick in which it does.</param>
/// <param name="Loan">What it has borrowed; null when nothing.</param>
public sealed record BrokerView(bool HasOffice, SideId? Watched, SideId? Next, long ChangesAt, Loan? Loan);

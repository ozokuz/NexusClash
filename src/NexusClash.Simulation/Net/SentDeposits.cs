using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The Deposits a Guest has from the snapshot <paramref name="Number"/>, on which the next one builds.</summary>
internal sealed record SentDeposits(int Number, ValueList<DepositView> Deposits);

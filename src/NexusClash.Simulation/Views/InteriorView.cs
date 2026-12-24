using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>The inside of a building that takes Units in: how many fit, who is there, and whether it takes nobody after an evacuation.</summary>
public sealed record InteriorView(int Places, bool IsClosed, ValueList<InsideUnitView> Units);

/// <summary>
/// A Unit inside a building, which no <see cref="MatchView.Units"/> lists: what it is, its HP, and while it
/// Retrains the <see cref="Job"/> it takes, how far it is (0 to 1) and the seconds left.
/// </summary>
public sealed record InsideUnitView(EntityId Id, DefinitionId Definition, int Hp, int MaxHp, DefinitionId? Job, float Progress, float RemainingSeconds);

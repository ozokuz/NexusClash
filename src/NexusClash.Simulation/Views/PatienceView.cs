using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Views;

/// <summary>The patience all Sides share, from 0 to 100, and what each of them did to it. Everybody sees all of it.</summary>
public sealed record PatienceView(int Left, ValueList<PatienceDeedView> Deeds);

/// <summary><paramref name="Side"/> took or gave <paramref name="Amount"/> of <paramref name="Good"/> so far, or planted as many, and that changed the number by <paramref name="Points"/> in all.</summary>
public readonly record struct PatienceDeedView(SideId Side, PatienceDeed Kind, DefinitionId? Good, int Amount, int Points);

public enum PatienceDeed : byte
{
    Took = 0,
    Gave = 1,
    Planted = 2,
}

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// One thing a card does while it works, with its numbers. The match asks for the effects on a building where a rule needs them (<see cref="Matches.Match"/>, Match.Cards.cs)
/// and picks the behaviour by the record's type, so what played the card makes no difference.
/// </summary>
public abstract record CardEffect;

/// <summary>The building does no work and its crew can't leave it. What it was making keeps its progress.</summary>
public sealed record StopWork : CardEffect;

/// <summary>
/// The next Scheme of a rival on the building, or on one of its Team that touches it, fails and its sender is exposed. That ends the card.
/// </summary>
/// <param name="SeenWithin">How near a rival needs a Unit or a building to see it, in metres.</param>
public sealed record GuardBuilding(float SeenWithin) : CardEffect;

using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.People;

namespace NexusClash.Simulation.Views;

/// <summary>The mood of the viewer's own Side.</summary>
/// <param name="Causes">What moves it, the worst first.</param>
/// <param name="Comforts">What its people like, in the order their mood has it; empty where they want no such thing.</param>
/// <param name="Wish">What those who walked out ask for; null when nobody did.</param>
public sealed record MoodView(MoodStep Step, ValueList<MoodCause> Causes, ValueList<ComfortView> Comforts, WishView? Wish);

/// <summary>What one comfort is to the people of a Side.</summary>
/// <param name="IsHad">True while it reaches enough of them.</param>
/// <param name="Cycles">For how many whole cycles in a row they had it.</param>
/// <param name="IsHabit">True once they expect it, until some leave for want of it.</param>
public readonly record struct ComfortView(DefinitionId Good, bool IsHad, int Cycles, bool IsHabit);

/// <summary>People who walked out, and what would bring them back.</summary>
/// <param name="People">How many they are.</param>
/// <param name="Good">What they ask for; null when their Side has nothing they could ask for.</param>
/// <param name="Brought">How much of that lies at the HQ for them.</param>
/// <param name="SecondsLeft">How long they still wait.</param>
/// <param name="IsPromised">True while it is being brought.</param>
public sealed record WishView(int People, DefinitionId? Good, int Amount, int Brought, int SecondsLeft, bool IsPromised);

/// <summary>The shelf of a Commons. What lies on it is in its In-tray (<see cref="BuildingView.Stores"/>), which a rival doesn't see behind a locked door either.</summary>
/// <param name="Rows">The comforts that have a row; empty for a rival while it is locked.</param>
/// <param name="People">For how many it cares now; null for a rival.</param>
public sealed record CommonsView(bool IsLocked, ValueList<DefinitionId> Rows, int? People);

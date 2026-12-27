using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Views;

/// <summary>What all Sides vote on and what they have to keep to (<see cref="CallAssembly"/>), which everybody knows.</summary>
/// <param name="Open">What is voted on now; null for nothing.</param>
/// <param name="Law">The law in force; null for none.</param>
/// <param name="Laws">What can be voted on in this match.</param>
/// <param name="Votes">Who has voted so far, and how.</param>
/// <param name="Called">The Sides that called a vote in this Weather cycle and can't again.</param>
/// <param name="Breaches">Who broke the law in force, and how often.</param>
public sealed record AssemblyView(MotionView? Open, MotionView? Law, ValueList<DefinitionId> Laws, ValueList<VoteView> Votes, ValueList<SideId> Called, ValueList<BreachView> Breaches)
{
    /// <summary>The neutral peoples that vote, each with the Side whose flag it flies.</summary>
    public ValueList<PeopleVoteView> Peoples { get; init; } = [];
}

/// <summary><paramref name="People"/> says what <paramref name="With"/> says.</summary>
public sealed record PeopleVoteView(DefinitionId People, SideId With);

/// <summary>A law, voted on or in force.</summary>
/// <param name="By">Who called the vote.</param>
/// <param name="Named">The Side it is against; null for none.</param>
/// <param name="SecondsLeft">How long the vote is open, or the law holds; null for one that holds until the Storm.</param>
public sealed record MotionView(DefinitionId Law, SideId By, SideId? Named, float? SecondsLeft);

/// <summary>What one Side has said to the law that is voted on.</summary>
public sealed record VoteView(SideId Side, bool IsYes);

/// <summary>How often one Side has broken the law in force.</summary>
public sealed record BreachView(SideId Side, int Times);

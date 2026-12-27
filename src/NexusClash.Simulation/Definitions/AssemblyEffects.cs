namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The Side may call all Sides to a vote on a law at its <see cref="KnowHowRecord.HoldsAssembly"/> building, once in each Weather cycle (Match.Assembly.cs). A law that passes holds for everybody
/// until the next Storm breaks. It is nothing but effects that every Side has meanwhile, whatever it has learned.
/// </summary>
/// <param name="Laws">What can be voted on.</param>
/// <param name="VoteSeconds">How long everybody has to vote.</param>
/// <param name="CycleSeconds">How long a cycle counts, and a law holds, where there is no Weather.</param>
/// <param name="BreachSeconds">For how long after a Side broke the law it isn't told of again.</param>
public sealed record CallAssembly(ValueList<LawRecord> Laws, int VoteSeconds, int CycleSeconds, int BreachSeconds) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Sides > 1;

    internal override void RequireSane(string owner, CardTargetKind target)
    {
        Require(target == CardTargetKind.OwnSide && Laws.Count > 0 && VoteSeconds > 0 && CycleSeconds > VoteSeconds && BreachSeconds > 0, owner);
        foreach (LawRecord law in Laws)
        {
            Require(law.Effects.Count > 0, owner);
            foreach (CardEffect effect in law.Effects)
            {
                effect.RequireSane(owner, target);
            }
        }
    }
}

/// <summary>A law that can be voted on.</summary>
/// <param name="Effects">What it lays on every Side.</param>
/// <param name="NamesSide">True for one against a Side that whoever calls the vote has to name.</param>
public sealed record LawRecord(DefinitionId Id, ValueList<CardEffect> Effects, bool NamesSide);

/// <summary>Whoever attacks, robs or takes a Cart or a place by the road of another breaks the law. Nothing keeps it from that.</summary>
public sealed record KeepRoadsSafe : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.Carts != null && !match.Mode.IsCombatOff;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide, owner);
}

/// <summary>Whoever agrees on a deal with the Side that the law names breaks it.</summary>
public sealed record ShunSide : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.Offers != null && match.Sides > 2;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide, owner);
}

/// <summary>People of the Side for whom there is no meal at home eat with any other Side that shares its tables too.</summary>
public sealed record ShareTables : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.People != null;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide, owner);
}

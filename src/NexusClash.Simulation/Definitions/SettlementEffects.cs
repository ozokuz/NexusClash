using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The Side chooses between <paramref name="Steps"/> of what its people get, and may change that only in the Calm (Match.Rations.cs). For those who eat it is food, for those with a battery what their
/// pads give. It means nothing to a Side with neither.
/// </summary>
/// <param name="Usual">The number of the step it begins with, which changes nothing.</param>
public sealed record SetRations(ValueList<RationStepRecord> Steps, int Usual) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match)
    {
        foreach (FactionRecord faction in match.Factions)
        {
            if ((match.Mode.People != null && faction.NeedFor(NeedKind.Food) != null) || (match.Mode.Batteries != null && faction.NeedFor(NeedKind.Charge) != null))
            {
                return true;
            }
        }

        return false;
    }

    internal override void RequireSane(string owner, CardTargetKind target)
    {
        Require(target == CardTargetKind.OwnSide && Usual >= 0 && Usual < Steps.Count && Steps[Usual] == new RationStepRecord(), owner);
        foreach (RationStepRecord step in Steps)
        {
            Require(step is { UsePerMille: > 0, ChargePerMille: > 0, FullPerMille: > 0 and <= 1000 }, owner);
        }
    }
}

/// <summary>
/// The Side may dig a cellar under its buildings (Match.Cellars.cs): places in a Storm for neighbours, and food for the crew. Its hatch stays shut until the Storm is over. It means nothing where no
/// Storm comes.
/// </summary>
/// <param name="Places">How many people it keeps safe besides the crew.</param>
/// <param name="Cost">What it uses up, which nobody gets back.</param>
/// <param name="Seconds">How long it takes, while the building works on.</param>
public sealed record DigCellars(int Places, GoodAmounts Cost, int Seconds) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.Weather != null;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && Places > 0 && Cost.Total > 0 && Seconds > 0, owner);
}

/// <summary>
/// The Side may promise Goods in an offer (Match.Promises.cs), to be there before the next Storm breaks, and gets part of what it asks for them at once. It means nothing where nobody makes
/// offers, or no Storm comes.
/// </summary>
/// <param name="AdvancePercent">How much of that it gets at once.</param>
public sealed record PromiseGoods(int AdvancePercent) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode is { Offers: not null, Weather: not null } && match.Sides > 1;

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && AdvancePercent is > 0 and < 100, owner);
}

/// <summary>What a Side gives its people at one step of its rations. As it is made it changes nothing.</summary>
public sealed record RationStepRecord
{
    /// <summary>How fast they use up a meal, in thousandths: at 500 what is in store lasts twice as long. Pads take as much of their usual power.</summary>
    public int UsePerMille { get; init; } = 1000;

    /// <summary>How fast a pad fills a battery, in thousandths.</summary>
    public int ChargePerMille { get; init; } = 1000;

    /// <summary>How far a pad fills a battery, in thousandths.</summary>
    public int FullPerMille { get; init; } = 1000;

    /// <summary>How many steps the mood moves. One that lifts it does so only until the next Omen.</summary>
    public int Mood { get; init; }
}

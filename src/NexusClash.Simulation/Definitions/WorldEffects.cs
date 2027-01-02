using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// Every building that gathers or makes one of <paramref name="Goods"/> works at <paramref name="PerMille"/> thousandths of its speed, whoever has it: a Resource Station by what it gathers, a factory by what its
/// recipe is for. At 0 they stand still and keep what they were making. It asks for no place, so it is as hard on one Seat as on another.
/// </summary>
public sealed record SlowSources(ValueList<DefinitionId> Goods, int PerMille) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.World && Goods.Count > 0 && PerMille is >= 0 and <= 3000 and not 1000, owner);
}

/// <summary>Every building that makes something burns <paramref name="Amount"/> of <paramref name="Good"/> for each batch on top of what it needs anyway, whoever has it. Without that it makes nothing.</summary>
public sealed record BurnMore(DefinitionId Good, int Amount) : CardEffect
{
    /// <summary>What a batch of a recipe with these <paramref name="inputs"/> and <paramref name="outputs"/> needs with it.</summary>
    public GoodAmounts AddTo(GoodAmounts inputs, GoodAmounts outputs) => outputs.IsEmpty ? inputs : inputs[Good] == 0 ? [.. inputs, new GoodAmount(Good, Amount)]
        : [.. inputs.Select(input => input.Good == Good ? input with { Amount = input.Amount + Amount } : input)];

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.World && Amount > 0, owner);
}

/// <summary>The building works on at its usual speed whatever a card on the whole world would do to it.</summary>
public sealed record WorkThroughShocks : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnBuilding, owner);
}

/// <summary><paramref name="Count"/> Deposits come to the world (<see cref="EnvironmentRecord.ComingDeposits"/>). Everybody is told where, and each is sold at the Auction House before it is there: it comes <paramref name="SoldSeconds"/> after that.</summary>
public sealed record BringDeposits(int Count, int SoldSeconds) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.World && Count > 0 && SoldSeconds >= 0, owner);
}

/// <summary>
/// One building of every owner closes for <paramref name="Seconds"/>, all of about the same worth or none at all (<see cref="Matches.EvenLoss"/>), and keeps everything it has. At the same time <paramref name="Claims"/>
/// more Claims go up for auction. Nobody knows before which buildings those are.
/// </summary>
public sealed record CloseClaims(int Seconds, int Claims, bool MostForWhoTookMost = false) : CardEffect
{
    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.World && Seconds > 0 && Claims >= 0, owner);
}

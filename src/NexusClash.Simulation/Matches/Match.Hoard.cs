using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Hoard (<see cref="HoardRecord"/>). It is worked out from the Stockpile whenever it matters, so the level
/// follows every purchase, refund and theft at once and there is no state of its own to keep.
/// </summary>
public sealed partial class Match
{
    /// <summary>What <paramref name="side"/>'s unspent Goods add up to by their Hoard weights, whatever its Faction.</summary>
    public int HoardOf(SideId side) => HoardRecord.WeightOf(Goods.Available(side, GoodsContext.SideWide), Definitions.Goods);

    /// <summary>The factor both Sides' Hoards put on damage from <paramref name="source"/> to <paramref name="target"/>; exactly 1 when neither has a level, and for what a building deals or takes.</summary>
    /// <param name="by">The Side the damage comes from, for a source that may be gone.</param>
    private float HoardFactorOf(EntityId source, EntityId target, SideId? by)
    {
        // A Hero's storm or bomb is still its own once it is dead or inside; what buildings deal is not a Unit's.
        SideId? dealer = _unitsById.TryGetValue(source, out UnitState? unit) ? unit.Side
            : _buildingsById.ContainsKey(source) ? null : by;
        SideId? victim = _unitsById.TryGetValue(target, out UnitState? hit) ? hit.Side
            : _buildingsById.ContainsKey(target) ? null : _unitsInside.Find(inside => inside.Id == target)?.Side;
        return (dealer is SideId dealing and not SideId.Neutral && FactionOf(dealing).Hoard is HoardRecord dealt ? dealt.DamageDealtFactor(dealt.LevelOf(HoardOf(dealing))) : 1f)
            * (victim is SideId taking and not SideId.Neutral && FactionOf(taking).Hoard is HoardRecord taken ? taken.DamageTakenFactor(taken.LevelOf(HoardOf(taking))) : 1f);
    }
}

using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What Heroes do with Piles: take those beside them (<see cref="PileArmour"/>) and make those further off
/// roll to them (<see cref="PileMagnet"/>). Whose wreck a Pile is doesn't matter, as for Workers.
/// </summary>
public sealed partial class Match
{
    /// <summary>In entity-id order, takes every Pile <paramref name="unit"/> stands near: for the body it lost, then as armour, and the rest for its Side.</summary>
    private void TakePiles(UnitState unit, HeroState hero, PileArmour armour)
    {
        foreach (GroundPile pile in _piles)
        {
            if (pile.IsGone || pile.Good != armour.Good || UnitMover.FlatDistance(pile.Position, unit.Position) > armour.Radius)
            {
                continue;
            }

            int left = pile.Amount;
            pile.Take(left);
            _stores?.Note(GoodsFlow.Used, [new GoodAmount(pile.Good, left)]);
            if (HeroRecordOf(unit).EffectOf<LeaveBody>()?.Good == pile.Good)
            {
                left -= hero.Rebuild(left);
                RegainBodyWhenRebuilt(unit, hero);
            }

            int has = unit.Conditions.Armour;
            int used = hero.LostBody != null ? 0 : SimMath.Min(left, (SimMath.Max(0, armour.MaxArmour - has) + armour.ArmourPerGood - 1) / armour.ArmourPerGood);
            if (used > 0)
            {
                int total = SimMath.Min(armour.MaxArmour, has + (used * armour.ArmourPerGood));
                unit.Conditions.Give(new UnitCondition(UnitConditionKind.Armour, UnitCondition.Forever, total), unit.Side);
            }

            Goods.Deposit(unit.Side, GoodsContext.At(unit.Position), pile.Good, left - used);
        }
    }

    /// <summary>In Seat order, moves the Piles near each Hero that draws them one tick closer to it.</summary>
    private void RollPiles()
    {
        foreach (SideId side in _sides)
        {
            if (HeroInPlay(side) is not UnitState hero || HeroRecordOf(hero).EffectOf<PileMagnet>() is not PileMagnet magnet)
            {
                continue;
            }

            foreach (GroundPile pile in _piles)
            {
                float distance = UnitMover.FlatDistance(pile.Position, hero.Position);
                if (pile.Good != magnet.Good || distance > magnet.Radius || distance < 1e-3f)
                {
                    continue;
                }

                float step = SimMath.Min(distance, magnet.Speed * TickRate.TickSeconds);
                var next = Vector3.Lerp(pile.Position, hero.Position, step / distance);
                next.Y = GroundHeightAt(next);
                if (!LeadsOverCliff(pile.Position, next) && (IsBodyClear(next, PileBody) || !IsBodyClear(pile.Position, PileBody)))
                {
                    pile.RollTo(next);
                }
            }
        }
    }

    /// <summary>How close to a wall a Pile rolls, in metres.</summary>
    private const float PileBody = 0.02f;
}

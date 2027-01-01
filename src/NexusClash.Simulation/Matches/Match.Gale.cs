using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>What the wind of a Storm does while it is on (<see cref="GaleRecord"/>). Its direction is that of the Storm, which the Omen shows, and nothing of it reaches what has the cover of its Hazard.</summary>
public sealed partial class Match
{
    /// <summary>How often loose Goods blow away, in seconds.</summary>
    private const int LooseSeconds = 10;

    /// <summary>The Hazard whose wind blows now; null without one.</summary>
    private HazardRecord? GaleNow
    {
        get
        {
            foreach (HazardRecord hazard in IsStormOn ? StormNow.Hazards : [])
            {
                if (hazard.Gale != null)
                {
                    return hazard;
                }
            }

            return null;
        }
    }

    /// <summary>How fast a Unit of <paramref name="side"/> at <paramref name="place"/> gets on in <paramref name="direction"/>, of length 1, as a share of its pace without wind.</summary>
    internal float WindFactorOf(SideId side, Vector3 place, Vector2 direction)
    {
        if (GaleNow is not { Gale: GaleRecord gale } hazard || IsCovered(hazard.CoveredBy, place, side) || IsStormTurned(place))
        {
            return 1f;
        }

        float yaw = ComingStorm.WindYaw;
        float along = (direction.X * (float)SimMath.Sin(yaw)) + (direction.Y * (float)SimMath.Cos(yaw));
        return 1f + (along * gale.WalkPercent / 100f);
    }

    /// <summary>How far the weapon of <paramref name="unit"/> reaches from where it stands.</summary>
    private float ReachOf(UnitState unit, WeaponState weapon) => weapon.IsRanged ? weapon.WeaponRange * ShotFactorAt(unit.Position, unit.Side) : weapon.WeaponRange;

    /// <summary>How far <paramref name="weapon"/> reaches from anywhere, in the lee or out of it: so close a Unit goes that has to walk before it can fire.</summary>
    private float SureReachOf(WeaponState weapon) => weapon.IsRanged && GaleNow is { Gale: GaleRecord gale } ? weapon.WeaponRange * gale.RangePercent / 100f : weapon.WeaponRange;

    /// <summary>How much of its range is left to a ranged weapon at <paramref name="place"/>: in the wind shots fall short.</summary>
    private float ShotFactorAt(Vector3 place, SideId side) =>
        GaleNow is { Gale: GaleRecord gale } hazard && !IsCovered(hazard.CoveredBy, place, side) && !IsStormTurned(place) ? gale.RangePercent / 100f : 1f;

    /// <summary>Takes some of every pile that lies in the wind; it is lost.</summary>
    private void BlowLooseGoodsAway()
    {
        if (_piles.Count == 0 || _tick % (LooseSeconds * TickRate.TicksPerSecond) != 0 || GaleNow is not { Gale: { LoosePercent: > 0 } gale } hazard)
        {
            return;
        }

        foreach (GroundPile pile in _piles)
        {
            if (pile.Amount > 0 && !IsCovered(hazard.CoveredBy, pile.Position, SideId.Neutral) && !IsStormTurned(pile.Position))
            {
                int blown = SimMath.Min(pile.Amount, SimMath.Max(1, pile.Amount * gale.LoosePercent * LooseSeconds / 6000));
                pile.Take(blown);
                _stores?.Note(GoodsFlow.LostOnGround, [new GoodAmount(pile.Good, blown)]);
            }
        }
    }
}

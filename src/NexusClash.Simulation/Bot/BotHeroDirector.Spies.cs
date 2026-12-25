using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Where the Bot's Hero throws a fan of blades, and when it sends the storm it has out to another place.</summary>
internal sealed partial class BotHeroDirector
{
    /// <summary>The enemy to throw at so that the most blades hit, as many as a line should find enemies at least; null when so few would.</summary>
    private Vector3? FanAim(BotWorld w, UnitState unit, BladeFan fan)
    {
        Vector3? best = null;
        int most = w.Tuning.HeroEnemiesOnALine - 1;
        foreach (UnitState aim in _enemies)
        {
            Vector3 to = aim.Position - unit.Position;
            float distance = UnitMover.FlatDistance(aim.Position, unit.Position);
            if (distance < 0.1f || distance > fan.Length)
            {
                continue;
            }

            int hits = 0;
            float yaw = BotWorld.Atan2(to.X, to.Z);
            foreach (UnitState enemy in _enemies)
            {
                hits += HitsOn(unit, enemy, fan, yaw);
            }

            if (hits > most)
            {
                (best, most) = (aim.Position, hits);
            }
        }

        return best;
    }

    private static int HitsOn(UnitState unit, UnitState enemy, BladeFan fan, float yaw)
    {
        int hits = 0;
        for (int i = 0; i < fan.Blades; i++)
        {
            float heading = yaw + fan.AngleOf(i);
            Vector3 end = unit.Position + (new Vector3((float)SimMath.Sin(heading), 0f, (float)SimMath.Cos(heading)) * fan.Length);
            hits += UnitMover.FlatDistanceToSegment(enemy.Position, unit.Position, end) <= (fan.Width * 0.5f) + enemy.CollisionRadius ? 1 : 0;
        }

        bool isClose = UnitMover.FlatDistance(enemy.Position, unit.Position) - enemy.CollisionRadius <= fan.CloseRange;
        return SimMath.Min(hits, isClose ? fan.MostHitsClose : 1);
    }

    /// <summary>Sends <paramref name="flock"/> to the thickest crowd in reach once nobody it could hurt is left where it is or goes.</summary>
    private void SendOn(BotWorld w, UnitState unit, AbilitySlot slot, AbilityRecord ability, AbilityArea flock)
    {
        if (ability.Effect is DamageStorm storm && CountEnemiesNear(flock.Exit, storm.Radius) == 0
            && DensestSpot(w, unit, ability.CastRange, storm.Radius) is Vector3 spot)
        {
            Cast(w, unit, slot, spot);
        }
    }
}

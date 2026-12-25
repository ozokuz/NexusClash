using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>A Hero whose HP follow its Side's Hoard (<see cref="HoardHealth"/>), and fire that leaves the ground burning (<see cref="BurningLine"/>).</summary>
public sealed partial class Match
{
    /// <summary>Fits the Hero's maximum HP to the level of its Side's Hoard now, wherever it is.</summary>
    private void GrowWithHoard(SideId side)
    {
        if (LivingUnitOf(HeroOf(side)) is UnitState { IsAlive: true } unit && HeroRecordOf(unit).EffectOf<HoardHealth>() is HoardHealth growth)
        {
            int level = FactionOf(side).Hoard?.LevelOf(HoardOf(side)) ?? 0;
            unit.ResizeHp(Definitions.GetUnit(unit.Definition).MaxHp + (level * growth.HpPerLevel));
        }
    }

    /// <summary>Hits the line like a <see cref="PiercingLine"/> and sets it on fire, as far as it went. Returns its end.</summary>
    private Vector3 BreatheFire(UnitState hero, DefinitionId ability, BurningLine line, Vector3 point)
    {
        Vector3 end = HitLine(hero, point, line.Length, line.Width, line.Damage);
        AddArea(hero, ability, Vector3.Lerp(hero.Position, end, 0.5f), end, line.Seconds);
        return end;
    }

    private void BurnEnemiesOn(AbilityArea area, BurningLine line)
    {
        Vector3 from = area.Position - (area.Exit - area.Position);
        HurtAll(EnemiesOnLine(area.Side, from, area.Exit, line.Width), line.PulseDamage, area.Caster, area.Side);
    }
}

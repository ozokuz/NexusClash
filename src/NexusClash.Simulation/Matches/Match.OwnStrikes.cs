using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>Weapons that kill their user (<see cref="WeaponRecord.KillsUser"/>).</summary>
public sealed partial class Match
{
    /// <summary>
    /// <paramref name="unit"/> landed a strike: with such a weapon it dies of it, also when a braced building took no damage.
    /// One that a Hero lets live through a strike does so once.
    /// It leaves at the tick's removal point as any Unit that fell, counted as lost but as nobody's kill.
    /// </summary>
    private void DieByOwnStrike(UnitState unit)
    {
        if (Definitions.GetUnit(unit.Definition).Weapon is { KillsUser: true } && !unit.Conditions.SurviveStrike())
        {
            DamageUnit(unit.Id, unit.Hp);
        }
    }
}

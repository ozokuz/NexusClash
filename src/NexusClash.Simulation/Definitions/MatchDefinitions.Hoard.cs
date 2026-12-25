using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what the definitions say about Hoards.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateHoard(FactionRecord faction)
    {
        if (faction.Hoard is not HoardRecord hoard)
        {
            return;
        }

        if (hoard.WeightPerLevel <= 0 || hoard.MaxLevel <= 0 || (long)hoard.WeightPerLevel * hoard.MaxLevel > int.MaxValue
            || !(hoard.DamagePerLevel >= 0f) || !float.IsFinite(hoard.DamagePerLevel)
            || !(hoard.ProtectionPerLevel >= 0f) || !(hoard.DamageTakenFactor(hoard.MaxLevel) > 0f))
        {
            throw new ArgumentException($"the Hoard of Faction \"{faction.Id}\" has no levels, weakens its Units or makes them take no damage at all.");
        }

        foreach (GoodRecord good in Goods)
        {
            if (good.HoardWeight < 0)
            {
                throw new ArgumentException($"Good \"{good.Id}\" takes away from the Hoard of Faction \"{faction.Id}\".");
            }
        }
    }
}

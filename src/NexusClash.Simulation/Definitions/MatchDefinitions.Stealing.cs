using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks what the definitions say about stealing.</summary>
public sealed partial class MatchDefinitions
{
    private static void ValidateStealing(UnitRecord unit)
    {
        string owner = $"Unit \"{unit.Id}\"";
        if (unit.Stealing is StealingRecord stealing)
        {
            if (stealing.Amount <= 0 || !(stealing.Seconds > 0f) || stealing.ThievesPerBuilding <= 0)
            {
                throw new ArgumentException($"{owner} steals nothing, in no time, or from buildings nobody may rob.");
            }

            if (unit.Gathering != null)
            {
                throw new ArgumentException($"{owner} both gathers and steals, so its cargo could be either.");
            }
        }

        if (unit.Weapon is { MagazineDrain: < 0 })
        {
            throw new ArgumentException($"{owner} fills the Magazines it hits.");
        }
    }

    private void ValidateStealing(FactionRecord faction)
    {
        if (faction.UnusedGoodsBecome is DefinitionId good)
        {
            RequireGood(good, $"Faction \"{faction.Id}\"");
        }
    }
}

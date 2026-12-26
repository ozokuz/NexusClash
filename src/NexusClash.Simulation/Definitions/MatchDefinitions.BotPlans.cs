using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>What Bots plan where a world pays in other Goods than their Factions know from home.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// These definitions with the Bot plans as <paramref name="world"/> needs them: what buildings cost there in place of another Good is gathered in its place too, first and
    /// as carefully. Without a <paramref name="world"/>, and where nothing is swapped, they stay as they are.
    /// </summary>
    private MatchDefinitions WithBotPlansIn(EnvironmentRecord? world)
    {
        if (world == null || world.CostSwaps.Count == 0)
        {
            return this;
        }

        DefinitionId In(DefinitionId good) => world.CostSwaps.Where(swap => swap.Good == good).Select(swap => swap.By).FirstOrDefault(good);
        DefinitionId StationIn(DefinitionId building) => GetBuilding(building).StationGood is DefinitionId good && In(good) is var by && by != good
            ? Buildings.Where(other => other.StationGood == by).Select(other => other.Id).FirstOrDefault(building)
            : building;
        return new MatchDefinitions(
            Rules,
            BotTuning,
            Goods,
            Units,
            Buildings,
            Recipes,
            [.. Factions.Select(faction => faction with
            {
                BotPlan = faction.BotPlan with
                {
                    Opening = [.. faction.BotPlan.Opening.Select(StationIn)],
                    StaffFirst = [.. faction.BotPlan.StaffFirst.Select(In)],
                    ScarceGoods = [.. faction.BotPlan.ScarceGoods.Select(scarce => scarce with { Good = In(scarce.Good), ComparedTo = scarce.ComparedTo is DefinitionId other ? In(other) : null })],
                },
            })],
            Modes,
            Environments);
    }
}

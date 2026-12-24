using System.Linq;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Match rules whose default Faction gets its Units from Housing: its Lodge (HQ, Housing 6) brings a
/// Worker every 10 s, its Cottage (Housing 4) one every 20 s, up to 9 Units, opening with 4 Workers.
/// </summary>
internal static class HousingFaction
{
    public static readonly DefinitionId Lodge = new("test_lodge");
    public static readonly DefinitionId Cottage = new("test_cottage");

    public static MatchRulesResource Rules()
    {
        MatchRulesResource rules = TestCatalogs.RulesWithAdded(
            TestCatalogs.CopyBuilding(BuildingIds.Hq, hq => SetHousing(hq, Lodge, "Lodge", housing: 6, seconds: 10f)),
            TestCatalogs.CopyBuilding(BuildingIds.MetalFactory, cottage =>
            {
                SetHousing(cottage, Cottage, "Cottage", housing: 4, seconds: 20f);
                cottage.IsAutomaticFactory = false;
            }));
        var faction = (FactionDefinition)rules.FactionCatalog!.Factions[0].Duplicate();
        faction.Hq = Lodge.Value;
        faction.Buildings = [.. faction.Buildings.Where(id => id != BuildingIds.Hq.Value)];
        faction.UnitCap = 9;
        rules.FactionCatalog = new FactionCatalogResource { Factions = [faction] };
        return rules;
    }

    private static void SetHousing(BuildingDefinition building, DefinitionId id, string name, int housing, float seconds)
    {
        building.Id = id.Value;
        building.DisplayName = name;
        building.Housing = housing;
        building.ArrivingUnit = UnitIds.Worker.Value;
        building.ArrivalSeconds = seconds;
    }
}

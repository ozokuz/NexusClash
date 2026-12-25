using GdUnit4;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Simulation.Definitions;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>What a Unit steals and what its Faction makes of it convert to the records the simulation reads, and to nothing for everyone else.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class StealingDefinitionConversionTests
{
    [TestCase]
    public void OnlyAUnitWithAnAmountToStealSteals()
    {
        UnitDefinition thief = new() { Id = "test_thief", StealAmount = 8, StealSeconds = 3f, ThievesPerBuilding = 2 };

        AssertThat(thief.ToRecord().Stealing).IsEqual(new StealingRecord(8, 3f, 2));
        AssertThat(new UnitDefinition { Id = "test_unit" }.ToRecord().Stealing).IsNull();
        AssertThat(new FactionDefinition { Id = "test_faction", Hq = "hq" }.ToRecord().UnusedGoodsBecome).IsNull();
    }
}

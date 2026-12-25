using GdUnit4;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Simulation.Definitions;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>What a Faction leaves of wrecks, what Cranking a building does, how a shot bursts and the room a Unit takes convert to the records the simulation reads.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class WreckageDefinitionConversionTests
{
    [TestCase]
    public void AFactionsWreckageConvertsToItsRecord()
    {
        FactionDefinition faction = new()
        {
            Id = "test_faction",
            Hq = "hq",
            Wreckage = new WreckageDefinition { Good = "ore", Range = 10f, BuildingShare = 0.25f, UnitShare = 0.5f, UnitMinimum = 2, Seconds = 120f },
        };

        AssertThat(faction.ToRecord().Wreckage).IsEqual(new WreckageRecord
        {
            Good = new DefinitionId("ore"),
            Range = 10f,
            BuildingShare = 0.25f,
            UnitShare = 0.5f,
            UnitMinimum = 2,
            Seconds = 120f,
        });
        AssertThat(new FactionDefinition { Id = "test_faction", Hq = "hq" }.ToRecord().Wreckage).IsNull();
    }

    [TestCase]
    public void ABuildingsCrankAndTheGoodBroughtToItConvertToItsRecord()
    {
        BuildingRecord shop = new BuildingDefinition
        {
            Id = "test_shop",
            DeliveryGood = "ore",
            Crank = new CrankDefinition { WorkFactor = 2f, HpShareLostPerSecond = 0.03f, BlastDamage = 40, BlastRadius = 3f },
        }.ToRecord();
        BuildingRecord plain = new BuildingDefinition { Id = "test_plain" }.ToRecord();

        AssertThat(shop.Crank).IsEqual(new CrankRecord { WorkFactor = 2f, HpShareLostPerSecond = 0.03f, BlastDamage = 40, BlastRadius = 3f });
        AssertThat(shop.DeliveryGood).IsEqual(new DefinitionId("ore"));
        AssertThat(plain.Crank).IsNull();
        AssertThat(plain.DeliveryGood).IsNull();
    }

    [TestCase]
    public void AShotThatBurstsConvertsToItsRecordAndAPlainOneToNone()
    {
        UnitRecord unit = new UnitDefinition { Id = "test_unit", WeaponDamage = 30, AttackInterval = 2f, AttackRange = 8f, BlastRadius = 1f, ScatterChance = 0.25f, ScatterDistance = 1.5f }.ToRecord();
        UnitRecord plain = new UnitDefinition { Id = "test_plain", WeaponDamage = 30, AttackInterval = 2f, AttackRange = 8f }.ToRecord();

        AssertThat(unit.Weapon!.Blast).IsEqual(new BlastRecord(1f, 0.25f, 1.5f));
        AssertThat(plain.Weapon!.Blast).IsNull();
        AssertThat(new BuildingDefinition { Id = "test_post", WeaponBlastRadius = 1f }.ToRecord().WeaponBlast).IsEqual(new BlastRecord(1f));
        AssertThat(new BuildingDefinition { Id = "test_tower" }.ToRecord().WeaponBlast).IsNull();
    }

    [TestCase]
    public void AUnitTakesAWholePlaceUnlessItSaysHalf()
    {
        AssertThat(new UnitDefinition { Id = "test_unit" }.ToRecord().HalfPlaces).IsEqual(2);
        AssertThat(new UnitDefinition { Id = "test_unit", HalfPlaces = 1 }.ToRecord().HalfPlaces).IsEqual(1);
    }
}

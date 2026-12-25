using GdUnit4;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Factions.Rules;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>The Oaths a Faction swears, a Unit's aura and its attack speed by wounds convert to the records the simulation reads.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class OathDefinitionConversionTests
{
    [TestCase]
    public void AFactionsOathsConvertToTheirRecord()
    {
        OathsRecord record = new FactionDefinition { Id = "test_faction", Hq = "hq", Oaths = OathRules.MakeOaths() }.ToRecord().Oaths!;

        AssertThat(record with { Oaths = [] }).IsEqual(new OathsRecord
        {
            SwornAt = OathRules.Stone,
            Good = OathRules.Honour,
            Offers = 3,
            SecondsBetween = 20f,
            BrokenDamageFactor = 0.8f,
            BrokenSeconds = 30f,
        });
        AssertThat(record.Oaths.Count).IsEqual(3);
        AssertThat(record.Oaths[1]).IsEqual(new OathRecord
        {
            Id = new DefinitionId("test_ground"),
            Task = OathTask.HoldGround,
            Count = 4,
            Seconds = 120f,
            HoldSeconds = 40f,
            Reward = 15,
        });
        AssertThat(new FactionDefinition { Id = "test_faction", Hq = "hq" }.ToRecord().Oaths).IsNull();
    }

    [TestCase]
    public void AnOathFillsItsNumbersIntoItsText() =>
        AssertThat(OathRules.MakeOaths().Oaths[1].Describe()).IsEqual(
            "Keep 4 fighters closer to an enemy HQ than to yours for 40 s without a break, within 120 s. Pays 15 Honour.");

    [TestCase]
    public void AnAuraConvertsToItsRecordWithTheFactorsItChanges()
    {
        UnitDefinition piper = new()
        {
            Id = "test_piper",
            Aura = new AuraDefinition { Radius = 6f, Units = ["worker"], DamageFactor = 1.15f, SpeedFactor = 1.1f, StandBehind = 3f, EscortSlack = 0.5f, EscortReach = 2f },
        };

        AssertThat(piper.IsCombatUnit).IsTrue();
        AssertThat(piper.ToRecord().Weapon).IsNull();
        AssertThat(piper.ToRecord().Aura).IsEqual(new AuraRecord
        {
            Radius = 6f,
            Units = [new DefinitionId("worker")],
            Effects = [new AuraEffect(UnitConditionKind.DamageDealt, 1.15f), new AuraEffect(UnitConditionKind.MoveSpeed, 1.1f)],
            StandBehind = 3f,
            EscortSlack = 0.5f,
            EscortReach = 2f,
        });
        AssertThat(new UnitDefinition { Id = "test_plain" }.IsCombatUnit).IsFalse();
        AssertThat(new UnitDefinition { Id = "test_plain" }.ToRecord().Aura).IsNull();
    }

    [TestCase]
    public void AttackSpeedByWoundsConvertsAndIsOffUnlessItSaysSo()
    {
        UnitRecord cleaver = new UnitDefinition { Id = "test_cleaver", WeaponDamage = 12, AttackInterval = 1.1f, AttackRange = 1.25f, WoundedAttackSpeed = 1.5f }.ToRecord();
        UnitRecord plain = new UnitDefinition { Id = "test_plain", WeaponDamage = 12, AttackInterval = 1.1f, AttackRange = 1.25f }.ToRecord();

        AssertThat(cleaver.Weapon!.WoundedAttackSpeed).IsEqual(1.5f);
        AssertThat(plain.Weapon!.WoundedAttackSpeed).IsEqual(1f);
    }
}

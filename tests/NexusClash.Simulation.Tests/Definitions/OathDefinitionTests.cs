using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>The definitions of Oaths, auras and attack speed by wounds: what they bring into a match, and which mistakes are refused.</summary>
public sealed class OathDefinitionTests
{
    private static MatchDefinitions Definitions(Func<OathsRecord, OathsRecord>? oaths = null, Func<UnitRecord, UnitRecord>? piper = null, Func<UnitRecord, UnitRecord>? brawler = null)
    {
        MatchDefinitions definitions = TestSwearers.AddTo(TestMatches.Definitions());
        return definitions.With(
            units: [.. definitions.Units.Select(unit => unit.Id == TestSwearers.Piper && piper != null ? piper(unit) : unit.Id == TestSwearers.Brawler && brawler != null ? brawler(unit) : unit)],
            factions: [.. definitions.Factions.Select(faction => faction.Oaths != null && oaths != null ? faction with { Oaths = oaths(faction.Oaths) } : faction)]);
    }

    [Fact]
    public void AFactionDealsInTheGoodItsOathsPayAndOthersDont()
    {
        MatchDefinitions definitions = Definitions();

        Assert.Contains(TestSwearers.Honour, definitions.GoodsUsedBy(definitions.GetFaction(TestSwearers.Swearers)));
        Assert.DoesNotContain(TestSwearers.Honour, definitions.GoodsUsedBy(definitions.Factions[0]));
    }

    [Fact]
    public void AUnitWithAnAuraIsACombatUnitWithoutAWeapon()
    {
        MatchDefinitions definitions = Definitions();

        Assert.True(definitions.GetUnit(TestSwearers.Piper).IsCombatUnit);
        Assert.True(definitions.GetUnit(TestSwearers.Brawler).IsCombatUnit);
        Assert.False(definitions.GetUnit(TestMatches.Worker).IsCombatUnit);
    }

    [Fact]
    public void SenselessOathsAreRefused()
    {
        DefinitionId unknown = new("nothing");
        Refused(rule => rule with { Good = unknown });
        Refused(rule => rule with { SwornAt = unknown });
        Refused(rule => rule with { SwornAt = TestMatches.MetalFactory });
        Refused(rule => rule with { Oaths = [] });
        Refused(rule => rule with { Oaths = [rule.Oaths[0], rule.Oaths[0]] });
        Refused(rule => rule with { Oaths = [rule.Oaths[0] with { Seconds = 0f }] });
        Refused(rule => rule with { Oaths = [TestSwearers.OathOf(OathTask.HoldGround) with { HoldSeconds = 200f }] });

        static void Refused(Func<OathsRecord, OathsRecord> change) => Assert.Throws<ArgumentException>(() => Definitions(oaths: change));
    }

    [Fact]
    public void SenselessAurasAndWoundsAreRefused()
    {
        Refused(aura => aura with { Units = [] });
        Refused(aura => aura with { Units = [new("nothing")] });
        Refused(aura => aura with { Radius = 0f });
        Refused(aura => aura with { StandBehind = 7f });
        Refused(aura => aura with { Effects = [new AuraEffect(UnitConditionKind.DamageDealt, 0f)] });
        Assert.Throws<ArgumentException>(() => Definitions(brawler: unit => unit with { Weapon = unit.Weapon! with { WoundedAttackSpeed = 0.5f } }));

        static void Refused(Func<AuraRecord, AuraRecord> change) =>
            Assert.Throws<ArgumentException>(() => Definitions(piper: unit => unit with { Aura = change(unit.Aura!) }));
    }
}

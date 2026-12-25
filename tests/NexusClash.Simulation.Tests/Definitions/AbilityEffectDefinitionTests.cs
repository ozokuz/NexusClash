using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Definitions;

public sealed class AbilityEffectDefinitionTests
{
    /// <summary>Effects that would never end or do nothing: with a number of their own, of the leap in them, or of a condition they give.</summary>
    public static TheoryData<AbilityEffect> Senseless =>
    [
        new RollingBarrel(Length: 10f, Speed: 5f, Radius: 0f, BlastRadius: 2f, Damage: 30),
        new LeaveBody(new DefinitionId("worker"), Damage: 30, BlastRadius: 2f, new LeapToPoint(0f, OverBuildings: true, OverCliffs: true), ShippedGoods.Wood, RebuildGoods: 5),
        new AffectUnits(AffectedUnits.Enemies, 5f, [], [new UnitCondition(UnitConditionKind.Stunned, 0f)]),
        new PostponeContract(0f),
    ];

    [Theory]
    [MemberData(nameof(Senseless), DisableDiscoveryEnumeration = true)]
    public void DefinitionsRefuseAnEffectThatWouldNeverEndOrDoNothing(AbilityEffect effect)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() => TargetCaster.With(TargetCaster.Cast(effect, AbilityTargeting.Point)));
        Assert.Contains("test_cast", error.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => TestTradingHero.Definitions(cast: effect));
    }
}

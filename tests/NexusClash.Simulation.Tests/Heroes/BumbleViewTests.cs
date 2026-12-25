using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What each viewer sees of Sir Bumble's abilities, on the Host and over LAN.</summary>
public sealed class BumbleViewTests
{
    private static readonly Viewer[] _all = [Viewer.Of(SideId.Cyan), Viewer.Of(SideId.Orange), Viewer.Spectator];

    /// <summary>What <paramref name="viewer"/> is told now, as a Guest gets it.</summary>
    private static MatchView Told(Match match, Viewer viewer)
    {
        MatchView view = Observer.Observe(match, viewer);
        var sent = MatchSnapshot.Decode(MatchSnapshot.Encode(view, []));
        Assert.Equal(view with { Fog = null }, sent.View);
        return sent.View;
    }

    private static UnitConditionFlags ConditionsOf(Match match, Viewer viewer, EntityId unit) => Told(match, viewer).Units.Single(each => each.Id == unit).Conditions;

    [Fact]
    public void EveryoneSeesHisPlateAndHisSideWhenItIsReadyAgain()
    {
        Match match = TestHeroes.Match(ShippedCombhold.Id);
        EntityId bumble = CombholdStage.Unit(match, ShippedHeroes.Bumble, 0f);
        float wait = ShippedDefinitions.Effect<IgnoreHit>(ShippedHeroes.Bumble).AfterSeconds;
        CombholdStage.Seconds(match, wait - 1f);
        Assert.All(_all, viewer => Assert.False(ConditionsOf(match, viewer, bumble).HasFlag(UnitConditionFlags.IgnoresNextHit)));
        Assert.InRange(Told(match, _all[0]).Units.Single(each => each.Id == bumble).Detail!.Hero!.CooldownOf(AbilitySlot.CombatPassive), 0.9f, 1.1f);

        CombholdStage.Seconds(match, 1.1f);
        Assert.All(_all, viewer => Assert.True(ConditionsOf(match, viewer, bumble).HasFlag(UnitConditionFlags.IgnoresNextHit)));
        Assert.Equal(0f, Told(match, _all[0]).Units.Single(each => each.Id == bumble).Detail!.Hero!.CooldownOf(AbilitySlot.CombatPassive));
    }

    [Fact]
    public void NoEnemyIsToldWhereHeWasNorThatAUnitIsFasterForIt()
    {
        // Two matches that differ only in where he was: Orange must be told the same.
        List<MatchView> told = [];
        foreach (Vector3 was in new[] { Vector3.Zero, new Vector3(-28f, 0f, 20f) })
        {
            Match match = CombholdStage.OnFlatGround();
            UnitState bumble = match.GetUnit(CombholdStage.Unit(match, ShippedHeroes.Bumble, was.X, was.Z));
            EntityId guard = CombholdStage.Unit(match, ShippedCombhold.DroneGuard, -10f);
            CombholdStage.Seconds(match, 0.2f);
            bumble.Position = new Vector3(-28f, 0f, -15f);
            TestOrders.Move(match, [guard], new Vector3(6f, 0f, 0f));
            TestMatches.RunTicks(match, 2);

            bool knows = was == Vector3.Zero;
            Assert.Equal(knows, ConditionsOf(match, _all[0], guard).HasFlag(UnitConditionFlags.MovesFaster));
            Assert.Equal(knows, ConditionsOf(match, _all[2], guard).HasFlag(UnitConditionFlags.MovesFaster));
            match.GetUnit(guard).Position = new Vector3(-9f, 0f, 0f);
            told.Add(Told(match, _all[1]) with { Fog = null });
        }

        Assert.Equal(told[0].Units, told[1].Units);
    }
}

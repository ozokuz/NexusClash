using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What each viewer sees of Queen Amberlyn IV's abilities, on the Host and over LAN.</summary>
public sealed class AmberlynViewTests
{
    /// <summary>What a Guest of <paramref name="side"/> is told now, which is just what it would see on the Host.</summary>
    private static MatchView Told(Match match, SideId side)
    {
        MatchView view = Observer.Observe(match, Viewer.Of(side));
        MatchView sent = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;
        Assert.Equal(view with { Fog = null }, sent);
        return sent;
    }

    private static UnitConditionFlags ConditionsOf(MatchView view, EntityId unit) => view.Units.Single(seen => seen.Id == unit).Conditions;

    [Fact]
    public void JellyAndADecreeShowToAllInSightAndTheNeighboursBehindItToHerTeamAlone()
    {
        Match match = CombholdStage.OnFlatGround();
        EntityId queen = CombholdStage.Unit(match, ShippedHeroes.Amberlyn, 0f);
        EntityId stinger = CombholdStage.Unit(match, ShippedCombhold.Stinger, 3f);
        EntityId guard = CombholdStage.Unit(match, ShippedCombhold.DroneGuard, -3f);
        EntityId yard = CombholdStage.Building(match, ShippedCombhold.RoyalYard, 4f, 6f);
        TestHeroes.MustCast(match, queen, AbilitySlot.FirstCombat, target: stinger);
        TestHeroes.MustCast(match, queen, AbilitySlot.Support, target: yard);

        MatchView mine = Told(match, SideId.Cyan);
        MatchView theirs = Told(match, SideId.Orange);
        const UnitConditionFlags Jellied = UnitConditionFlags.Enlarged | UnitConditionFlags.SurvivesStrike | UnitConditionFlags.Armoured | UnitConditionFlags.DealsMoreDamage;
        Assert.All(new[] { mine, theirs }, view =>
        {
            Assert.Equal(Jellied, ConditionsOf(view, stinger) & Jellied);
            Assert.Equal(UnitConditionFlags.DealsMoreDamage, ConditionsOf(view, guard) & Jellied);
            Assert.True(view.Buildings.Single(building => building.Id == yard).Conditions.HasFlag(BuildingConditionFlags.ExtraNeighbours));
        });
        Assert.Equal(2, mine.Buildings.Single(building => building.Id == yard).Detail!.Neighbours!.Value.Extra);
        Assert.Null(theirs.Buildings.Single(building => building.Id == yard).Detail);
    }

    [Fact]
    public void ASwarmTakesSightFromItsUnitsTeamAndShowsOnlyWhereTheUnitIsSeen()
    {
        Match match = TestHeroes.Match(ShippedCombhold.Id, fogOfWar: true);
        EntityId queen = CombholdStage.Unit(match, ShippedHeroes.Amberlyn, 0f);
        EntityId enemy = CombholdStage.Unit(match, TestMatches.Worker, 8f, 0f, SideId.Orange);
        MatchStartSettings settings = match.Settings;
        ViewFog guest = new(settings.Format, SideId.Orange, settings.MapSize, settings.Map?.Terrain, match.Definitions);
        TestMatches.RunTicks(match, 1);
        MatchView before = Told(match, SideId.Orange);
        Assert.Contains(before.Units, unit => unit.Id == queen);
        guest.Update(before);

        TestHeroes.MustCast(match, queen, AbilitySlot.SecondCombat, target: enemy);
        TestMatches.RunTicks(match, 2);

        // Its Side no longer sees her, but sees what follows its own Unit, and how little that sees.
        MatchView theirs = Told(match, SideId.Orange);
        Assert.DoesNotContain(theirs.Units, unit => unit.Id == queen);
        Assert.Equal(enemy, Assert.Single(theirs.Areas).Carrier);
        Assert.Equal(2f, theirs.Units.Single(unit => unit.Id == enemy).SightLimit);
        Assert.Equal(Observer.Observe(match, Viewer.Of(SideId.Orange)).Fog!.Cells, guest.Update(theirs).Cells);

        // Out of her Side's sight the swarm goes with its Unit.
        Assert.Equal(enemy, Assert.Single(Told(match, SideId.Cyan).Areas).Carrier);
        match.GetUnit(enemy).Position = new Vector3(20f, 0f, 0f);
        TestMatches.RunTicks(match, 1);
        Assert.Empty(Told(match, SideId.Cyan).Areas);
    }
}

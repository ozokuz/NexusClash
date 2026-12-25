using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Heroes;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>A Unit that fights better near its own Side's buildings: a test-only Combat robot with that rule.</summary>
public sealed class HomeGroundTests
{
    private const float Radius = 10f;

    /// <summary>The edge of the 3 m wide Station is 1.5 m nearer than its middle. Both robots have the rule, so the enemy's own building helps the enemy.</summary>
    [Theory]
    [InlineData(SideId.Cyan, 11f, false, 15, 8)]
    [InlineData(SideId.Cyan, 13f, false, 10, 10)]
    [InlineData(SideId.Cyan, 11f, true, 10, 10)]
    [InlineData(SideId.Orange, 5f, false, 8, 15)]
    public void ItDealsMoreAndTakesLessOnlyNearAFinishedBuildingOfItsOwnSide(SideId owner, float metres, bool isSite, int dealt, int taken)
    {
        Match match = OnFlatGround();
        match.AddBuilding(owner, TestMatches.Station, new Vector3(0f, 0f, -metres), underConstruction: isSite);
        EntityId guard = Robot(match, SideId.Cyan, 0f);
        EntityId enemy = Robot(match, SideId.Orange, 4f);

        EntityDamaged[] hits = [.. CombatTestMatches.RunTicksCollecting(match, 40).OfType<EntityDamaged>()];

        Assert.Equal(dealt, hits.First(hit => hit.Source == guard).Amount);
        Assert.Equal(taken, hits.First(hit => hit.Source == enemy).Amount);
    }

    [Fact]
    public void ItsTeamAndASpectatorSeeItAndAnEnemyDoesNot()
    {
        Match match = OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.Station, Vector3.Zero);
        EntityId guard = Robot(match, SideId.Cyan, 4f);

        Assert.True(IsShownTo(Viewer.Of(SideId.Cyan)));
        Assert.True(IsShownTo(Viewer.Spectator));
        Assert.False(IsShownTo(Viewer.Of(SideId.Orange)));

        bool IsShownTo(Viewer viewer) =>
            Observer.Observe(match, viewer).Units.Single(unit => unit.Id == guard).Conditions.HasFlag(UnitConditionFlags.OnHomeGround);
    }

    private static EntityId Robot(Match match, SideId side, float x)
    {
        EntityId robot = match.SpawnUnit(side, TestMatches.CombatRobot, new Vector3(x, 0f, 0f));
        match.SetAmmo(robot, 20);
        return robot;
    }

    /// <summary>Combat robots with 10 damage and a home ground, without Fog of war.</summary>
    private static Match OnFlatGround()
    {
        MatchDefinitions definitions = TestMatches.Definitions();
        HomeGroundRecord home = new() { Radius = Radius, DamageFactor = 1.5f, DamageTakenFactor = 0.8f };
        definitions = definitions.With(units:
        [
            .. definitions.Units.Select(unit => unit.Id == TestMatches.CombatRobot
                ? unit with { HomeGround = home, Weapon = unit.Weapon! with { Damage = 10 } } : unit),
        ]);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(40f, 40f) };
        return new Match(settings, definitions, TestMaps.FlatPathfinder(40, 40));
    }
}

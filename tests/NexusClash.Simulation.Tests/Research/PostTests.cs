using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Posts (<see cref="PostFighters"/>): fighters that come back to a building, live off what is brought there and eat for two.</summary>
public sealed class PostTests
{
    private static readonly DefinitionId _gate = new("road_gate");

    [Fact]
    public void AFighterComesBackToItsPostAndCantRetrainUntilItIsRelieved()
    {
        Match match = Begin(out EntityId gate, out UnitState fighter);
        Assert.True(Take(match, fighter, gate).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => IsAt(match, fighter, gate), 40f));

        TestMatches.Order(match, SideId.Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Cyan, [fighter.Id], new Vector3(8f, 0f, 8f), 1f, 0f));
        Assert.True(TestMatches.RunUntil(match, () => !IsAt(match, fighter, gate), 10f));
        Assert.True(TestMatches.RunUntil(match, () => IsAt(match, fighter, gate), 60f));

        BuildingRecord school = match.Definitions.Buildings.First(building => building.Retrains.Any(change => change.From == fighter.Definition));
        EntityId built = match.AddBuilding(SideId.Cyan, school.Id, new Vector3(-14f, 0f, 12f));
        Assert.Equal(OrderRejection.CannotRetrain, TestMatches.Order(match, SideId.Cyan, MatchOrder.Retrain(SideId.Cyan, [fighter.Id], built, school.Retrains.First(change => change.From == fighter.Definition).To)).Rejection);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.LeavePost, SideId.Cyan, [], gate)).Succeeded);
        Assert.True(fighter.Post.IsNone);
    }

    [Fact]
    public void EveryoneWithAPostAtOneBuildingStandsInASpotOfItsOwnAndStaysThere()
    {
        Match match = Begin(out _, out UnitState fighter);
        EntityId depot = match.AddBuilding(SideId.Cyan, new("front_depot"), new Vector3(-14f, 0f, 12f));
        int places = match.Definitions.GetBuilding(match.GetBuilding(depot).Definition).KnowHow!.PostPlaces;
        UnitState[] posted = [.. Enumerable.Range(0, places).Select(i => match.GetUnit(match.SpawnUnit(SideId.Cyan, fighter.Definition, new Vector3(i % 2 * 1.5f, 0f, 9f + (i / 2 * 1.5f)))))];
        Assert.All(posted, unit => Assert.True(Take(match, unit, depot).Succeeded));
        TestMatches.RunTicks(match, TickRate.TicksPerSecond);
        Assert.All(posted, unit => Assert.DoesNotContain(posted, other => other != unit && Vector3.Distance(unit.Mover.Destination, other.Mover.Destination) < unit.Radius + other.Radius));
        Assert.True(TestMatches.RunUntil(match, () => posted.All(unit => IsAt(match, unit, depot) && match.IsUnitIdle(unit.Id) && !unit.Mover.IsMoving), 60f));

        Vector3[] spots = [.. posted.Select(unit => unit.Position)];
        for (int i = 0; i < 10 * TickRate.TicksPerSecond; i++)
        {
            TestMatches.RunTicks(match, 1);
            Assert.All(posted, unit => Assert.False(unit.Mover.IsMoving));
        }

        Assert.All(posted.Zip(spots), at => Assert.Equal(at.Second, at.First.Position));
    }

    [Fact]
    public void AGateAsksForWhatItsFightersUseAndTheyFillUpFromIt()
    {
        Match match = Begin(out EntityId gate, out UnitState fighter);
        DefinitionId shot = ShippedGoods.Mana;
        Assert.Equal(0, LimitOf(match, gate, shot));
        Take(match, fighter, gate);
        Assert.True(TestMatches.RunUntil(match, () => IsAt(match, fighter, gate), 40f));
        Assert.Equal(fighter.Weapon!.MagazineCapacity, LimitOf(match, gate, shot));

        fighter.Weapon!.Ammo = 0;
        match.StageGoods(gate, StoreRole.InTray, [new GoodAmount(shot, fighter.Weapon!.MagazineCapacity)]);
        Assert.True(TestMatches.RunUntil(match, () => fighter.Weapon!.IsMagazineFull, 5f));
        Assert.Equal(0, TestColonies.In(match, gate, StoreRole.InTray)[shot]);
    }

    [Fact]
    public void WhoeverHasAPostEatsForTwo()
    {
        Match match = Begin(out EntityId gate, out UnitState fighter);
        UnitState other = match.GetUnit(match.SpawnUnit(SideId.Cyan, fighter.Definition, new Vector3(4f, 0f, 0f)));
        Take(match, fighter, gate);
        (int posted, int free) = (fighter.Pack!.TicksOfFood, other.Pack!.TicksOfFood);
        TestMatches.RunTicks(match, 10);
        Assert.Equal(2 * (free - other.Pack.TicksOfFood), posted - fighter.Pack.TicksOfFood);
        Assert.True(other.Pack.TicksOfFood < free);
    }

    [Fact]
    public void AFarBuildingThatHoldsOutAgainstTwoAttacksIsTheBreakthrough()
    {
        Match match = TestColonies.Begin();
        EntityId gate = match.AddBuilding(SideId.Cyan, _gate, new Vector3(6f, 0f, 0f));
        EntityId home = match.AddBuilding(SideId.Cyan, _gate, new Vector3(-20f, 0f, 9f));
        DefinitionId army = new("standing_army");
        for (int i = 0; i < 2; i++)
        {
            Attack(home);
        }

        Attack(gate);
        Assert.Equal(1, TestResearch.NoteOf(match, army).Progress);
        Attack(gate);
        Assert.True(TestResearch.NotesOf(match).Broken.Contains(TestResearch.NumberOf(match, army)));

        void Attack(EntityId building)
        {
            int before = match.GetBuilding(building).Hp;
            EntityId enemy = match.SpawnUnit(SideId.Orange, match.Definitions.Units.First(unit => unit is { Weapon: not null, Gathering: null, Hero: null }).Id, match.GetBuilding(building).Position + new Vector3(3f, 0f, 0f));
            match.Submit(SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Attack, SideId.Orange, [enemy], building));
            Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(building).Hp < before, 20f));
            TestDamage.RemoveStrikers(match, [enemy]);
            TestMatches.RunTicks(match, 61 * TickRate.TicksPerSecond);
        }
    }

    private static int LimitOf(Match match, EntityId building, DefinitionId good) => match.Stores!.LimitsOf(match.Stores.At(building)!.InTray!)[good];

    private static bool IsAt(Match match, UnitState fighter, EntityId gate) => Match.DistanceToEdge(match.GetBuilding(gate), fighter.Position) <= 3.5f;

    private static OrderOutcome Take(Match match, UnitState fighter, EntityId gate) => TestMatches.Order(match, SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.TakePost, SideId.Cyan, [fighter.Id], gate));

    private static Match Begin(out EntityId gate, out UnitState fighter)
    {
        Match match = TestColonies.Begin();
        match.StageTechnologies(SideId.Cyan, new DefinitionId("standing_army"));
        gate = match.AddBuilding(SideId.Cyan, _gate, new Vector3(-4f, 0f, 0f));
        DefinitionId shooter = match.Definitions.Buildings.SelectMany(building => building.Retrains).Select(change => change.From)
            .First(unit => match.Definitions.GetUnit(unit) is { Weapon.Magazine: MagazineRecord magazine, Gathering: null, Hero: null } && magazine.Good == ShippedGoods.Mana);
        EntityId id = match.SpawnUnit(SideId.Cyan, shooter, new Vector3(2f, 0f, 0f));
        fighter = match.GetUnit(id);
        return match;
    }
}

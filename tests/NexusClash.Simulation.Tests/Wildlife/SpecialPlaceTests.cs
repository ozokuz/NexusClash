using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Wildlife;

/// <summary>Places worth moving for (<see cref="SpecialPlaceRecord"/>): worked with care they give one thing, broken up another.</summary>
public sealed class SpecialPlaceTests
{
    private static readonly Vector3 _spot = new(8f, 0f, 0f);
    private static readonly SpecialPlaceRecord _wreck = TestPlaces.Place with { Find = [new GoodAmount(ShippedGoods.Mana, 7)], Guard = new PlaceGuardRecord(TestWildlife.Strong.Id, 100, 8f, 12f) };

    [Fact]
    public void WhoGathersFromItGetsItsGoodAndNothingElse()
    {
        Match match = TestPlaces.Begin(TestPlaces.Trunk, TestPlaces.Place);
        SpecialPlaceState place = match.StagePlace(TestPlaces.Place.Id, _spot);
        Gather(match, place);

        Assert.True(TestMatches.RunUntil(match, () => IsUsedUp(match, place), 90f), "They didn't finish.");
        Assert.Equal(0, TestWildlife.OnGround(match, ShippedGoods.Crystal));
        Assert.Null(match.FindGoodsError());
    }

    /// <summary>It is quicker, and what it gave otherwise is lost.</summary>
    [Fact]
    public void WhoClearsItGetsTheOtherGoodInstead()
    {
        Match match = TestPlaces.Begin(TestPlaces.Trunk, TestPlaces.Place);
        SpecialPlaceState place = match.StagePlace(TestPlaces.Place.Id, _spot);
        Clear(match, place);

        Assert.True(TestMatches.RunUntil(match, () => IsUsedUp(match, place), 30f), "They didn't finish.");
        Assert.Equal(2 * 3, TestWildlife.OnGround(match, ShippedGoods.Crystal) + match.Units.Where(unit => unit.Gathering?.CargoType == ShippedGoods.Crystal).Sum(unit => unit.Gathering!.CargoAmount));
        Assert.Equal(0, TestWildlife.OnGround(match, ShippedGoods.Ore));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void WorkWithCareWakesItsGuardAndFindsWhatIsInIt()
    {
        Match match = TestPlaces.Begin(TestPlaces.Trunk, _wreck);
        SpecialPlaceState place = match.StagePlace(_wreck.Id, _spot);
        EntityId[] workers = Gather(match, place);
        Assert.True(TestMatches.RunUntil(match, () => workers.Any(id => match.TryGetUnit(id, out UnitState unit) && unit.Hp < unit.MaxHp), 40f), "Nothing woke.");

        // Somebody kills it, and no other comes.
        TestWildlife.Kill(match, Assert.Single(TestWildlife.Animals(match)));
        Assert.True(TestMatches.RunUntil(match, () => IsUsedUp(match, place), 90f), "They didn't finish.");
        Assert.Empty(TestWildlife.Animals(match));
        Assert.Equal(7, TestWildlife.OnGround(match, ShippedGoods.Mana));
        Assert.Null(match.FindGoodsError());
    }

    [Fact]
    public void BreakingItUpWakesNobodyAndFindsNothing()
    {
        Match match = TestPlaces.Begin(TestPlaces.Trunk, _wreck);
        SpecialPlaceState place = match.StagePlace(_wreck.Id, _spot);
        Clear(match, place);

        Assert.True(TestMatches.RunUntil(match, () => IsUsedUp(match, place), 30f), "They didn't finish.");
        Assert.Empty(TestWildlife.Animals(match));
        Assert.Equal(0, TestWildlife.OnGround(match, ShippedGoods.Mana));
    }

    /// <summary>A spring is there for good: nobody clears it or builds on it, and it can warm what is around it.</summary>
    [Fact]
    public void OneThatIsFixedCantBeClearedNorBuiltOn()
    {
        CoverKindRecord warmth = new() { Id = new DefinitionId("test_warmth") };
        FillRecord spring = TestPlaces.Trunk with
        {
            IsFixed = true,
            IsGathered = false,
            Rough = null,
            Light = new(0, 0),
            Medium = new(0, 0),
            Dense = new(0, 0),
            Covers = [new CoverRecord { Kind = warmth.Id, Shape = CoverShape.Around, Share = 100, Reach = 8f }],
        };
        Match match = TestColonies.BeginWith(whole =>
        {
            MatchDefinitions springs = TestPlaces.With(whole, spring, TestPlaces.Place with { Pieces = 1 });
            return springs.With(environments: [.. springs.Environments.Select(world => world with { Covers = [.. world.Covers, warmth] })]);
        });
        SpecialPlaceState place = match.StagePlace(TestPlaces.Place.Id, _spot);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), _spot + new Vector3(-4f, 0f, 0f));

        Assert.Equal(OrderRejection.NothingToClear, TestOrders.For(match, MatchOrderKind.Clear, [worker], place.Pieces[0]).Rejection);
        Assert.False(TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, _spot).Succeeded);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestColonies.Depot, _spot + new Vector3(0f, 0f, 9f)).Succeeded);
        Assert.True(match.IsCovered(warmth.Id, _spot + new Vector3(6f, 0f, 0f), SideId.Cyan));
        Assert.False(match.IsCovered(warmth.Id, _spot + new Vector3(12f, 0f, 0f), SideId.Cyan));
    }

    /// <summary>Whether it was touched or torn goes into a Keyframe, and its chance comes from the Event seed.</summary>
    [Fact]
    public void AMatchGoesOnTheSameFromAKeyframe()
    {
        Match match = TestPlaces.Begin(TestPlaces.Trunk, _wreck with { Guard = null });
        SpecialPlaceState place = match.StagePlace(_wreck.Id, _spot);
        Gather(match, place);
        Assert.True(TestMatches.RunUntil(match, () => match.GetDeposit(place.Pieces[0]).RemainingYield < TestPlaces.Amount || match.GetDeposit(place.Pieces[1]).RemainingYield < TestPlaces.Amount, 40f));

        Match restored = TestPlaces.Begin(TestPlaces.Trunk, _wreck with { Guard = null });
        restored.RestoreKeyframe(match.CaptureKeyframe());
        TestMatches.RunTicks(match, 1200);
        TestMatches.RunTicks(restored, 1200);
        Assert.Equal(7, TestWildlife.OnGround(restored, ShippedGoods.Mana));
        Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
    }

    private static bool IsUsedUp(Match match, SpecialPlaceState place) => place.Pieces.All(id => match.GetDeposit(id).IsDepleted);

    private static EntityId[] Gather(Match match, SpecialPlaceState place)
    {
        (EntityId station, EntityId[] workers) = TestPlaces.Station(match, place.Position);
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, workers, station).Succeeded);
        return workers;
    }

    private static void Clear(Match match, SpecialPlaceState place)
    {
        EntityId[] workers = [.. Enumerable.Range(0, 2).Select(i => match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), place.Position + new Vector3(-4f, 0f, i * 2f)))];
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.Clear(SideId.Cyan, workers, new ClearArea(place.Position, 6f, 6f, 0))).Succeeded);
    }
}

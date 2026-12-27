using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Forbidden;

/// <summary>The Green Heart, which makes the Cover of other Glades grow or thin.</summary>
public sealed class GreenHeartTests
{
    private const SideId Cyan = SideId.Cyan;
    private static readonly Vector3 _elsewhere = new(-24f, 0f, -20f);

    /// <summary>Lanes into other Glades grow shut from the inside, but an open Glade keeps a way in, so that nobody is ever locked in.</summary>
    [Fact]
    public void LanesGrowNarrowButNeverShut()
    {
        Match match = TestPerils.Closed("green_heart");
        GladeState other = Other(match);
        EntityId[] workers = TestGlades.Workers(match, Cyan, 3);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.OpenGlade(Cyan, workers, other.Id, _elsewhere + new Vector3(12f, 0f, 0f), new("fell"), 3)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => other.Lanes.Count > 0 && other.Lanes[0].Front == null, 400f), "The lane was never done.");
        int wide = other.Cuts.Count;

        TestGlades.CutIn(match, Cyan, workers);
        TestMatches.RunTicks(match, 20 * 60 * TickRate.TicksPerSecond);
        Assert.InRange(other.Cuts.Count, 2, wide - 1);
        EntityId visitor = match.SpawnUnit(Cyan, TestColonies.WorkerOf(match), other.Position);
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, Cyan, [visitor], TestGlades.Middle + new Vector3(-12f, 0f, 0f), 0f, 0.5f)).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(match.GetUnit(visitor).Position, other.Position) > 12f, 60f), "Somebody was locked in.");
    }

    /// <summary>When it sleeps, every Cover is one cell thick and nothing grows; salt takes the Cover off those near.</summary>
    [Theory]
    [InlineData("stream", false)]
    [InlineData("salt", true)]
    public void TheCoverOfOthersThins(string choice, bool opens)
    {
        Match match = TestPerils.Closed("green_heart");
        GladeState other = Other(match);
        TestGlades.Answer(match, new(choice));
        Assert.Equal(opens, other.IsOpen);
        Assert.Equal(opens ? 0 : 1, Thickness(other));
        int left = other.Cuts.Count;
        TestMatches.RunTicks(match, 130 * TickRate.TicksPerSecond);
        Assert.Equal(left, other.Cuts.Count);
    }

    /// <summary>Whoever gives it a garden, and nobody else, may plant hedges from then on, and each blow from close by costs the fighter some HP.</summary>
    [Fact]
    public void TheGardenTeachesHedgesThatPrick()
    {
        Match match = TestPerils.Closed("green_heart");
        DefinitionId hedge = new("thicket_wall");
        LockReason LockFor(SideId side) => match.MayMake(side, hedge, isBuilding: true).Lock;
        Assert.Equal(LockReason.NeedsGlade, LockFor(Cyan));
        TestGlades.Answer(match, new("garden"));
        Assert.Equal((LockReason.None, LockReason.NeedsGlade), (LockFor(Cyan), LockFor(SideId.Orange)));

        EntityId wall = match.AddBuilding(Cyan, hedge, _elsewhere);
        EntityId fighter = match.SpawnUnit(SideId.Orange, TestPerils.Guard, _elsewhere + new Vector3(0f, 0f, 3f));
        int whole = match.GetUnit(fighter).Hp;
        int hits = 0;
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [fighter], wall).Succeeded);
        for (int i = 0; i < 6; i++)
        {
            List<TickEvent> events = [];
            TestMatches.RunUntil(match, () => false, 1f, events);
            hits += events.OfType<EntityDamaged>().Count(hit => hit.Target == wall);
        }

        Assert.True(hits > 0, "Nobody struck the hedge.");
        Assert.Equal(whole - (hits * match.Definitions.GetBuilding(hedge).Thorns!.Damage), match.GetUnit(fighter).Hp);
    }

    /// <summary>A Bot's Hero strikes after everybody was pricked, so its own prick waits for the next tick and has to be in a Keyframe.</summary>
    [Fact]
    public void APrickThatIsStillToComeSurvivesAKeyframe()
    {
        Match match = TestPerils.ClosedFor(ShippedCinderhoard.Id, "green_heart");
        EntityId wall = match.AddBuilding(SideId.Orange, new DefinitionId("thicket_wall"), _elsewhere);
        UnitState hero = match.GetUnit(match.SpawnUnit(Cyan, ShippedHeroes.Vexarra, _elsewhere + new Vector3(0f, 0f, 2f)));
        match.Step([new CastByABot(MatchOrder.CastAbility(Cyan, hero.Id, AbilitySlot.FirstCombat, _elsewhere))]);
        int whole = hero.Hp;
        Assert.True(match.GetBuilding(wall).Hp < match.GetBuilding(wall).MaxHp, "The fire never reached the hedge.");

        Match restored = TestKeyframes.AssertPlaysOn(match, () => TestPerils.ClosedFor(ShippedCinderhoard.Id, "green_heart"), each => each.Step());
        Assert.True(hero.Hp < whole, "The hedge never pricked.");
        Assert.Equal(hero.Hp, restored.GetUnit(hero.Id).Hp);
    }

    private static GladeState Other(Match match)
    {
        match.AddGlade(_elsewhere, TestGlades.WarmStove, TestGlades.Thicket, ring: 3);
        return match.Glades[1];
    }

    /// <summary>How many cells of Cover stand in a straight line from the middle outwards.</summary>
    private static int Thickness(GladeState glade) => Enumerable.Range(0, glade.Screen.Cells / 2).Count(step => glade.Screen[glade.Screen.CellAt(glade.Position + new Vector3(step + 0.5f, 0f, 0.5f))]);

    private sealed class CastByABot(MatchOrder cast) : IOrderSource
    {
        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase == MatchOrderPhase.Bots)
            {
                Assert.Equal(OrderRejection.None, sink.Submit(Cyan, cast).Rejection);
            }
        }
    }
}

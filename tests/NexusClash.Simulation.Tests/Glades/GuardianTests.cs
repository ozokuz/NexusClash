using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What guarded a Glade and was led home: who can do that, what it lives on, whom it attacks, and what becomes of one that nobody feeds.</summary>
public sealed class GuardianTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private const string EatsOften = "modes.long_combined.Glades.Catalogue.weaver.Choices.lead.Effects.0.MealSeconds=20";
    private static readonly DefinitionId _tame = new("tame_guardians");

    /// <summary>A Side without the technology neither sees the Choice nor gets it by asking.</summary>
    [Fact]
    public void OnlyWhoLearnedItLeadsAGuardianHomeAndOnlySoMany()
    {
        Match match = TestPerils.Opened("weaver");
        EntityId camp = TestGlades.AddCamp(match, Cyan);
        Assert.DoesNotContain(TestGlades.Seen(match, Cyan).Content!.Choices, choice => choice.Id.Value == "lead");
        Assert.Equal(OrderRejection.NeedsTechnology, TestGlades.Choose(match, Cyan, camp, new DefinitionId("lead")));

        match.StageTechnologies(Cyan, _tame);
        Assert.Contains(TestGlades.Seen(match, Cyan).Content!.Choices, choice => choice.Id.Value == "lead");
        Assert.DoesNotContain(TestGlades.Seen(match, Orange).Content!.Choices, choice => choice.Id.Value == "lead");
        KeepGuardians rule = match.Definitions.ModeOrDefault(TestColonies.Mode).Research!.Technologies.Single(each => each.Id == _tame).Effects.OfType<KeepGuardians>().Single();
        for (int i = 0; i < rule.Most; i++)
        {
            Keep(match);
        }

        Assert.Equal(OrderRejection.KeepsEnough, TestGlades.Choose(match, Cyan, camp, new DefinitionId("lead")));
    }

    /// <summary>It eats out of the HQ, spares its own Side, goes for the first rival, moves to another post when told to, and gets nothing there from a rival that took it.</summary>
    [Fact]
    public void AGuardianEatsAtItsPostAndAttacksOnlyRivals()
    {
        Match match = Led(out UnitState weaver, EatsOften);
        EntityId hq = match.StartingHqOf(Cyan);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(weaver.Position, match.GetBuilding(hq).Position) < 6f, 60f), "It never came home.");
        int before = TestColonies.In(match, hq, StoreRole.Depot)[TestPerils.Meat];
        TestMatches.RunTicks(match, 25 * TickRate.TicksPerSecond);
        Assert.True(TestColonies.In(match, hq, StoreRole.Depot)[TestPerils.Meat] < before);

        EntityId own = match.SpawnUnit(Cyan, TestPerils.Guard, weaver.Position + new Vector3(3f, 0f, 3f));
        EntityId rival = match.SpawnUnit(Orange, TestPerils.Guard, weaver.Position + new Vector3(3f, 0f, -3f));
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(rival, out UnitState hit) || hit.Hp < hit.MaxHp, 20f), "It let a rival stand there.");
        Assert.Equal(match.GetUnit(own).MaxHp, match.GetUnit(own).Hp);
        Assert.Null(match.FindGoodsError());

        Assert.Equal(OrderRejection.InvalidTarget, TestMatches.Order(match, Cyan, MatchOrder.PostGuardian(Cyan, weaver.Id, match.AddBuilding(Cyan, TestColonies.Sawmill, new Vector3(-12f, 0f, 14f)))).Rejection);
        EntityId gate = match.AddBuilding(Cyan, new DefinitionId("road_gate"), new Vector3(-10f, 0f, -14f));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.PostGuardian(Cyan, weaver.Id, gate)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(weaver.Position, match.GetBuilding(gate).Position) < 5f, 60f), "It never went to its new post.");
        TestKeyframes.AssertPlaysOn(match, () => TestPerils.Closed("weaver", changes: EatsOften), each => TestMatches.RunTicks(each, 25 * TickRate.TicksPerSecond));

        // Whoever takes its post doesn't have to feed it.
        int MeatWanted() => match.Stores!.LimitsOf(match.Stores.At(gate)!.InTray!)[TestPerils.Meat];
        Assert.True(MeatWanted() > 0);
        match.ChangeOwner(match.GetBuilding(gate), Orange);
        Assert.Equal(0, MeatWanted());
    }

    /// <summary>Its Side is warned, and no rival hears that nothing holds the post any more.</summary>
    [Fact]
    public void AHungryGuardianTurnsOnWhatItHeld()
    {
        Match match = Led(out UnitState weaver, EatsOften);
        EntityId hq = match.StartingHqOf(Cyan);
        TestColonies.Empty(match, hq);
        match.StageWeather(WeatherPhase.Calm, 60f);
        Assert.True(TestMatches.RunUntil(match, () => TestDeals.Seen(match, Cyan).Glades!.Guardians.Single().SecondsLeft != null, 60f), "It never went hungry.");
        Assert.Empty(TestDeals.Seen(match, Orange).Glades!.Guardians);
        List<TickEvent> events = [];
        Assert.True(TestMatches.RunUntil(match, () => TestDeals.Seen(match, Cyan).Glades!.Guardians.Count == 0, 1500f, events), "It never turned.");
        ForbiddenNews[] HeardBy(SideId side) => [.. Observer.FilterEvents(events.OfType<ForbiddenNews>(), null, match, Viewer.Of(side)).OfType<ForbiddenNews>()];
        Assert.Contains(HeardBy(Cyan), news => news.Kind == ForbiddenNewsKind.GuardianTurned);
        Assert.Empty(HeardBy(Orange));
        int before = match.GetBuilding(hq).Hp;
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(hq).Hp < before, 60f), "It never attacked the HQ.");
    }

    /// <summary>The watchman eats nothing: it takes power at its post, and what is there has to be enough.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(500, false)]
    public void AMachineLivesOnThePowerAtItsPost(int power, bool isEnough)
    {
        Match match = TestGlades.BeginWith(new DefinitionId("old_foundry"), faction: TestFactions.Clankers, changes: $"modes.long_combined.Glades.Catalogue.old_foundry.Choices.lead.Effects.0.Power={power}");
        match.StageTechnologies(Cyan, _tame);
        Keep(match);
        TestMatches.RunTicks(match, 3 * TickRate.TicksPerSecond);
        Assert.Equal(isEnough, TestDeals.Seen(match, Cyan).Glades!.Guardians.Single().SecondsLeft == null);
    }

    /// <summary>What guards the only Glade goes with Cyan, without its price.</summary>
    private static void Keep(Match match)
    {
        GladeState glade = match.Glades[0];
        KeepGuardian lead = match.ContentOf(glade).Find(new DefinitionId("lead"))!.Effects.OfType<KeepGuardian>().Single();
        ((IEventHost)match).KeepGuardian(new ContestResult([new ContestStanding(Cyan, 1, 1)]) { Glade = glade }, lead);
    }

    private static Match Led(out UnitState weaver, params string[] changes)
    {
        Match match = TestPerils.Opened("weaver", changes: changes);
        match.StageTechnologies(Cyan, _tame);
        match.StageGoods(match.StartingHqOf(Cyan), StoreRole.Depot, [new GoodAmount(TestPerils.Meat, 60)]);
        TestPerils.Begin(match, "lead", 1, TestPerils.Meat, 10);
        TestPerils.WaitForAnswer(match, "lead", 60f);
        weaver = TestPerils.TheOnly(match, "weaver");
        return match;
    }
}

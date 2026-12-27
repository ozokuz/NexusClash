using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What has to hold for every Glade as it is shipped (<see cref="ShippedGlades.Check"/>), with each answer that a Camp gives. Each kind of answer has a class of its own, as they take long and classes run side by side.</summary>
public sealed class ShippedGladesTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    public static TheoryData<string> Long() => ShippedGlades.IdsIn(TestColonies.Mode);

    /// <summary>A mode may leave a technology out, so nothing but this finds a name that no technology has.</summary>
    [Fact]
    public void WhatAGladeMakesCheaperCanBeLearned()
    {
        DefinitionId[] known = [.. ShippedDefinitions.Create().ModeOrDefault(TestColonies.Mode).Research!.Technologies.Select(technology => technology.Id)];
        Assert.All(ShippedGlades.Of(TestColonies.Mode).Catalogue.SelectMany(glade => glade.AllEffects).OfType<CheapenTechnology>().SelectMany(effect => effect.Technologies), each => Assert.Contains(each, known));
    }

    [Theory]
    [MemberData(nameof(Long))]
    public void EveryAnswerFromACampAddsUp(string id)
    {
        foreach (GladeChoiceRecord choice in ShippedGlades.Of(TestColonies.Mode).Get(new DefinitionId(id)).Choices.Where(choice => !choice.BeatsCreatures))
        {
            Match match = TestPerils.OpenedBy(choice.Faction, id, fogOfWar: true);
            if (choice.NeedsSecondLane)
            {
                TestGlades.CutIn(match, Orange, TestGlades.Workers(match, Orange, 3));
            }

            if (choice.Effects.Any(effect => effect is SettleCase))
            {
                match.StageHarm(Orange, Cyan, ShippedGoods.Wood, 5);
            }

            if (choice.Effects.Any(effect => effect is KeepGuardian))
            {
                match.StageTechnologies(Cyan, new DefinitionId("tame_guardians"));
            }

            if (choice.Effects.Any(effect => effect is EndDanger))
            {
                match.AddGlade(new Vector3(-24f, 0f, -20f), new("old_foundry"), TestGlades.Thicket, ring: 2);
                match.Glades[1].Open(match.Tick, Cyan);
                match.Glades[1].ClockEndsAt = match.Tick + (400 * TickRate.TicksPerSecond);
            }

            if (choice.Fighters > 0)
            {
                EntityId[] force = [.. Enumerable.Range(0, choice.Fighters).Select(i => match.SpawnUnit(Cyan, TestPerils.Guard, TestGlades.Edge(Cyan) + new Vector3(-1f, 0f, i - 2f)))];
                Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.ForceGlade(Cyan, force, TestGlades.Seen(match).Id, choice.Id)).Rejection);
            }
            else
            {
                EntityId camp = TestGlades.AddCamp(match, Cyan);
                Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, camp, choice.Id));
                foreach (GoodAmount price in TestPerils.Inside(match).Choices.Single(each => each.Id == choice.Id).Price)
                {
                    TestGlades.Bring(match, camp, price.Good, price.Amount);
                }

                TestMatches.Order(match, Cyan, MatchOrder.ForUnits(MatchOrderKind.Crew, Cyan, TestGlades.Workers(match, Cyan, choice.MostCrew > 0 ? choice.MostCrew : SimMath.Max(1, choice.Crew)), camp));
            }

            if (choice.StormSeconds > 0)
            {
                TestMatches.RunTicks(match, 10 * TickRate.TicksPerSecond);
                match.StageWeather(WeatherPhase.Storm);
            }

            Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].Answers.Count > 0 || match.Glades[0].HasClockRun, 400f), $"\"{choice.Id}\" was never answered.");
            Assert.Contains(TestPerils.Inside(match).Answers, answer => answer.Choice == choice.Id);
            ShippedGlades.Check(match, () => TestPerils.ClosedFor(choice.Faction, id, fogOfWar: true), choice.Id);
        }
    }
}

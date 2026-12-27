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

/// <summary>What has to hold for every Glade as it is shipped (<see cref="ShippedGlades.Check"/>), with each answer that a Survey party gives. Each kind of answer has a class of its own, as they take long and classes run side by side.</summary>
public sealed class ShippedGladeCartsTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    public static TheoryData<string> Short() => ShippedGlades.IdsIn(ShippedGlades.ShortEconomy);

    [Theory]
    [MemberData(nameof(Short))]
    public void EveryAnswerFromACartAddsUp(string id)
    {
        foreach (GladeChoiceRecord? choice in ShippedGlades.Of(ShippedGlades.ShortEconomy).Get(new DefinitionId(id)).Choices.Append<GladeChoiceRecord?>(null))
        {
            Match match = Called(id, choice?.Faction);
            EntityId glade = match.Glades[0].Id;
            TestMapEvents.RunTo(match, 61);
            if (choice != null)
            {
                if (choice.Effects.Any(effect => effect is SettleCase))
                {
                    match.StageHarm(Orange, Cyan, good: null, 5000);
                }

                GladePriceRecord load = choice.Price.Count > 0 ? choice.Price[0] : new GladePriceRecord(ShippedGoods.Wood, 1);
                TestMatches.SetGoods(match, Cyan, [new GoodAmount(load.Good, load.Amount)]);
                EntityId party = match.SpawnUnit(Cyan, TestMatches.Worker, new Vector3(-9f, 0f, 0f));
                Assert.Equal(OrderRejection.None, TestMatches.Order(match, Cyan, MatchOrder.SendSurvey(Cyan, party, glade, load.Good, load.Amount)).Rejection);
                Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].IsOpen, 120f));
                Assert.Equal(OrderRejection.None, TestGlades.Choose(match, Cyan, glade, choice.Id));
            }
            else
            {
                Assert.True(TestMatches.RunUntil(match, () => match.Glades[0].IsOver, 200f));
            }

            // Danger there is a cost for a while, and never a fight.
            Assert.All(match.Units.Where(unit => unit.Side != SideId.Neutral), unit => Assert.Equal(unit.MaxHp, unit.Hp));
            ShippedGlades.Check(match, () => Called(id, choice?.Faction), choice?.Id ?? new DefinitionId("nobody"));
            Assert.All(match.Units.Where(unit => unit.Side != SideId.Neutral), unit => Assert.Equal(unit.MaxHp, unit.Hp));
        }
    }

    private static Match Called(string id, DefinitionId? faction)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.ModeOrDefault(ShippedGlades.ShortEconomy);
        mode = mode with { Events = null, Glades = mode.Glades! with { Catalogue = [mode.Glades!.Get(new DefinitionId(id))] } };
        Match match = new(new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = ShippedGlades.ShortEconomy, MapSize = new Vector2(64f, 64f), FogOfWar = true, EventSeed = 5, Factions = faction is DefinitionId played ? [played, played] : [] }, shipped.With(modes: [mode]), TestMaps.FlatPathfinder(64, 64));
        match.AddGlade(new Vector3(2f, 0f, 0f), new DefinitionId(id), TestGlades.Thicket, cells: 10);
        return match;
    }
}

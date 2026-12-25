using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>The shipped Match mode with a Market on the Mineral Planet, whose Gas Vents are ground to build on and here a source of Gas too.</summary>
public sealed class MineralPlanetEconomyTests
{
    private static readonly DefinitionId _gas = new("gas");
    private static readonly DefinitionId _gasStation = new("gas_station");

    [Fact]
    public void AVentCanBeStakedForAFactoryOrItsGasGatheredAndSold()
    {
        Match match = CreateMatch();
        Assert.All(match.Definitions.Factions, faction =>
        {
            Assert.True(faction.CanPlace(_gasStation));
            Assert.False(faction.CanPlace(new DefinitionId("coal_station")));
            Assert.NotNull(faction.Upkeep);
        });

        DepositState vent = match.Deposits.First(deposit => deposit.Good == _gas);
        EntityId builder = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, vent.Position + new Vector3(3f, 0f, 0f));
        TestMatches.SetGoods(match, SideId.Cyan, []);
        Assert.Equal(OrderRejection.None, TestLand.Stake(match, builder, TestMatches.MetalFactory, vent.Position).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => match.Stakes.Count == 1, 10f));
        Assert.True(TestOrders.For(match, MatchOrderKind.PullStake, [builder], match.Stakes[0].Id).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.Stakes.Count == 0, 10f));

        Vector3 beside = Enumerable.Range(0, 16).Select(i => vent.Position + (5f * new Vector3((float)SimMath.Cos(i * 0.4f), 0f, (float)SimMath.Sin(i * 0.4f))))
            .First(at => match.CheckStake(SideId.Cyan, _gasStation, match.BuildGrid.Near(match.Definitions.GetBuilding(_gasStation), at)).IsValid);
        EntityId station = match.AddBuilding(SideId.Cyan, _gasStation, beside);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, beside + new Vector3(2.5f, 0f, 0f));
        Assert.Equal(OrderRejection.None, TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => TestMatches.GoodsOf(match, SideId.Cyan)[_gas] > 0, 60f));

        // It never runs out, however much is taken.
        Assert.Equal((DepositKind.Steady, vent.MaxYield), (vent.Kind, vent.RemainingYield));

        Credits before = TestLand.CreditsOf(match, SideId.Cyan);
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, _gas, TestMatches.GoodsOf(match, SideId.Cyan)[_gas]));
        Assert.True(TestLand.CreditsOf(match, SideId.Cyan) > before);

        // Whoever builds on the vent has it to itself.
        match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, vent.Position);
        Assert.False(match.IsGatherable(vent));
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(worker).Gathering is not { Phase: GatheringPhase.Gathering or GatheringPhase.MovingToDeposit }, 30f));
    }

    /// <summary>All shipped Factions' definitions, narrowed as the game does it, in a 1v1 of the Clankers and the Cinderhoard.</summary>
    private static Match CreateMatch()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.Modes.Single(each => each.Economy != null);
        EnvironmentRecord world = shipped.Environments.Single(each => each.RawResources.Any(raw => raw.Good == _gas)).PlayedIn(mode.Id);
        GeneratedMap map = TestMaps.Generate(world.Fit(TestMapSettings.Default), 4242, world.ApplyTo(TestMapRules.Shipped())).Map!;
        DefinitionId[] factions = [.. shipped.Factions.Select(faction => faction.Id)];
        MatchStartSettings settings = new(MatchFormat.OneVsOne, map.Seed)
        {
            Mode = mode.Id,
            Environment = world.Id,
            Map = map,
            FogOfWar = false,
            Factions = [TestFactions.Clankers, ShippedCinderhoard.Id],
        };
        return new Match(settings, shipped.ReachableBy(factions, world.RawResources.Select(raw => raw.Good), mode.Id), TestMaps.Pathfinder(map.Terrain));
    }
}

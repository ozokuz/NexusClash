using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Factions;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What each viewer sees of Madam Corvina's abilities, on the Host and over LAN.</summary>
public sealed class CorvinaViewTests
{
    private static readonly Viewer _cyan = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _orange = Viewer.Of(SideId.Orange);
    private static readonly FactoryRecipeRecord _recipe = ShippedDefinitions.Recipe(TestMatches.MetalFactory);

    /// <summary>The packet a Guest who is <paramref name="viewer"/> gets for the tick that had <paramref name="events"/>; it reads back as what it would see on the Host.</summary>
    private static byte[] Packet(Match match, Viewer viewer, IReadOnlyList<TickEvent> events)
    {
        MatchView view = Observer.Observe(match, viewer);
        IReadOnlyList<TickEvent> known = Observer.FilterEvents(events, null, view);
        Assert.Equal(known, Observer.FilterEvents(events, null, match, viewer));
        byte[] packet = MatchSnapshot.Encode(view, known);
        MatchSnapshot sent = MatchSnapshot.Decode(packet);
        Assert.Equal(view with { Fog = null }, sent.View);
        Assert.Equal(known, sent.Events);
        return packet;
    }

    private static MatchSnapshot Told(Match match, Viewer viewer, IReadOnlyList<TickEvent>? events = null) => MatchSnapshot.Decode(Packet(match, viewer, events ?? []));

    private static GoodAmounts? OrangeGoods(Match match, Viewer viewer) => Told(match, viewer).View.SideOf(SideId.Orange)!.Goods;

    /// <summary>
    /// Two matches that differ only by her cast: every packet the owner gets is the same byte for byte, up to the tick the batch is done.
    /// Its player looks right at her and the factory, so nothing hides behind the fog.
    /// </summary>
    [Fact]
    public void NothingTheOwnerIsSentGivesACounterfeitAwayBeforeTheBatchIsDone()
    {
        Match spoiled = Staged(out EntityId corvina, out EntityId factory);
        Match honest = Staged(out _, out _);
        spoiled.Submit(SideId.Cyan, MatchOrder.CastAbility(SideId.Cyan, corvina, AbilitySlot.Support, default, factory), default);

        int ticks = 0;
        while (true)
        {
            IReadOnlyList<TickEvent> events = spoiled.Step().Events;
            IReadOnlyList<TickEvent> honestEvents = honest.Step().Events;
            if (events.OfType<BatchSpoiled>().Any())
            {
                BatchSpoiled told = Assert.Single(Told(spoiled, _orange, events).Events.OfType<BatchSpoiled>());
                Assert.Equal((factory, _recipe.OutputGood), (told.Building, told.Good));
                Assert.Empty(Told(spoiled, _cyan, events).Events.OfType<BatchSpoiled>());
                Assert.Single(Told(spoiled, Viewer.Spectator, events).Events.OfType<BatchSpoiled>());
                break;
            }

            Assert.Equal(Packet(honest, _orange, honestEvents), Packet(spoiled, _orange, events));
            Assert.True(ShowsSpoiled(spoiled, _cyan));
            Assert.True(ShowsSpoiled(spoiled, Viewer.Spectator));
            if (ticks == 0)
            {
                Assert.Single(events.OfType<AbilityCast>());
                Assert.Single(Told(spoiled, _cyan, events).Events.OfType<AbilityCast>());
            }

            ticks++;
        }

        Assert.InRange(ticks, 5 * TickRate.TicksPerSecond, _recipe.CycleSeconds * TickRate.TicksPerSecond);
        Assert.False(ShowsSpoiled(spoiled, _cyan));

        bool ShowsSpoiled(Match match, Viewer viewer) =>
            Told(match, viewer).View.Buildings.Single(building => building.Id == factory).Conditions.HasFlag(BuildingConditionFlags.Spoiled);

        static Match Staged(out EntityId corvina, out EntityId factory)
        {
            Match match = BlackquillStage.OnFlatGround();
            corvina = BlackquillStage.Unit(match, ShippedHeroes.Corvina, 0f);
            factory = BlackquillStage.Building(match, TestMatches.MetalFactory, 6f, 0f, SideId.Orange);
            TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 100, ore: 100));
            BlackquillStage.Seconds(match, 1f);
            return match;
        }
    }

    [Fact]
    public void SheKnowsAStockpileOnlyWhileABuildingOfThatSideIsInHerOwnSight()
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id, fogOfWar: true);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 70, metal: 3));
        EntityId corvina = BlackquillStage.Unit(match, ShippedHeroes.Corvina, 0f);
        BlackquillStage.Building(match, TestMatches.Station, 20f, 0f, SideId.Orange);
        EntityId scout = BlackquillStage.Unit(match, ShippedBlackquill.Worker, 17f);
        BlackquillStage.Seconds(match, 0.2f);
        Assert.Contains(Told(match, _cyan).View.Buildings, building => building.Side == SideId.Orange);
        Assert.Null(OrangeGoods(match, _cyan)); // Someone else sees it.

        match.GetUnit(corvina).Position = new Vector3(12f, 0f, 0f);
        BlackquillStage.Seconds(match, 0.1f);
        Assert.Equal(TestMatches.GoodsOf(match, SideId.Orange), OrangeGoods(match, _cyan));
        Assert.Null(Told(match, _orange).View.SideOf(SideId.Cyan)!.Goods);

        TestHeroes.Kill(match, corvina);
        BlackquillStage.Seconds(match, 0.1f);
        Assert.True(match.GetUnit(scout).IsAlive);
        Assert.Null(OrangeGoods(match, _cyan));
    }

    [Fact]
    public void AGuestSeesByTheFlockWhatTheHostSaysAndTheEnemySeesTheFlockItself()
    {
        Match match = TestHeroes.Match(ShippedBlackquill.Id, fogOfWar: true);
        EntityId corvina = BlackquillStage.Unit(match, ShippedHeroes.Corvina, 0f);
        EntityId enemy = BlackquillStage.Unit(match, TestMatches.Worker, 15f, 0f, SideId.Orange);
        MatchStartSettings settings = match.Settings;
        ViewFog guest = new(settings.Format, SideId.Cyan, settings.MapSize, settings.Map?.Terrain, match.Definitions);
        BlackquillStage.Seconds(match, 0.1f);
        Assert.DoesNotContain(Told(match, _cyan).View.Units, unit => unit.Id == enemy);
        guest.Update(Told(match, _cyan).View);

        TestHeroes.MustCast(match, corvina, AbilitySlot.SecondCombat, new Vector3(11f, 0f, 0f));
        BlackquillStage.Seconds(match, 0.1f);

        MatchView mine = Told(match, _cyan).View;
        Assert.Contains(mine.Units, unit => unit.Id == enemy);
        Assert.Equal(Observer.Observe(match, _cyan).Fog!.Cells, guest.Update(mine).Cells);
        Assert.Single(Told(match, _orange).View.Areas);
    }
}

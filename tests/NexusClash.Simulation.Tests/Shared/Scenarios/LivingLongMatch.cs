using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>
/// A <see cref="LargeLongMatch"/> of four Capitals of the living with all that people bring: homes with an upgrade, meals from Granaries, two
/// Commons with three comforts, an Infirmary and people who get hurt, watched Watchtowers and a Weather Vane, Shelters for everybody, and a deal
/// with each neighbour. Where people carry their air it has Air Posts too. The bell rings a minute before the Storm.
/// </summary>
internal static class LivingLongMatch
{
    /// <summary>The Capitals without what people bring: the same Units, machines and Carts in a version that knows no people measure what these cost.</summary>
    public static readonly LargeLongMatchSize Size = new() { Faction = RunningColony.Elarans, Crews = 14 };

    private const float Reach = 70f;
    private const int Homes = 18;
    private const int DealCarts = 2;

    private static readonly DefinitionId _worker = new("human_worker");
    private static readonly DefinitionId _rations = new("rations");
    private static readonly DefinitionId _marketPost = new("market_post");
    private static readonly DefinitionId[] _comforts = [new("bread"), new("clothes"), new("brandy")];

    /// <summary>What haulers have to serve, so that it has the ground beside the first Depot before the rest fills it.</summary>
    private static readonly DefinitionId[] _served = [new("commons"), new("commons"), new("market_post")];

    /// <summary>What else stands in each Capital for its people, besides their homes; what the world has no use for is left out.</summary>
    private static readonly DefinitionId[] _forPeople =
    [
        .. ((string[])["granary", "granary", "infirmary", "shelter", "shelter", "shelter", "shelter", "watchtower", "watchtower", "weather_vane", "lightning_rod", "lightning_rod", "air_post", "air_post"])
            .Select(id => new DefinitionId(id)),
    ];

    public static ScenarioBuilder Declare(int seed, DefinitionId world, WeatherPhase phase = WeatherPhase.Calm, float secondsLeft = 0f)
    {
        ScenarioBuilder builder = LargeLongMatch.Declare(MatchFormat.FreeForAllFour, seed, Size with { Served = _served }, world);
        return builder.ForEachSide((b, side) => b.WithStep(match => AddPeople(match, side)))
            .WithStep(JoinNeighbours)
            .WithStep(match => match.StageWeather(phase, secondsLeft, number: 3))
            .WithDriver(() => new Elders());
    }

    private static void AddPeople(Match match, SideId side)
    {
        FactionRecord faction = match.FactionOf(side);
        EntityId[] served = [.. match.Buildings.Where(building => building.Side == side && _served.Contains(building.Definition)).Select(building => building.Id)];
        foreach (EntityId id in served.Concat(_forPeople.Where(faction.CanPlace).Select(building => ScenarioStaging.AddNearHq(match, side, building, finished: true, Reach))))
        {
            BuildingRecord record = match.Definitions.GetBuilding(match.GetBuilding(id).Definition);
            if (record.FoodRoom > 0)
            {
                match.StageGoods(id, StoreRole.Larder, [new GoodAmount(_rations, record.FoodRoom)]);
            }

            if (record.AirSupply is { } air)
            {
                match.StageGoods(id, StoreRole.InTray, [new GoodAmount(air.Good, 5)]);
            }

            foreach (DefinitionId comfort in record.ShelfRows > 0 ? _comforts : [])
            {
                match.Submit(side, MatchOrder.SetShelf(side, id, comfort, isOn: true));
            }

            if (record.Crew != null)
            {
                match.Submit(side, MatchOrder.ForUnits(MatchOrderKind.Crew, side, ScenarioStaging.SpawnNear(match, side, _worker, record.Places, match.GetBuilding(id).Position, 2.5f), id));
            }
        }

        DefinitionId home = match.Definitions.Buildings.First(building => building.Housing > 0 && !building.IsHq && faction.CanPlace(building.Id)).Id;
        for (int i = 0; i < Homes; i++)
        {
            EntityId id = ScenarioStaging.AddNearHq(match, side, home, finished: true, Reach);
            UpgradeKind upgrade = i % 3 == 0 ? UpgradeKind.UpperFloor : UpgradeKind.Stove;
            if (i < 2)
            {
                match.Submit(side, MatchOrder.UpgradeHome(side, id, upgrade));
            }
            else
            {
                match.GetBuilding(id).Works.Begin(upgrade, 0);
            }
        }

        for (int i = 0; i < DealCarts; i++)
        {
            match.AddCart(side, match.StartingHqOf(side));
        }

        ScenarioStaging.SpawnNearHq(match, side, _worker, DealCarts, loaded: false, side);

        // Every second somebody is due, as in the middle of a match; else the first meal is minutes away.
        foreach (UnitState unit in match.Units.Where(unit => unit.Side == side && unit.Gathering != null))
        {
            unit.TicksToMeal -= (int)(match.Mode.People!.MealSeconds * TickRate.TicksPerSecond / 2f);
        }
    }

    /// <summary>A road from each HQ to the Market Post of the next Side, for the Carts of their deals.</summary>
    private static void JoinNeighbours(Match match)
    {
        foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
        {
            EntityId post = match.Buildings.First(building => building.Side == NextTo(match, side) && building.Definition == _marketPost).Id;
            CartColony.Join(match, match.StartingHqOf(side), post);
        }
    }

    private static SideId NextTo(Match match, SideId side)
    {
        IReadOnlyList<SideId> sides = MatchFormats.Sides(match.Settings.Format);
        return sides[(sides.ToList().IndexOf(side) + 1) % sides.Count];
    }

    /// <summary>Whoever leads the Sides: the bell before the Storm, an offer to the neighbour whenever no deal is on, and a brawl that hurts two people of each Side every ten seconds. It remembers nothing.</summary>
    private sealed class Elders : IOrderSource
    {
        private const int BrawlTicks = 10 * TickRate.TicksPerSecond;
        private const int DealTicks = 5 * TickRate.TicksPerSecond;
        private const int Brawlers = 2;

        public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
        {
            if (phase != MatchOrderPhase.BetweenTicks || match.Tick < TickRate.TicksPerSecond)
            {
                return;
            }

            foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
            {
                if (match.Weather!.Phase == WeatherPhase.Omen && match.SecondsToStorm <= 60f && !match.IsBellOn(side))
                {
                    sink.Submit(side, MatchOrder.Bell(side, rings: true));
                }

                if (match.Tick % DealTicks == 0)
                {
                    Trade(match, side, sink);
                }

                if (match.Tick % BrawlTicks == 0)
                {
                    foreach (UnitState unit in match.Units.Where(unit => unit.Side == side && unit.Hurt == null && unit.Gathering != null && match.IsUnitIdle(unit.Id)).Take(Brawlers).ToArray())
                    {
                        match.StageHurt(unit.Id, unit.MaxHp / 3);
                    }
                }
            }
        }

        private static void Trade(Match match, SideId side, IOrderSink sink)
        {
            foreach (OfferCard card in match.Dealings!.Cards.Where(card => card.Terms.To == side).ToArray())
            {
                sink.Submit(side, MatchOrder.AnswerOffer(side, card.Id, isYes: true));
            }

            SideId other = NextTo(match, side);
            if (!match.Dealings.Deals.Any(deal => deal.Driver == side) && !match.Dealings.Cards.Any(card => card.From == side))
            {
                sink.Submit(side, MatchOrder.MakeOffer(side, new OfferTerms(other, [OfferItem.Of(new DefinitionId("stone"), 20)], [OfferItem.Of(_rations, 20)], Times: 5)));
            }
        }
    }
}

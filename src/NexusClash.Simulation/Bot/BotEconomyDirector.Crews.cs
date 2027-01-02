using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Crews the factories that stand still without one, where the Bot's Faction has them. Gathering comes
/// first: only a Worker its Station can spare goes in, and one comes out when a Station has nobody. Each
/// factory whose Good is short for fighters gets one Worker; more join, of those that could Retrain, only while
/// that Good is what holds up fighters. They leave once the Stockpile holds plenty. A Good no fighter takes is made
/// only for the Hero building, until that is paid for, or for the supply, until there is enough.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>Lets crews out that aren't needed and sends one Worker to each factory that needs its first. Runs after <see cref="TickWorkers"/>, which counts the gatherers.</summary>
    public void TickCrews(BotWorld w)
    {
        List<CrewedFactory> factories = CrewedFactories(w);
        ReleaseOneForAnEmptyStation(w, factories);
        GoodAmounts stockpile = w.Stockpile;
        foreach (CrewedFactory factory in factories)
        {
            int inside = w.Match.CountInside(factory.Building.Id);
            if (NeedsNoCrew(w, factory.Good, stockpile) || (w.Match.Stores != null && IsShortOfFood(w) && !CanRun(w, factory)))
            {
                if (inside > 0)
                {
                    w.ReleaseCrew(factory.Building, []);
                }

                continue;
            }

            bool isShort = IsShortForFighters(w.Roster, factory.Good, stockpile) || IsShortForHero(w, factory.Good, stockpile) || IsShortForSupply(factory.Good);
            if (inside > 1 && !HoldsUpFighters(w, factory.Good, factories))
            {
                w.ReleaseCrew(factory.Building, AllButOneInside(w, factory.Building));
            }
            else if (isShort && CrewOf(w, factory.Building) == 0 && CanRun(w, factory) && PickWorkerForCrew(w, factory) is UnitState worker)
            {
                SendToCrew(w, worker, factory.Building);
            }
        }
    }

    /// <summary>Sends a further Worker to each factory whose Good holds up fighters, when the economy can spare one.</summary>
    public void TickExtraCrews(BotWorld w, bool hasFullReserve)
    {
        if (HasEmptyStation(w))
        {
            return;
        }

        List<CrewedFactory> factories = CrewedFactories(w);
        foreach (CrewedFactory factory in factories)
        {
            int crew = CrewOf(w, factory.Building);
            if (crew == 0 || crew >= factory.Record.Places || !CanRun(w, factory) || !HoldsUpFighters(w, factory.Good, factories))
            {
                continue;
            }

            foreach (CrewMemberRecord member in factory.Crew.Members)
            {
                if (IsWorker(w.Match.Definitions.GetUnit(member.Unit))
                    && PickSpareWorker(w, member.Unit, factory.Building, DesiredWorkers(w, hasFullReserve)) is UnitState spare)
                {
                    SendToCrew(w, spare, factory.Building);
                    break;
                }
            }
        }
    }

    /// <summary>How many Workers the Bot keeps for crews, besides those at its Stations: everyone in one, and one for each factory whose Good isn't plenty.</summary>
    private int CountCrewWorkers(BotWorld w)
    {
        GoodAmounts stockpile = w.Stockpile;
        int count = 0;
        foreach (CrewedFactory factory in CrewedFactories(w))
        {
            count += SimMath.Max(CrewOf(w, factory.Building), NeedsNoCrew(w, factory.Good, stockpile) ? 0 : 1);
        }

        return count;
    }

    /// <summary>The Side's working factories that stand still without a crew and take one, in entity-id order.</summary>
    private static List<CrewedFactory> CrewedFactories(BotWorld w)
    {
        List<CrewedFactory> factories = [];
        foreach (BuildingState building in w.Buildings)
        {
            BuildingRecord record = w.Match.Definitions.GetBuilding(building.Definition);
            if (w.Match.CrewOf(building) is { EmptySpeed: <= 0f } crew && building is { IsOperational: true, IsClosedToUnits: false, AutomaticFactory: not null }
                && w.Match.ActiveRecipeOf(building) is FactoryRecipeRecord recipe)
            {
                factories.Add(new CrewedFactory(building, record, crew, recipe));
            }
        }

        return factories;
    }

    /// <summary>Lets one Worker out when a Station has nobody to gather for it and no other Station could spare anyone. Those who make a meal that is due stay.</summary>
    private void ReleaseOneForAnEmptyStation(BotWorld w, List<CrewedFactory> factories)
    {
        for (int i = 0; i < _stations.Count; i++)
        {
            if (!IsEmptyStation(w, i))
            {
                continue;
            }

            foreach (CrewedFactory factory in factories)
            {
                if (!IsMealDue(w, factory.Good) && w.Match.UnitsInsideOf(factory.Building.Id).Find(unit => Gathers(w, unit, i)) is UnitState gatherer)
                {
                    w.ReleaseCrew(factory.Building, [gatherer.Id]);
                    return;
                }
            }
        }
    }

    /// <summary>
    /// The Worker that can join the crew of <paramref name="factory"/> and is missed least: the nearest, a gatherer of a
    /// scarce Good counting as further off. Null while a Station has nobody or every Station needs the ones it has.
    /// </summary>
    private UnitState? PickWorkerForCrew(BotWorld w, CrewedFactory factory)
    {
        if (HasEmptyStation(w) && !IsMealDue(w, factory.Good))
        {
            return null;
        }

        GoodAmounts stockpile = w.Stockpile;
        UnitState? best = null;
        float bestScore = float.MaxValue;
        int outside = 0;
        foreach (UnitState unit in w.Units)
        {
            if (!unit.IsAlive || unit.Hurt != null || !IsWorker(w.Match.Definitions.GetUnit(unit.Definition)) || IsGoingInside(w, unit) || w.IsAbroad(unit.Id))
            {
                continue;
            }

            outside++;
            int station = w.Match.Stores != null && unit.Gathering is { Phase: GatheringPhase.Idle } ? -1 : StationIndexOf(w, unit);
            if (factory.Crew.MemberOf(unit.Definition) == null || (station >= 0 && _staff[station] <= 1 && (w.Match.Stores == null || _stations[station] != null))
                || IsGatheringPile(unit) || unit.Builder is { Phase: not BuilderPhase.Idle } || _placement.IsActiveStationScout(w, unit.Id))
            {
                continue;
            }

            float score = BotWorld.HorizontalDistance(unit.Position, factory.Building.Position)
                + (station >= 0 ? ScarcityPenalty(w.Roster.Plan, w.Roster.StationGoods[station], stockpile) : 0f);
            if (score < bestScore)
            {
                best = unit;
                bestScore = score;
            }
        }

        // Someone stays outside to build.
        return outside > 1 ? best : null;
    }

    private void SendToCrew(BotWorld w, UnitState worker, BuildingState building)
    {
        int station = StationIndexOf(w, worker);
        if (w.ForUnit(MatchOrderKind.Crew, worker.Id, building.Id).Applied && station >= 0)
        {
            _staff[station]--;
        }
    }

    /// <summary>True when there is little to eat and its people can eat <paramref name="good"/>, or what they eat is made of it: that crew waits for no Station.</summary>
    private bool IsMealDue(BotWorld w, DefinitionId good) =>
        IsShortOfFood(w) && (_foodChain.Contains(good) || IsMeal(w, good));

    private static bool IsMeal(BotWorld w, DefinitionId good) => w.Match.FactionOf(w.Side).NeedFor(NeedKind.Food) is NeedRecord need && need.Choices.Any(choice => choice.Good == good);

    /// <summary>True when a Station has nobody to gather for it.</summary>
    private bool HasEmptyStation(BotWorld w) => CountEmptyStations(w) > 0;

    private int CountEmptyStations(BotWorld w)
    {
        int empty = 0;
        for (int i = 0; i < _stations.Count; i++)
        {
            empty += IsEmptyStation(w, i) ? 1 : 0;
        }

        return empty;
    }

    /// <summary>True when nobody gathers for that Station. Where Goods lie in stores it can wait while there is as much of its Good as has to be.</summary>
    private bool IsEmptyStation(BotWorld w, int station) =>
        _stations[station] != null && _staff[station] == 0 && (w.Match.Stores == null || w.Stockpile[w.Roster.StationGoods[station]] < NeededOf(w, w.Roster.StationGoods[station]));

    /// <summary>The index of the Station Good <paramref name="worker"/> gathers for; -1 without a Station.</summary>
    private static int StationIndexOf(BotWorld w, UnitState worker) =>
        w.Building(worker.Gathering?.Station ?? EntityId.None) is BuildingState station ? w.Roster.StationIndexOf(w.StationGoodOf(station)) : -1;

    private static List<EntityId> AllButOneInside(BotWorld w, BuildingState building) =>
        [.. w.Match.UnitsInsideOf(building.Id).Skip(1).Select(unit => unit.Id)];

    /// <summary>How many Units are in the crew of <paramref name="building"/> or on their way to it.</summary>
    private static int CrewOf(BotWorld w, BuildingState building) => w.Match.CountInside(building.Id) + w.Match.CountGoingToCrew(building.Id);

    /// <summary>True when a crew would find work: a cycle runs, or the Stockpile can pay for the next.</summary>
    private static bool CanRun(BotWorld w, CrewedFactory factory) =>
        factory.Building.AutomaticFactory is { IsProducing: true } || w.CanAfford(factory.Recipe.Inputs);

    private bool NeedsNoCrew(BotWorld w, DefinitionId good, GoodAmounts stockpile) =>
        HasPlenty(w.Roster, good, stockpile) && !IsShortForHero(w, good, stockpile) && !IsShortForSupply(good);

    /// <summary>True when the Side has no Hero building and lacks <paramref name="good"/>, which no fighter takes, to pay for one.</summary>
    private static bool IsShortForHero(BotWorld w, DefinitionId good, GoodAmounts stockpile) =>
        w.Roster.HeroHome is BuildingRecord home && stockpile[good] < home.Cost[good] && NeededForFighters(w.Roster, good) == 0 && !w.HasHeroBuilding() && w.MayPlace(home.Id);

    /// <summary>True when the Stockpile holds so much of <paramref name="good"/> that its crews can go: the plan's number of times what is short for fighters.</summary>
    private static bool HasPlenty(BotRoster roster, DefinitionId good, GoodAmounts stockpile) =>
        roster.Plan.CrewReleaseStock > 0 && stockpile[good] >= NeededForFighters(roster, good) * roster.Plan.CrewReleaseStock;

    /// <summary>
    /// True when <paramref name="good"/> is what the Side waits for to get its next fighter, alone or with other Goods that
    /// <paramref name="factories"/> make, or what one of its fighters waits for to fill its Magazine.
    /// </summary>
    private static bool HoldsUpFighters(BotWorld w, DefinitionId good, List<CrewedFactory> factories)
    {
        GoodAmounts stockpile = w.Stockpile;
        foreach (UnitState unit in w.Units)
        {
            if (unit.IsAlive && unit.Weapon is { Order: CombatOrder.WaitingForAmmo } && w.MagazineGoodOf(unit) == good && stockpile[good] == 0)
            {
                return true;
            }
        }

        foreach (BuildingState building in w.Buildings)
        {
            if (!building.IsOperational)
            {
                continue;
            }

            BuildingRecord record = w.Match.Definitions.GetBuilding(building.Definition);
            foreach (RetrainRecord change in record.Retrains)
            {
                if (BotRoster.IsFighter(w.Match.Definitions.GetUnit(change.To)) && IsMissing(good, change.Cost, stockpile, factories))
                {
                    return true;
                }
            }

            foreach (DefinitionId id in record.Produces)
            {
                UnitRecord unit = w.Match.Definitions.GetUnit(id);
                if (BotRoster.IsFighter(unit) && IsMissing(good, unit.BuildCost, stockpile, factories))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>True when the Stockpile lacks <paramref name="good"/> for <paramref name="cost"/>, and besides it nothing that <paramref name="factories"/> don't make.</summary>
    private static bool IsMissing(DefinitionId good, GoodAmounts cost, GoodAmounts stockpile, List<CrewedFactory> factories)
    {
        bool isMissing = false;
        foreach (GoodAmount amount in cost)
        {
            if (stockpile[amount.Good] < amount.Amount)
            {
                if (amount.Good != good && !factories.Exists(factory => factory.Good == amount.Good))
                {
                    return false;
                }

                isMissing |= amount.Good == good;
            }
        }

        return isMissing;
    }

    /// <summary>A factory that stands still without a crew, with what it makes.</summary>
    private sealed record CrewedFactory(BuildingState Building, BuildingRecord Record, CrewRecord Crew, FactoryRecipeRecord Recipe)
    {
        public DefinitionId Good => Recipe.MainGood;
    }
}

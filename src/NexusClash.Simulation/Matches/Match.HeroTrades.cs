using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What Heroes do for a Side in a Match mode without combat: what it pays less for while they are out, and what their casts do to its
/// buildings, its contract and its rivals' sales. None of it makes Goods or Credits: what one Side gets, another pays, or it had them before.
/// </summary>
public sealed partial class Match
{
    private HeroRulesRecord? HeroRules => Mode.Economy?.Heroes;

    /// <summary>What the Hero of <paramref name="side"/> leaves of <paramref name="cost"/>, in thousandths; cards may lower it further (<see cref="CostPerMilleOf"/>).</summary>
    private int HeroCostPerMilleOf(SideId side, LoweredCost cost, BuildingState? building) =>
        Mode.IsCombatOff && HeroInPlay(side) is UnitState hero && HeroRecordOf(hero).EffectOf<LowerCost>() is LowerCost lower && lower.Cost == cost
        && (lower.Radius <= 0f || (building != null && DistanceToEdge(building, hero.Position) <= lower.Radius))
            ? lower.PerMille
            : 1000;

    /// <summary><paramref name="perMille"/> thousandths of <paramref name="cost"/>, rounded down to whole hundredths.</summary>
    private static Credits Lowered(Credits cost, int perMille) => new(cost.Hundredths * perMille / 1000);

    /// <summary>Has a <paramref name="building"/> that is being made Bigger or changes its recipe open <paramref name="seconds"/> sooner.</summary>
    private static OrderRejection OpenSooner(BuildingState building, float seconds)
    {
        if (!building.IsOperational)
        {
            return OrderRejection.NothingToAffect;
        }

        if (building.Works.IsClosed)
        {
            building.Works.HurryUp(seconds);
            return OrderRejection.None;
        }

        if (building.AutomaticFactory is not { IsSwitching: true } factory)
        {
            return OrderRejection.NothingToAffect;
        }

        factory.AdvanceSwitch(seconds);
        return OrderRejection.None;
    }

    /// <summary>Removes a finished <paramref name="building"/> at once with all it cost back; a Hero building stays, as its Hero came for that price.</summary>
    private OrderRejection ReturnAllOf(BuildingState building)
    {
        if (!building.IsOperational || building.Works.IsClosed || Definitions.GetBuilding(building.Definition).HeroHome != null)
        {
            return OrderRejection.NothingToAffect;
        }

        building.StopCrank();
        Evacuate(building);
        Refund(building, 1f);
        Remove(building);
        return OrderRejection.None;
    }

    private OrderRejection PostponeContractOf(SideId side, float seconds)
    {
        int index = _contracts.FindIndex(contract => contract.Side == side);
        if (index < 0)
        {
            return OrderRejection.NothingToAffect;
        }

        _contracts[index] = _contracts[index] with { DueAt = _contracts[index].DueAt + (long)(seconds * TickRate.TicksPerSecond) };
        return OrderRejection.None;
    }

    /// <summary>Has every rival of <paramref name="side"/> pay it <paramref name="perMille"/> thousandths of its sales since the last settlement. Everyone reads how much that was.</summary>
    private OrderRejection TaxSalesFor(SideId side, int perMille)
    {
        if (BooksOf(side) is not SideBooks purse)
        {
            return OrderRejection.NothingToAffect;
        }

        Credits taken = default;
        foreach (SideBooks books in _books)
        {
            if (!AreAllies(books.Side, side) && !IsOutOfPlay(books.Side))
            {
                Credits tax = Lowered(books.Sales, perMille);
                books.Owe(tax);
                taken += tax;
            }
        }

        if (taken <= default(Credits))
        {
            return OrderRejection.NothingToAffect;
        }

        purse.Receive(taken);
        _ticker!.Add(new SalesTaxed(_tick, purse.Side, taken));
        return OrderRejection.None;
    }

    /// <summary>
    /// Whether <paramref name="side"/> may have <paramref name="deposit"/> flown home where that costs others something: not one that gives without
    /// end, nor one a rival uses, with a building or a stake over it or a Station beside it that the Side knows of, unless the Side has a Station there too.
    /// </summary>
    private bool MayFetchFairly(SideId side, DepositState deposit)
    {
        if (deposit.Kind == DepositKind.Steady)
        {
            return false;
        }

        System.Numerics.Vector2 half = Settings.DepositFootprint * 0.5f;
        if (_stakes.Exists(stake => !AreAllies(stake.Side, side) && PlacementPreview.FootprintsOverlap(deposit.Position, half.X, half.Y, stake.Position, stake.Footprint)))
        {
            return false;
        }

        bool isRivals = false;
        foreach (BuildingState building in _buildings)
        {
            if (!building.IsAlive || building.Side == SideId.Neutral || !IsAt(building, deposit, half) || !Fog.HasDiscovered(side, building.Id))
            {
                continue;
            }

            if (AreAllies(building.Side, side))
            {
                return true;
            }

            isRivals = true;
        }

        return !isRivals;
    }

    /// <summary>True for a building over <paramref name="deposit"/>, and for a Station that gathers its Good and has it in reach.</summary>
    private bool IsAt(BuildingState building, DepositState deposit, System.Numerics.Vector2 half) =>
        (building.IsSolid && PlacementPreview.FootprintsOverlap(deposit.Position, half.X, half.Y, building.Position, building.Footprint))
        || (Definitions.GetBuilding(building.Definition).GathersAt(deposit.Good)
            && Movement.UnitMover.FlatDistance(building.Position, deposit.Position) <= Definitions.Rules.ResourceStationDepositRange);

    /// <summary>What each piece costs that is flown home from <paramref name="deposit"/>: its Freight, as if a building stood there.</summary>
    private Credits FreightFrom(SideId side, DepositState deposit) =>
        Mode.Logistics == LogisticsKind.FreightedStockpile && Mode.Economy?.Freight is FreightRecord freight
            ? Lowered(freight.CostOf(WaysOf(side).From(FootprintOf(deposit))), CostPerMilleOf(side, LoweredCost.Freight))
            : default;

    /// <summary>The most a Trader takes from or gives to <paramref name="runner"/> at once: a bill for each Worker it counts as, or a Hero's full load when it carries more.</summary>
    private int BillOf(UnitState runner, TradersRecord rules)
    {
        int bill = rules.GoodsPerBill * RaceWeightOf(runner);
        return runner.Hero != null && HeroRecordOf(runner).EffectOf<PassiveHauling>() is PassiveHauling hauling ? SimMath.Max(bill, hauling.Capacity) : bill;
    }

    /// <summary>True when <paramref name="side"/> knows where <paramref name="unit"/> is: it sees it, or it is a Hero where everyone knows that of them, or somebody a Map event sent out.</summary>
    internal bool KnowsWhere(SideId side, UnitState unit) => Fog.IsVisibleTo(side, unit.Id) || (unit.Hero != null && (HeroRules?.AreSeenByAll == true || unit.Ring == RingKind.Arena)) || (_eventWalkers.Count > 0 && unit.Side == SideId.Neutral && _eventWalkers.Contains(unit.Id))
        || (_long is { LeftWalkers.Count: > 0 } && unit.Side == SideId.Neutral && _long.LeftWalkers.Contains(unit.Id))
        || (_herd.Count > 0 && _herd.Exists(animal => animal.Unit == unit.Id));
}

using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Trays, Depots and bills in a Match mode with <see cref="LogisticsKind.LocalStores"/>: which stores each building has and how much fits in
/// them, what a Construction site was brought, and the count that shows no Goods appear or vanish. In any other mode none of this does anything.
/// </summary>
public sealed partial class Match
{
    /// <summary>Where every Good of the match lies; null in a mode with a Stockpile.</summary>
    internal LocalStores? Stores => _stores;

    /// <summary>True when a Construction site costs nothing when it is placed and is built from what is brought to it.</summary>
    internal bool HasSiteBills => _stores != null;

    /// <summary>Puts new Goods into one store of <paramref name="building"/>, however full it is: how a test or a screenshot stages a colony.</summary>
    public void StageGoods(EntityId building, StoreRole role, GoodAmounts goods)
    {
        if (_stores?.At(building) is not BuildingStores at || at[role] is not GoodsStore store)
        {
            throw new System.ArgumentException($"{building} has no {role}.", nameof(role));
        }

        foreach (GoodAmount amount in goods)
        {
            _stores.Stage(at, store, amount.Good, amount.Amount);
        }
    }

    /// <summary>How much more of <paramref name="good"/> haulers, Carts and gatherers may bring to <paramref name="depot"/> (<see cref="LocalStores.RoomsToBring"/>).</summary>
    internal int RoomToBring(EntityId depot, DefinitionId good, bool gathered = false) => _stores?.RoomToBring(depot, good, CartLines, gathered) ?? 0;

    /// <summary>How much more of <paramref name="good"/> the haulers of <paramref name="circle"/> bring to its Depot (<see cref="LocalStores.RoomsForHaulers"/>).</summary>
    internal int RoomForHaulers(LocalStores.Circle circle, DefinitionId good) => _stores is LocalStores stores ? stores.RoomsForHaulers(circle, FrontNeedsOf(circle.Depot), CartLines)[stores.IndexOf(good)] : 0;

    private IReadOnlyList<Carts.CartLine> CartLines => _fleet == null ? [] : _offers is { Deals.Count: > 0 } ? [.. _fleet.Lines, .. DealsAsLines()] : _fleet.Lines;

    /// <summary>What <paramref name="side"/> starts with: its Faction's own opening Goods and those of the Match mode, which are what buildings cost in its world.</summary>
    private GoodAmounts OpeningGoodsOf(FactionRecord faction)
    {
        float multiplier = Settings.StartingResourcesMultiplier;
        return [.. CostSwap.In([.. faction.OpeningGoodsAt(multiplier), .. Mode.OpeningGoods.Scaled(multiplier)], Environment.CostSwaps), .. OpeningFoodOf(faction).Scaled(multiplier)];
    }

    /// <summary>Gives a new or just finished <paramref name="building"/> the stores it has from now on.</summary>
    private void OpenStores(BuildingState building)
    {
        if (_stores is not LocalStores stores || building.Side == SideId.Neutral)
        {
            return;
        }

        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        if (building.IsUnderConstruction)
        {
            GoodsStore site = stores.NewStore(StoreRole.Site);
            stores.SetLimits(site, BillOf(building));
            stores.Open(building.Id, building.Side, building.Position).Site = site;
            return;
        }

        if (record.IsCartYard)
        {
            _fleet?.OpenYard(building.Id);
        }

        LocalStoresRecord rules = stores.Rules;
        int depotRoom = record.IsHq ? rules.HqRoom : record.DepotRoom;
        bool hasInTray = depotRoom <= 0 && (record.IsAutomaticFactory || record.IsProductionBuilding || (record.WeaponGood != null && record.Magazine <= 0) || (record.IsCartYard && _fleet != null) || CommonsOf(building) != null || IsStudyBuilding(building) || (record.Archive != null && HasPapers) || KeepsCare(building) || (record.AirSupply != null && Environment.Air != null) || (record.Hearth != null && Environment.Warmth != null) || !RemediesKeptAt(building).IsEmpty || ServesPosts(record) || IsCamp(record.Id));
        bool isMarketPost = record.IsMarketPost && _offers != null;
        bool hasOutTray = depotRoom <= 0 && (record.IsAutomaticFactory || (IsStudyBuilding(building) && HasPapers) || (record.Expedition != null && Mode.Research?.Samples != null) || record.StationGood != null || isMarketPost || record.KnowHow?.Catcher?.Good != null || record.KnowHow?.Crop != null || IsCamp(record.Id));
        if (depotRoom <= 0 && record.HeapRoom <= 0 && record.FoodRoom <= 0 && record.Shelf == null && !hasInTray && !hasOutTray)
        {
            return;
        }

        BuildingStores at = stores.Open(building.Id, building.Side, building.Position);
        if (record.HeapRoom > 0)
        {
            at.Heap = stores.NewStore(StoreRole.Heap);
            at.Heap.Room = record.HeapRoom;
            stores.LimitWaste(at.Heap, record.HeapRoom);
        }

        if (record.FoodRoom > 0)
        {
            at.Larder = stores.NewStore(StoreRole.Larder);
            at.Larder.Room = record.FoodRoom;
            stores.LimitFood(at.Larder, building.Side);
        }

        at.OnShelf = record.Shelf != null ? stores.NewStore(StoreRole.Shelf) : null;
        at.Counter = isMarketPost ? stores.NewStore(StoreRole.Counter) : null;
        at.Guests = isMarketPost ? stores.NewStore(StoreRole.Guests) : null;
        at.IsStation = record.StationGood != null;
        at.InTray = hasInTray ? stores.NewStore(StoreRole.InTray) : null;
        at.OutTray = hasOutTray ? stores.NewStore(StoreRole.OutTray) : null;
        if (depotRoom > 0)
        {
            at.Depot = stores.NewStore(StoreRole.Depot);
            at.Depot.Room = depotRoom;
            stores.LimitWaste(at.Depot, (int)(depotRoom * rules.WasteShare));
            at.IsFront = record.IsFrontDepot && Mode.Supply != null;
            at.Haulers = record.IsHq ? rules.HqHaulers : record.Sharing != null ? 0 : rules.DepotHaulers;
        }

        SizeTrays(building);
    }

    /// <summary>A Construction site finished: what was brought is built in, and it gets the stores of a finished building.</summary>
    private void FinishStores(BuildingState building)
    {
        if (_stores is LocalStores stores)
        {
            stores.Note(GoodsFlow.Used, stores.Close(building.Id));
            OpenStores(building);
            NoteHqStands(building);
            HouseGuest(building);
            FinishLinkEnd(building);
            if (stores.At(building.Id)?.InTray == null)
            {
                DropFirstCall(building);
            }
        }
    }

    /// <summary><paramref name="building"/> leaves the match, and with it what was begun there; its Goods lie where it stood: all of them when it was taken down, a part when it was destroyed, and none of the waste that burns. Those of a site that is called off were paid for, and come back as its refund says.</summary>
    private void CloseStores(BuildingState building)
    {
        if (_stores is not LocalStores stores)
        {
            return;
        }

        LeaveStudies(building, isTaken: false);
        LeaveKnowHow(building);
        DropFirstCall(building);
        TakeCartsFrom(building.Id);
        ForgetGuestGoodsAt(building.Id);
        GoodAmounts held = stores.Close(building.Id);
        if (building.IsUnderConstruction && !building.IsDestroyed)
        {
            stores.Note(GoodsFlow.Used, held);
            return;
        }

        if (building.IsDestroyed && Mode.Workshops?.BurningWaste is DefinitionId fuel && held[fuel] > 0)
        {
            // It goes up in flames, all of it.
            stores.Note(GoodsFlow.LostWithBuilding, [new GoodAmount(fuel, held[fuel])]);
            held = [.. held.Where(amount => amount.Good != fuel)];
        }

        Spill(held, building.Position, building.IsDestroyed ? Definitions.GetBuilding(building.Definition).Sharing?.CrateShare ?? stores.Rules.CrateShare : 1f, GoodsFlow.LostWithBuilding);
    }

    /// <summary>Works out how much fits in the trays of <paramref name="building"/> now. Called whenever its recipe, its queue or its size changes.</summary>
    private void SizeTrays(BuildingState building)
    {
        if (_stores is not LocalStores stores || stores.At(building.Id) is not BuildingStores at)
        {
            return;
        }

        int batches = stores.Rules.BatchesOf(at.Size);
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        FactoryRecipeRecord? recipe = ActiveRecipeOf(building);
        if (at.InTray is GoodsStore inTray)
        {
            List<GoodAmount> limits = [.. (recipe?.Inputs ?? []).Times(batches * TimesOf(building)), .. ToolsKeptAt(building), .. MendingNeedsOf(building), .. RemediesKeptAt(building)];
            if (record.WeaponGood is DefinitionId shot)
            {
                limits.Add(new GoodAmount(shot, stores.Rules.TurretBatch * batches));
            }

            for (int i = 0; building.ProductionBuilding is ProductionBuildingState queue && i < SimMath.Min(batches, queue.Waiting.Count); i++)
            {
                limits.AddRange(Definitions.GetUnit(queue.Waiting[i]).BuildCost);
            }

            limits.AddRange(CartYardNeeds(building.Id, batches));
            limits.AddRange(ShelfNeedsOf(building, batches));
            limits.AddRange(CareKeptAt(building, batches));
            limits.AddRange(CampNeedsOf(building));
            limits.AddRange(GoodsToLearnFrom(building));
            limits.AddRange(PostNeedsOf(building));
            limits.AddRange(GuardianMealsAt(building));
            if (record.AirSupply is AirSupplyRecord air && Environment.Air != null)
            {
                limits.Add(new GoodAmount(air.Good, air.Batch * batches));
            }

            if (record.Hearth is HearthRecord hearth && Environment.Warmth != null)
            {
                limits.Add(new GoodAmount(hearth.Good, hearth.Batch * batches));
            }

            stores.SetLimits(inTray, [.. limits]);
        }

        if (at.OutTray is GoodsStore outTray)
        {
            List<GoodAmount> limits = [.. OutputsOf(building, recipe).Times(batches)];
            if (record.StationGood is DefinitionId gathered)
            {
                limits.Add(new GoodAmount(gathered, stores.Rules.StationBatch * batches));
            }

            if (record.KnowHow?.Catcher is { Good: DefinitionId caught } catcher)
            {
                limits.Add(new GoodAmount(caught, catcher.Room * batches));
            }

            if (record.KnowHow?.Crop is CropRecord crop)
            {
                limits.Add(new GoodAmount(crop.Good, crop.Yield));
            }

            stores.SetLimits(outTray, [.. limits]);
        }
    }

    /// <summary>False when the Out-tray of <paramref name="building"/> has no room for everything a batch of <paramref name="recipe"/> makes.</summary>
    private bool HasRoomForBatch(BuildingState building, FactoryRecipeRecord recipe)
    {
        if (_stores?.At(building.Id)?.OutTray is not GoodsStore tray)
        {
            return true;
        }

        foreach (GoodAmount output in OutputsOf(building, recipe))
        {
            if (tray.RoomFor(_stores.IndexOf(output.Good)) < output.Amount)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// True when what was brought to <paramref name="site"/> lets it go on for this tick: work gets as far as the share of its bill that is
    /// there, and it only finishes with all of it.
    /// </summary>
    internal bool HasGoodsToBuild(BuildingState site)
    {
        if (_stores?.At(site.Id)?.Site is not GoodsStore brought)
        {
            return true;
        }

        int due = BillOf(site).Total;
        int held = brought.TotalHeld();
        float step = TickRate.TickSeconds * PaceOfBuilders(site) * Definitions.Rules.ConstructionMaxSpeedMultiplier;
        return held >= due || (site.ConstructionElapsed + step) * due < held * site.ConstructionDuration;
    }

    /// <summary>What was paid for <paramref name="building"/> so far, which a refund counts from.</summary>
    private GoodAmounts PaidFor(BuildingState building) =>
        _stores?.At(building.Id)?.Site is GoodsStore brought ? _stores.HeldIn(brought) : BillOf(building);

    private OrderOutcome SubmitSetTraySize(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None && building != null)
        {
            BuildingStores? at = _stores?.At(building.Id);
            if (at is not ({ InTray: not null } or { OutTray: not null }))
            {
                rejection = OrderRejection.HasNoTrays;
            }
            else if (!System.Enum.IsDefined((TraySize)order.Value))
            {
                rejection = OrderRejection.InvalidOrder;
            }
            else if (at.Size == (TraySize)order.Value)
            {
                rejection = OrderRejection.AlreadySet;
            }
            else
            {
                at.Size = (TraySize)order.Value;
                SizeTrays(building);
            }
        }

        return rejection == OrderRejection.None
            ? new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1)
            : OrderOutcome.Refuse(tag, order.Kind, rejection);
    }

    /// <summary><paramref name="amount"/> of <paramref name="good"/> came out of a Deposit into somebody's hands.</summary>
    private void NoteGathered(DefinitionId good, int amount) => _stores?.Note(GoodsFlow.Gathered, [new GoodAmount(good, amount)]);

    /// <summary><paramref name="unit"/> died: what it carried falls to the ground.</summary>
    private void DropCargoOf(UnitState unit)
    {
        if (_stores == null)
        {
            return;
        }

        Spill(CargoOf(unit), unit.Position);
        if (unit.Gathering is GatheringState hands)
        {
            hands.CargoAmount = 0;
        }

        unit.Stolen = null;
        if (unit.Pack is PackState pack)
        {
            (pack.Meals, pack.OtherMeals) = (0, 0);
        }
    }

    private GoodAmounts CargoOf(UnitState unit)
    {
        List<GoodAmount> cargo = [];
        if (unit.Gathering is { HasCargo: true, CargoType: DefinitionId good } hands)
        {
            cargo.Add(new GoodAmount(good, hands.CargoAmount));
        }

        // What waits for it while it has another job for a while.
        if (unit.Muster is { CargoAmount: > 0, CargoType: DefinitionId kept } muster)
        {
            cargo.Add(new GoodAmount(kept, muster.CargoAmount));
        }

        if (unit.Stolen is StolenGoods stolen)
        {
            cargo.Add(new GoodAmount(stolen.Good, stolen.Amount));
        }

        cargo.AddRange(MealsOf(unit).Where(meals => meals.Amount > 0));

        return [.. cargo];
    }

    /// <summary>
    /// The conservation check: what is wrong with the Goods of the match, or null when every one is accounted for. It counts what lies in
    /// stores, in hands, on Carts and on the ground against the ledger, and what stores have reserved against the Hauls under way. Whatever else comes to
    /// hold Goods between two stores has to be counted here too. Tests ask it after every tick.
    /// </summary>
    internal string? FindGoodsError()
    {
        if (_stores is not LocalStores stores)
        {
            return null;
        }

        int count = stores.Goods.Count;
        long[] found = new long[count];
        int[] leaving = new int[count];
        int[] coming = new int[count];
        foreach (BuildingStores at in stores.Buildings)
        {
            foreach (GoodsStore store in at.All)
            {
                for (int good = 0; good < count; good++)
                {
                    found[good] += store.Held(good);
                    leaving[good] += store.Leaving(good);
                    coming[good] += store.Coming(good);
                    if (store.Held(good) < 0 || store.Usable(good) < 0 || store.Leaving(good) < 0 || store.Coming(good) < 0)
                    {
                        return $"The {store.Role} of {at.Building} holds {store.Held(good)} {stores.Goods[good]}, {store.Leaving(good)} to be fetched and {store.Coming(good)} on the way.";
                    }
                }
            }
        }

        foreach (UnitState unit in EveryUnit())
        {
            foreach (GoodAmount carried in CargoOf(unit))
            {
                found[stores.IndexOf(carried.Good)] += carried.Amount;
            }
        }

        foreach (Carts.CartState cart in _fleet?.Carts ?? [])
        {
            if (cart.Load is GoodAmount load)
            {
                found[stores.IndexOf(load.Good)] += load.Amount;
            }
        }

        foreach (GoodAmount carried in GoodsInHand())
        {
            found[stores.IndexOf(carried.Good)] += carried.Amount;
        }

        foreach (Links.GoodsLink link in _links)
        {
            if (link.Load is GoodAmount load)
            {
                found[stores.IndexOf(load.Good)] += load.Amount;
            }
        }

        foreach (GroundPile pile in _piles)
        {
            found[stores.IndexOf(pile.Good)] += pile.Amount;
        }

        foreach (Haul haul in stores.Hauls)
        {
            coming[stores.IndexOf(haul.Good)] -= haul.Amount;
            leaving[stores.IndexOf(haul.Good)] -= haul.IsPickedUp || haul.IsFromGround ? 0 : haul.Amount;
        }

        for (int good = 0; good < count; good++)
        {
            if (found[good] != stores.Ledger.Expected(good))
            {
                return $"There are {found[good]} {stores.Goods[good]} where {stores.Ledger.Expected(good)} should be.";
            }

            if (coming[good] != 0 || leaving[good] != 0)
            {
                return $"{leaving[good]} {stores.Goods[good]} to be fetched and room for {coming[good]} belong to no Haul.";
            }
        }

        return null;
    }
}

using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Buildings that change hands. A Side offers a finished building that needs a Claim at a price everybody sees, and whoever pays gets
/// the building and its Claim at once. Between rivals it costs at most what it counts for in a Worth (<see cref="MostForBuilding"/>): a Side that pays a rival more
/// lifts that rival's Worth, and earns more than it paid when it holds Shares of it. <see cref="ChangeOwner"/> is the one way a building gets another Side, for a sale or for anything else.
/// </summary>
public sealed partial class Match
{
    private readonly List<BuildingOffer> _forSale = new();

    /// <summary>The buildings for sale, in entity-id order.</summary>
    public IReadOnlyList<BuildingOffer> ForSale => _forSale;

    /// <summary>What building <paramref name="id"/> is offered for; null when it isn't for sale.</summary>
    public BuildingOffer? OfferOf(EntityId id)
    {
        int index = _forSale.FindIndex(offer => offer.Building == id);
        return index < 0 ? null : _forSale[index];
    }

    /// <summary>Offers a building at the price in <see cref="MatchOrder.Value"/>, changes its price, or takes it off sale with a price of 0.</summary>
    private OrderOutcome SubmitOfferBuilding(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = ValidateOwnBuilding(issuer, order.Target, out BuildingState? building);
        if (rejection == OrderRejection.None)
        {
            rejection = _land.Length == 0 || order.Value < 0 ? OrderRejection.InvalidOrder
                : order.Value == (OfferOf(order.Target)?.Price ?? 0) ? OrderRejection.AlreadySet
                : order.Value > 0 && !UsesClaim(building!) ? OrderRejection.CannotBeSold
                : order.Value > 0 && !building!.IsOperational ? OrderRejection.NotOperational
                : PartnersOf(OwnerOf(issuer)).Count == 0 && Credits.Of(order.Value) > MostForBuilding(building!) ? OrderRejection.PriceTooHigh
                : OrderRejection.None;
        }

        if (rejection != OrderRejection.None)
        {
            return OrderOutcome.Refuse(tag, order.Kind, rejection);
        }

        WithdrawOffer(order.Target);
        if (order.Value > 0)
        {
            _forSale.Add(new BuildingOffer(order.Target, order.Value));
            _forSale.Sort((a, b) => a.Building.CompareTo(b.Building));
        }

        return new OrderOutcome(tag, order.Kind, OrderRejection.None, Accepted: 1);
    }

    /// <summary>
    /// Buys a building at the price in <see cref="MatchOrder.Value"/>, which has to be the one asked now: nobody pays a price that went up
    /// while the Order was under way. The offer is public, so the buyer needn't have seen the building.
    /// </summary>
    private OrderOutcome SubmitBuyBuilding(SideId issuer, MatchOrder order, OrderTag tag)
    {
        OrderRejection rejection = BuyBuilding(issuer, order.Target, order.Value);
        return OrderOutcome.Of(tag, order.Kind, rejection);
    }

    private OrderRejection BuyBuilding(SideId buyer, EntityId id, int price)
    {
        if (OfferOf(id) is not BuildingOffer offer || !_buildingsById.TryGetValue(id, out BuildingState? building) || OwnerOf(building.Side) == buyer)
        {
            return OrderRejection.NotForSale;
        }

        if (offer.Price != price)
        {
            return OrderRejection.PriceChanged;
        }

        if (Definitions.GetBuilding(building.Definition).MaxPerSide is > 0 and int most && CountLive(buyer, building.Definition) >= most)
        {
            return OrderRejection.BuildingLimitReached;
        }

        bool isPartners = ArePartners(building.Side, buyer);
        OrderRejection rejection = isPartners ? CheckSaleToPartner(building, Credits.Of(price))
            : Credits.Of(price) > MostForBuilding(building) ? OrderRejection.PriceTooHigh
            : OrderRejection.None;
        rejection = rejection == OrderRejection.None ? Pay(buyer, Credits.Of(price)) : rejection;
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        if (isPartners)
        {
            Credits worth = WorthOfBuilding(building);
            BooksOf(buyer)!.NoteFromPartner(worth - Credits.Of(price));
            BooksOf(building.Side)!.NoteFromPartner(new Credits(-worth.Hundredths));
            ReceiveFromPartner(BooksOf(building.Side)!, Credits.Of(price));
        }
        else
        {
            BooksOf(building.Side)!.Receive(Credits.Of(price));
        }

        ChangeOwner(building, buyer);
        return OrderRejection.None;
    }

    /// <summary>The most a rival may pay for <paramref name="building"/>: what it adds to a Worth. Null, for no such limit, in a mode without Worth.</summary>
    private Credits? MostForBuilding(BuildingState building) =>
        Mode.Economy is EconomyRecord economy ? BuildingWorth.Of(Definitions, economy, Definitions.GetBuilding(building.Definition), building.Works.IsEnlarged) : null;

    private void WithdrawOffer(EntityId building)
    {
        if (_forSale.Count > 0)
        {
            _forSale.RemoveAll(offer => offer.Building == building);
        }
    }

    /// <summary>
    /// Gives <paramref name="building"/> to <paramref name="side"/> as it stands, with its Claim if it uses one: what it is making goes on, its
    /// HP and its recipe stay. Everyone inside comes out and goes home, whoever of the old Side worked for it stops, and its Production queue empties.
    /// </summary>
    internal void ChangeOwner(BuildingState building, SideId side)
    {
        SideId before = building.Side;
        if (before == side)
        {
            return;
        }

        WithdrawOffer(building.Id);
        LeaveTier(building);
        LeaveStudies(building, isTaken: true);
        LeaveKnowHow(building);
        ForgetEarsFoundIn(building.Id);
        DropHomeUpgrade(building);
        List<UnitState> people = UnitsInsideOf(building.Id);
        Evacuate(building);
        foreach (UnitState unit in _units)
        {
            if (unit.Refuge is { } refuge && refuge.Building == building.Id)
            {
                LosePlace(unit, refuge); // It was on its way in, and finds another place.
            }

            if (unit.Side == before && WorksFor(unit, building.Id))
            {
                ClearWork(unit);
                unit.Mover.Stop(this);
            }
        }

        EndProduction(building);
        building.CancelDeconstruct();
        building.StopCrank();
        building.Commons = new People.CommonsState();
        if (UsesClaim(building))
        {
            LandOf(before)?.AddClaims(-1);
            LandOf(side)?.AddClaims(1);
        }

        DropFirstCall(building);
        TakeCartsFrom(building.Id);
        building.PassTo(side);
        _stores?.PassTo(building.Id, side);
        SizeTrays(building);
        NoteHqStands(building);
        ForgetBuildingIndex(); // It hangs in the network of its new Side now.
        OpenPower(building);
        Fog.NoteNewOwner(building, before);
        PassHits(building.Id, side);
        foreach (UnitState unit in people)
        {
            SendHome(unit);
        }
    }

    /// <summary>True when the Order <paramref name="unit"/> carries out is about building <paramref name="building"/>.</summary>
    private bool WorksFor(UnitState unit, EntityId building) =>
        unit.Crewing == building
        || unit.NeedTrip?.At == building
        || unit.NeedTrip?.Crew == building
        || WheelOf(unit.Id) == building
        || unit.Retraining?.Building == building
        || unit.Builder?.ConstructionSite == building
        || (unit.Gathering is { } job && (job.Station == building || job.StationAfterUnload == building));

    /// <summary>Sends <paramref name="unit"/> to the nearest finished HQ of its Side; it stays where it is when there is no way.</summary>
    private void SendHome(UnitState unit)
    {
        BuildingState? home = null;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && building.IsOperational && IsHq(building)
                && (home == null || DistanceToEdge(building, unit.Position) < DistanceToEdge(home, unit.Position)))
            {
                home = building;
            }
        }

        if (home != null && TryPlanWalkTo(unit, home, out Vector3 point, out Vector3[]? path))
        {
            WalkPlanned(unit, point, path);
        }
    }
}

using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Views;

/// <summary>
/// What one <see cref="Viewer"/> may know of a match after a tick (<see cref="Observer.Observe"/>):
/// every Side's public standing, the Units, buildings and Deposits it sees or remembers, its
/// Team's fog, and the match's outcome. Hidden details are null, never stale values; everything
/// here may be drawn as is. Records compare by value, except <see cref="Fog"/> (by reference).
/// </summary>
/// <param name="Tick">The match tick the view was taken after.</param>
/// <param name="Epoch">The match's <see cref="Match.ViewEpoch"/>: it moves when a keyframe restore rewinds the match.</param>
/// <param name="Viewer">Who the view is for.</param>
/// <param name="Sides">Every Side of the match, in Seat order.</param>
/// <param name="Units">The live Units the viewer sees, in entity-id order.</param>
/// <param name="Buildings">The buildings the viewer sees or remembers, in entity-id order.</param>
/// <param name="Deposits">The Deposits the viewer sees or has found, in entity-id order.</param>
/// <param name="Fog">The viewer's Team's fog (shared, live); null for a spectator or without Fog of war.</param>
/// <param name="Outcome">The match's outcome so far.</param>
public sealed record MatchView(
    long Tick,
    int Epoch,
    Viewer Viewer,
    ValueList<SideView> Sides,
    ValueList<UnitView> Units,
    ValueList<BuildingView> Buildings,
    ValueList<DepositView> Deposits,
    TeamFog? Fog,
    MatchOutcome Outcome)
{
    /// <summary>The storms and portals the viewer's Team made or sees, in the order they were cast.</summary>
    public ValueList<AbilityAreaView> Areas { get; init; } = [];

    /// <summary>What Units of the viewer's Team were told to clear; none for a Spectator.</summary>
    public ValueList<ClearOrderView> ClearOrders { get; init; } = [];

    /// <summary>What lies on the ground where the viewer sees now, in entity-id order.</summary>
    public ValueList<GroundPileView> Piles { get; init; } = [];

    /// <summary>The Market, which everyone sees alike; null in a Match mode without one.</summary>
    public MarketView? Market { get; init; }

    /// <summary>The Sides the viewer's Seat gives Orders for, in Seat order: its own, and any it was given (ADR 0023). None for a spectator.</summary>
    public ValueList<SideId> Controlled { get; init; } = [];

    /// <summary>The Final Calls, the buyouts so far and the Closing Bell, which everyone knows; null in a Match mode without buyouts.</summary>
    public BuyoutsView? Buyouts { get; init; }

    /// <summary>The stall that sells Schemes, which everyone sees alike; null in a Match mode without one.</summary>
    public BackMarketView? BackMarket { get; init; }

    /// <summary>The cards the viewer sees at work or about to be, in the order they were played. None says who played it.</summary>
    public ValueList<CardView> Cards { get; init; } = [];

    /// <summary>The Tells the viewer can look into; a Spectator gets every one, with the sender.</summary>
    public ValueList<TellView> Tells { get; init; } = [];

    /// <summary>The Auction House, its lots and who owns which Patent; null in a Match mode without one.</summary>
    public AuctionHouseView? AuctionHouse { get; init; }

    /// <summary>The forecast and the shock that is on; null in a match without shocks.</summary>
    public ShocksView? Shocks { get; init; }

    /// <summary>The Map events; null in a match without any.</summary>
    public MapEventsView? Events { get; init; }

    /// <summary>The neutral peoples, in a fixed order; empty in a match without any.</summary>
    public ValueList<PeopleView> Peoples { get; init; } = [];

    /// <summary>The Glades; null in a match without any.</summary>
    public GladesView? Glades { get; init; }

    /// <summary>The stakes and the buildings for sale; null in a Match mode without Claims.</summary>
    public LandView? Land { get; init; }

    /// <summary>Those who lie wounded or are carried, as far as the viewer sees them; its own Team's always.</summary>
    public ValueList<WoundedView> Wounded { get; init; } = [];

    /// <summary>The border of each Side that has marked one, in Seat order.</summary>
    public ValueList<BorderView> Borders { get; init; } = [];

    /// <summary>The open ports the viewer's Team knows of, in the order they opened.</summary>
    public ValueList<PortView> Ports { get; init; } = [];

    /// <summary>What all vote on, and the law; null where nobody can call a vote.</summary>
    public AssemblyView? Assembly { get; init; }

    /// <summary>The ears the viewer's Side pays for, and those it has found in its own buildings, in the order they were bought.</summary>
    public ValueList<EarView> Ears { get; init; } = [];

    /// <summary>The roads the viewer's Team has seen, and what it has planned; null in a Match mode without roads.</summary>
    public RoadsView? Roads { get; init; }

    /// <summary>The Carts the viewer sees, and its Team's lines; null in a Match mode without Carts.</summary>
    public CartsView? Carts { get; init; }

    /// <summary>What moves Goods without a road, as far as the viewer sees it: hoists, balloons and pipes.</summary>
    public ValueList<LinkView> Links { get; init; } = [];

    /// <summary>
    /// Roughly where smoke of a running Generator rises out of the Fog, on ground the viewer's Team has explored: not what stands there, how many, or whose.
    /// None for a spectator, and in a mode without power.
    /// </summary>
    public ValueList<System.Numerics.Vector3> Smokes { get; init; } = [];

    /// <summary>The numbers of the Obstacles of the Map that were blown up, which everyone knows.</summary>
    public ValueList<int> GoneRocks { get; init; } = [];

    /// <summary>The beams of broken gates that lie on the ground the viewer's Team sees now.</summary>
    public ValueList<BrokenBeamView> BrokenBeams { get; init; } = [];

    /// <summary>The strange places the viewer's Side has seen, in the order they came to be.</summary>
    public ValueList<StrangePlaceView> StrangePlaces { get; init; } = [];

    /// <summary>The packed laboratories the viewer sees people carry.</summary>
    public ValueList<CarriedBuildingView> CarriedBuildings { get; init; } = [];

    /// <summary>The Weather; null in a Match mode without a cycle, and in a world without Storms.</summary>
    public WeatherView? Weather { get; init; }

    /// <summary>The ground that opens and closes; null on a Map without any.</summary>
    public GroundView? Ground { get; init; }

    /// <summary>The patience all Sides share; null in a world without.</summary>
    public PatienceView? Patience { get; init; }

    /// <summary>The Deposits that are about to come down, for everybody who may know: all of them, however dark it is there.</summary>
    public ValueList<ComingDepositView> ComingDeposits { get; init; } = [];

    /// <summary>The Deposits that only one Side may take from, as it bought them before they came. Everybody knows that.</summary>
    public ValueList<BoughtDepositView> BoughtDeposits { get; init; } = [];

    /// <summary>
    /// What the viewer's Side trades over the fence, is offered or could offer; a Spectator gets every trade offered or running. Nobody else is
    /// told of one, not even an ally.
    /// </summary>
    public ValueList<FenceView> Fences { get; init; } = [];

    public bool TryGetUnit(EntityId id, out UnitView unit)
    {
        unit = Find(Units, id, static r => r.Id)!;
        return unit != null;
    }

    public bool TryGetBuilding(EntityId id, out BuildingView building)
    {
        building = Find(Buildings, id, static b => b.Id)!;
        return building != null;
    }

    public bool TryGetDeposit(EntityId id, out DepositView deposit)
    {
        deposit = Find(Deposits, id, static d => d.Id)!;
        return deposit != null;
    }

    public bool TryGetPile(EntityId id, out GroundPileView pile)
    {
        pile = Find(Piles, id, static p => p.Id)!;
        return pile != null;
    }

    public bool TryGetCart(EntityId id, out CartView cart)
    {
        cart = (Carts == null ? null : Find(Carts.Carts, id, static c => c.Id))!;
        return cart != null;
    }

    /// <summary>True when a Unit, building or Cart <paramref name="id"/> is in the view (seen or remembered).</summary>
    public bool Contains(EntityId id) => TryGetUnit(id, out _) || TryGetBuilding(id, out _) || TryGetCart(id, out _);

    /// <summary>True when Unit, building or Cart <paramref name="id"/> is seen now (not only remembered).</summary>
    public bool Sees(EntityId id) =>
        TryGetUnit(id, out _) || TryGetCart(id, out _) || (TryGetBuilding(id, out BuildingView building) && !building.IsRemembered);

    /// <summary>True while a cast of <paramref name="ability"/> sends what <paramref name="side"/> has out already to another point, whatever the cooldown (<see cref="DamageStorm.MoveSpeed"/>).</summary>
    public bool CanSendOn(SideId side, AbilityRecord ability) =>
        ability is { Effect: DamageStorm { MoveSpeed: > 0f } } && Areas.Any(area => area.Side == side && area.Ability == ability.Id);

    /// <summary>Whoever <paramref name="side"/> belongs to: itself unless somebody bought it.</summary>
    public SideId OwnerOf(SideId side) => SideOf(side)?.Owner ?? side;

    public SideView? SideOf(SideId side)
    {
        foreach (SideView view in Sides)
        {
            if (view.Side == side)
            {
                return view;
            }
        }

        return null;
    }

    /// <summary>Binary search: every list is in entity-id order.</summary>
    private static T? Find<T>(ValueList<T> items, EntityId id, System.Func<T, EntityId> idOf)
        where T : class
    {
        int low = 0;
        int high = items.Count - 1;
        while (low <= high)
        {
            int mid = (low + high) >> 1;
            int compare = idOf(items[mid]).CompareTo(id);
            if (compare == 0)
            {
                return items[mid];
            }

            if (compare < 0)
            {
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return null;
    }
}

using NexusClash.Simulation.Buildings;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Reasons;

namespace NexusClash.Simulation.Views;

/// <summary>
/// A building the viewer sees now, or an enemy one its Team found earlier and remembers
/// (<see cref="IsRemembered"/>): a remembered building shows only what never changes (what and
/// where it is); its HP and progress are null. <see cref="Switching"/> is null while it isn't switching recipes, and <see cref="Upgrade"/> for one that was never upgraded or is only remembered. <see cref="Folding"/> is null unless it is folded up to move. <see cref="Detail"/> is null for another Team's building.
/// </summary>
public sealed record BuildingView(
    EntityId Id,
    SideId Side,
    DefinitionId Definition,
    Vector3 Position,
    float Yaw,
    Vector2 Footprint,
    bool IsRemembered,
    int? Hp,
    int MaxHp,
    bool? IsUnderConstruction,
    float? ConstructionProgress,
    bool? IsDeconstructing,
    float? DeconstructProgress,
    BuildingDetail? Detail,
    BuildingConditionFlags Conditions = BuildingConditionFlags.None,
    RecipeSwitchView? Switching = null,
    UpgradeView? Upgrade = null,
    FoldingView? Folding = null)
{
    /// <summary>What it works as now: nothing special while it is still closed.</summary>
    public UpgradeKind WorkingUpgrade => Upgrade is { IsClosed: false } done ? done.Kind : UpgradeKind.None;

    /// <summary>What lies in its trays, in its Depot or at the site, for everyone who sees it. Empty for one that is only remembered, and in a mode with a Stockpile.</summary>
    public ValueList<StoreView> Stores { get; init; } = [];

    /// <summary>Its lamps, its fire and its part in a network; null for one that has none, is being built or is only remembered, and in a mode without power.</summary>
    public BuildingPowerView? Power { get; init; }

    /// <summary>Its shelf when it is a Commons; null for any other, for one that is being built or is only remembered, and in a mode without people.</summary>
    public CommonsView? Commons { get; init; }

    /// <summary>For a Market Post, the Sides whose Carts come to it now: their flags hang there for everyone who sees it. What the deals are about doesn't show. Empty for any other building.</summary>
    public ValueList<SideId> Guests { get; init; } = [];

    /// <summary>The number of the Tier it looks like, 0 for the first: that of its Side for a main HQ, the first for any other. Null for anything but an HQ and in a mode without Tiers.</summary>
    public int? Tier { get; init; }

    /// <summary>The work of a building with beds, a watch or a gate; null for any other, while it is built, and for a remembered one.</summary>
    public PostView? Post { get; init; }

    /// <summary>How it works in a way that research opened; null for none of them, for one that is only remembered, and in a mode without research.</summary>
    public KnowHowView? KnowHow { get; init; }

    /// <summary>What goes on in a building to learn in; null for any other, while it is built, and for a remembered one.</summary>
    public LearningView? Learning { get; init; }

    /// <summary>The pieces of a fill that the Workers of this Construction site fell to get to it, besides those on its ground. Empty for another Team's, and where nobody has to cut a way.</summary>
    public ValueList<EntityId> Way { get; init; } = [];

    /// <summary>Its store for <paramref name="role"/>; null when it has none.</summary>
    public StoreView? StoreFor(StoreRole role)
    {
        foreach (StoreView store in Stores)
        {
            if (store.Role == role)
            {
                return store;
            }
        }

        return null;
    }
}

/// <summary>One of the places at a building that hold Goods.</summary>
/// <param name="Limits">The most of each Good it takes, or a site's bill or that of a Tier; empty for a Depot, and for another Team's building.</param>
/// <param name="Room">How many Goods of any kind a Depot holds; 0 for a tray or a site, and for another Team's Depot.</param>
public sealed record StoreView(StoreRole Role, GoodAmounts Held, GoodAmounts Limits = default, int Room = 0)
{
    /// <summary>What somebody has reserved room for and brings; empty for another Team's building.</summary>
    public GoodAmounts Coming { get; init; } = [];

    /// <summary>How much of each Good its Side has a Depot keep: Carts take only what is over it. Empty for another Team's building.</summary>
    public GoodAmounts Keeps { get; init; } = [];
}

/// <summary>What everyone who sees a factory that is switching recipes sees: which <see cref="Recipe"/> it gets ready for, and how long that still takes.</summary>
public sealed record RecipeSwitchView(DefinitionId Recipe, float SecondsLeft);

/// <summary>What everyone who sees a building that was made Bigger or Cleaner sees: which, and how long it is still closed for that, 0 once it works.</summary>
public sealed record UpgradeView(UpgradeKind Kind, float SecondsLeft)
{
    public bool IsClosed => SecondsLeft > 0f;
}

/// <summary>What the neighbours of a finished factory do for it and to it in a Match mode that says so.</summary>
/// <param name="GoodNeighbours">Its good neighbours, with what each saves it.</param>
/// <param name="BatchesToFree">How many batches from now the free one is, 1 for the next; 0 without good neighbours.</param>
/// <param name="IsSmoked">True while a chimney beside it slows it.</param>
public sealed record NeighbourhoodView(ValueList<GoodNeighbour> GoodNeighbours, int BatchesToFree, bool IsSmoked);

/// <summary>
/// What only the building's Team (or a spectator) knows: its builders, how long construction
/// takes at their pace (0 when done or nobody builds), its factory, Turret and arrivals, and who is
/// inside (<see cref="Interior"/>; null when no Unit can go in). <see cref="HeroHome"/> is null for any but a Hero
/// building, <see cref="SecondsLeft"/> for one that doesn't leave by itself, and <see cref="Neighbours"/> unless it is
/// finished and its Faction's buildings help those they touch. <see cref="RetrainDiscount"/> is the share a Hero takes off its Retraining now.
/// <see cref="Neighbourhood"/> is null for one no such rule does anything to now.
/// </summary>
public sealed record BuildingDetail(
    int Builders,
    float ConstructionSecondsLeft,
    FactoryView? ProductionBuilding,
    FactoryView? AutomaticFactory,
    TurretView? Turret,
    float UnderAttackSeconds,
    ArrivalView? Arrivals = null,
    InteriorView? Interior = null,
    HeroHomeView? HeroHome = null,
    float? SecondsLeft = null,
    NeighbourBonus? Neighbours = null,
    float RetrainDiscount = 0f,
    NeighbourhoodView? Neighbourhood = null)
{
    /// <summary>How much its Side has it keep in its trays; null when it has none.</summary>
    public TraySize? TraySize { get; init; }

    /// <summary>Who hauls for it when it is an HQ or a Depot; null for any other.</summary>
    public HaulersView? Haulers { get; init; }

    /// <summary>Who brings and fetches its Goods; null when nobody needs to.</summary>
    public HaulingView? Hauling { get; init; }

    /// <summary>True for the one building of its Side that gets every Good first.</summary>
    public bool HasFirstCall { get; init; }

    /// <summary>For a Depot that can be at the front, whether it is: then its haulers bring what fighters need first. Null for any other building.</summary>
    public bool? IsFront { get; init; }

    /// <summary>Its shift and its Tools; null for one that has neither, and in a mode without them.</summary>
    public WorkshopView? Workshop { get; init; }

    /// <summary>Who charges there; null for a building where nobody can.</summary>
    public ChargingView? Charging { get; init; }

    /// <summary>Its beds for the hurt; null without any.</summary>
    public CareView? Care { get; init; }

    /// <summary>What its player set on a building with a watch or a gate: the lamp is to be lit, or the gate stays open. Null where there is nothing to set.</summary>
    public bool? PostSwitch { get; init; }

    /// <summary>What it makes when it is a Cart Yard; null for any other.</summary>
    public CartYardView? CartYard { get; init; }

    /// <summary>What can be made of it as a home, or is being brought for that; null for one that is none, and in a mode without people.</summary>
    public HomeView? Home { get; init; }

    /// <summary>How far those who learn there are; null where nobody can.</summary>
    public LearningDetail? Learning { get; init; }

    /// <summary>Why it stands still, down to what can be done about it; null while it works or has nothing to do, and in a mode with a Stockpile.</summary>
    public Standstill? Standstill { get; init; }
}

/// <summary>A home that can be upgraded once. What it was made shows as <see cref="BuildingView.Upgrade"/>, to everyone.</summary>
/// <param name="Housing">For how many it has room now.</param>
/// <param name="Planned">What Goods are being brought for; none when nothing is planned.</param>
public sealed record HomeView(int Housing, UpgradeKind Planned);

/// <summary>How the work in a building goes beyond its recipe.</summary>
/// <param name="CanOverwork">True when it has a crew that could work a long shift.</param>
/// <param name="IsLongShift">True while that works one.</param>
/// <param name="CanUseTools">True when Tools make it faster.</param>
/// <param name="UsesTools">True while it is to get some.</param>
/// <param name="ToolBatches">For how many more batches those in use last.</param>
public sealed record WorkshopView(bool CanOverwork, bool IsLongShift, bool CanUseTools, bool UsesTools, int ToolBatches);

/// <summary>The haulers of an HQ or a Depot.</summary>
/// <param name="Wanted">How many its Side set.</param>
/// <param name="Count">How many Workers haul for it now.</param>
/// <param name="Busy">How many of them are on a trip; the others wait for something to carry.</param>
public sealed record HaulersView(int Wanted, int Count, int Busy);

/// <summary>Whether somebody hauls for a building.</summary>
/// <param name="Depot">The HQ or Depot in whose circle it stands; none when it is in no circle.</param>
public sealed record HaulingView(EntityId Depot, HaulingState State);

/// <summary>
/// A Turret's state: whether its Side ran out of the Good it fires, how much of that it can draw on (null to an ally:
/// a Side's Goods are its own), and the Definition and id of the Unit it fires at (null and
/// <see cref="EntityId.None"/> when none, or when the viewer does not see that Unit). One with a Magazine of its own
/// has <see cref="ShotsLeft"/> instead.
/// </summary>
public sealed record TurretView(bool OutOfAmmo, int? StockpileAmmo, DefinitionId? Target, EntityId TargetId, int? ShotsLeft = null);

/// <summary>
/// A factory's production: a Production building's queue (<see cref="Waiting"/>, the build in progress)
/// or an automatic factory's cycle.
/// </summary>
/// <param name="Active">The Unit being built; null when none (or for an automatic factory).</param>
/// <param name="IsProducing">True while a build or cycle runs.</param>
/// <param name="Recipe">The active recipe of an automatic factory, also while it gets ready for it; null for a Production building.</param>
/// <param name="Tiredness">How tired its field is, from 0 for a rested one to 1; null when it has none.</param>
public sealed record FactoryView(
    ValueList<DefinitionId> Waiting,
    DefinitionId? Active,
    bool IsProducing,
    float Progress,
    float RemainingSeconds,
    bool IsPaused,
    ProductionBlock Block,
    GoodAmounts Missing,
    DefinitionId? Recipe = null,
    float? Tiredness = null);

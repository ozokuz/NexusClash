using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>
/// A live Unit the viewer sees now. <see cref="Detail"/> is null for another Team's Unit. <see cref="Armour"/> is the
/// damage it takes before its HP; everyone sees it, like its HP. <see cref="SightLimit"/> is how far it sees at most, null when nothing limits that.
/// </summary>
public sealed record UnitView(
    EntityId Id,
    SideId Side,
    DefinitionId Definition,
    Vector3 Position,
    float Yaw,
    int Hp,
    int MaxHp,
    bool IsMoving,
    UnitDetail? Detail,
    UnitConditionFlags Conditions = UnitConditionFlags.None,
    int Armour = 0,
    float? SightLimit = null)
{
    /// <summary>What a neutral Unit does with itself, for whoever sees it; null for a Side's.</summary>
    public NeutralGoalKind? Goal { get; init; }

    /// <summary>What everyone who sees it sees in its hands, in a Match mode where Goods are carried from store to store; null with empty hands, and in any other mode.</summary>
    public GoodAmount? Load { get; init; }
}

/// <summary>
/// What only the Unit's Team (or a spectator) knows: its Order state, cargo, Magazine and, for the
/// viewer's own Side, where its Orders lead.
/// </summary>
/// <param name="Gathering">Where it is in its gathering Order; null when it can't gather.</param>
/// <param name="Cargo">The Good it carries, stolen or gathered, or the Raw resource it carried last; null before its first cargo.</param>
/// <param name="CargoAmount">How much it carries.</param>
/// <param name="CargoCapacity">How much it brings back at a time: less than its own most when the Station it works for, or the one that takes its cargo, limits a load. 0 when it carries nothing ever.</param>
/// <param name="Building">Where it is in its Build Order; null when it can't build.</param>
/// <param name="CombatOrder">Its weapon's Order; null when it can't attack.</param>
/// <param name="Stop">Why its weapon last stopped.</param>
/// <param name="Ammo">What its Magazine holds; null without one.</param>
/// <param name="MagazineCapacity">Its Magazine's size; 0 without one.</param>
/// <param name="AutoRearm">Its Auto-rearm setting; false without a Magazine.</param>
/// <param name="QueuedOrders">How many Orders wait in its queue.</param>
/// <param name="Activity">What it is doing now, for the UI to put into words.</param>
/// <param name="Route">Where its Orders lead; null unless it is the viewer's own Side's (or a spectator's view).</param>
/// <param name="Targets">What its Order works on, by id, naming only what the viewer may know.</param>
/// <param name="IsIdle">True when it is Idle: no Order, an empty queue, not firing by itself and not recovering at an HQ.</param>
/// <param name="EndsWithLoopingOrder">True when its last Order never ends by itself (Assign to Station, Crew), so nothing can be queued after it.</param>
/// <param name="IsOneTimeDelivery">True while it delivers its cargo once instead of working a Station.</param>
/// <param name="IsBuildingInReach">True while it stands in reach of its Construction site and builds it.</param>
/// <param name="JobAfterOrders">The Unit it will be once its Orders are done, when one of them is to Retrain; null otherwise.</param>
/// <param name="Hero">Its Hero part; null when it is no Hero.</param>
public sealed record UnitDetail(
    GatheringPhase? Gathering,
    DefinitionId? Cargo,
    int CargoAmount,
    int CargoCapacity,
    BuilderPhase? Building,
    CombatOrder? CombatOrder,
    CombatStop Stop,
    int? Ammo,
    int MagazineCapacity,
    bool AutoRearm,
    int QueuedOrders,
    RouteView? Route,
    UnitActivity Activity,
    OrderTargets Targets,
    bool IsIdle,
    bool EndsWithLoopingOrder,
    bool IsOneTimeDelivery,
    bool IsBuildingInReach,
    DefinitionId? JobAfterOrders = null,
    HeroUnitView? Hero = null)
{
    /// <summary>True when it has a Magazine to Rearm.</summary>
    public bool HasMagazine => MagazineCapacity > 0;

    /// <summary>The HQ or Depot it hauls for; none when it doesn't.</summary>
    public EntityId HaulsFor { get; init; }

    /// <summary>Its battery; null for a Unit without one.</summary>
    public BatteryView? Battery { get; init; }

    /// <summary>The air it carries; null for one that needs none here.</summary>
    public AirView? Air { get; init; }

    /// <summary>What it has left to live on away from home; null for one that needs nothing.</summary>
    public SupplyView? Supply { get; init; }

    /// <summary>True when it can fill its Magazine or its Pack at a building, so Rearm and Auto-rearm are for it.</summary>
    public bool CanRearm { get; init; }
}

/// <summary>For how long a Unit goes on as it is without coming home.</summary>
/// <param name="SecondsLeft">Until the first thing that runs out with time does; 0 once it has.</param>
/// <param name="Meals">How many meals are in its Pack, the one it lives on not counted.</param>
/// <param name="IsHungry">True when it has eaten the last: it attacks slowly and doesn't recover.</param>
public sealed record SupplyView(int SecondsLeft, int Meals, bool IsHungry);

/// <summary>
/// What a Unit's Order works on, by id, so a view can find the views of them: its Station,
/// Deposit and Construction site, the Unit or building it attacks, and the building it Rearms
/// at. An id the viewer may not know (a Unit it does not see now, a building or Deposit its
/// Team never found) is <see cref="EntityId.None"/>.
/// </summary>
public readonly record struct OrderTargets(
    EntityId Station,
    EntityId Deposit,
    EntityId ConstructionSite,
    EntityId Attack,
    EntityId RearmStation);

/// <summary>What a Unit is doing, as the HUD names it.</summary>
public enum UnitActivityKind
{
    Idle = 0,
    Moving = 1,
    AttackMoving = 2,
    MovingToDeposit = 3,
    Gathering = 4,
    ReturningCargo = 5,
    DeliveringCargo = 6,
    Unloading = 7,
    MovingToBuild = 8,
    Building = 9,
    Attacking = 10,
    Rearming = 11,
    WaitingForAmmo = 12,

    /// <summary>On its way to a building to Retrain.</summary>
    MovingToRetrain = 13,

    /// <summary>At the building, until a place is free and its Side can pay.</summary>
    WaitingToRetrain = 14,

    /// <summary>On its way to a building to crew it.</summary>
    MovingToCrew = 15,

    /// <summary>On its way to a damaged building, or at it, to repair it.</summary>
    Repairing = 16,

    /// <summary>On its way to a Pile to carry it off.</summary>
    MovingToPile = 17,

    /// <summary>A Hero taking an enemy Construction site apart.</summary>
    Stripping = 18,

    /// <summary>On its way to an enemy building to steal from it.</summary>
    MovingToSteal = 19,

    /// <summary>Beside the building, until it can take something.</summary>
    Stealing = 20,

    /// <summary>Beside the building, until fewer Units rob it.</summary>
    WaitingToSteal = 21,

    /// <summary>On its way home with what it stole.</summary>
    CarryingStolenGoods = 22,

    /// <summary>On its way to a place to stake it.</summary>
    MovingToStake = 23,

    /// <summary>On its way to a stake to pull it out.</summary>
    PullingStake = 24,

    /// <summary>On its way to a Trader with a bill, or to another place Units race to.</summary>
    Racing = 30,

    /// <summary>There, until it is its turn.</summary>
    WaitingInLine = 31,

    /// <summary>On its way to a building to fetch Goods, or loading them.</summary>
    FetchingGoods = 100,

    /// <summary>On its way with the Goods it fetched, or unloading them.</summary>
    BringingGoods = 101,

    /// <summary>Hauling for an HQ or a Depot that has nothing to carry now.</summary>
    WaitingToHaul = 110,

    /// <summary>Laying or tearing up a road, or on its way to it.</summary>
    WorkingOnRoad = 120,

    /// <summary>Pulling a Cart, also while that stands.</summary>
    PullingCart = 130,

    /// <summary>On its way to a Cart to pull it.</summary>
    MovingToCart = 131,

    /// <summary>On its way to a building to charge its battery.</summary>
    MovingToCharge = 160,

    /// <summary>Beside that building, until a pad is free or the power is back.</summary>
    WaitingToCharge = 161,

    Charging = 162,

    /// <summary>Its battery is empty.</summary>
    Flat = 163,

    /// <summary>On its way to a Robot to give it charge, push it aside or carry it off.</summary>
    MovingToRobot = 164,

    PushingRobot = 165,

    /// <summary>Beside a flat Robot of an enemy, until a second one comes to carry it off with.</summary>
    WaitingToCarryRobot = 166,

    CarryingRobot = 167,

    /// <summary>On its way to a building to fill its Pack.</summary>
    FetchingSupply = 150,

    /// <summary>Turning the wheel of a Generator that is cold, or on its way to it.</summary>
    StartingGenerator = 180,

    /// <summary>Emptying a catcher in a Storm, or on its way to it.</summary>
    EmptyingCatcher = 223,

    /// <summary>On its way to somebody wounded, or beside one and without a free bed to carry it to.</summary>
    FetchingWounded = 220,

    /// <summary>Carries somebody wounded to a bed.</summary>
    CarryingWounded = 224,

    /// <summary>Stands about after a long shift, as long as that was.</summary>
    Resting = 170,

    /// <summary>On its way to a meal.</summary>
    MovingToMeal = 185,

    /// <summary>Has its meal.</summary>
    Eating = 186,

    /// <summary>On its way into a building that keeps it safe from a Storm.</summary>
    GoingInside = 189,

    /// <summary>The bell called it, and there is no place for it now.</summary>
    WaitingForPlace = 190,

    /// <summary>It walked out, and goes to the HQ or a Commons to stand there.</summary>
    GoingToProtest = 197,

    /// <summary>It walked out, stands there and waits for its wish.</summary>
    Protesting = 198,

    /// <summary>On its way to a building where something is used on it, such as a Maintenance Kit.</summary>
    MovingToCare = 202,

    /// <summary>Has that done.</summary>
    GettingCare = 203,

    /// <summary>It has seized, and stands where it is until its Side is better off.</summary>
    Seized = 204,

    /// <summary>Hurt, and on its way to a bed.</summary>
    MovingToBed = 205,

    /// <summary>Hurt, and without a bed: it rests where it stands.</summary>
    RestingHurt = 206,

    /// <summary>On its way back to where it can breathe.</summary>
    MovingToAir = 214,

    /// <summary>There, until its tank is full.</summary>
    FillingTank = 215,

    /// <summary>Bringing Goods to a Map event, or on its way back for more.</summary>
    DeliveringToEvent = 230,

    /// <summary>Opening the Cover of a Glade, or on its way there.</summary>
    OpeningGlade = 231,

    /// <summary>Finding out at the edge of a Glade what is inside, or on its way there.</summary>
    ListeningAtGlade = 232,

    /// <summary>The Survey party of its Side, waiting for the call or on its way.</summary>
    Surveying = 233,

    /// <summary>The Survey party of its Side, at the Glade.</summary>
    WaitingAtGlade = 234,

    /// <summary>It walks along with a convoy.</summary>
    Escorting = 221,

    /// <summary>It carries something along on its way to its work, or fetches it.</summary>
    CarryingAlong = 222,

    /// <summary>It carries a packed Field Laboratory with another.</summary>
    CarryingLaboratory = 225,

    /// <summary>On its way to shut the gate of a Glade.</summary>
    ShuttingGladeGate = 235,

    /// <summary>Giving an answer by force in a Glade, or on its way there.</summary>
    ForcingGlade = 236,

    /// <summary>Carrying something out of a Glade in both arms, or on its way to pick it up.</summary>
    CarryingBurden = 237,

    /// <summary>Listening to something in a Glade that called it, or on its way there.</summary>
    Called = 238,

    /// <summary>On its way to a spot of a Map event, or with a Good on its way home from one.</summary>
    MovingToEvent = 242,

    /// <summary>Staying at a spot of a Map event.</summary>
    AttendingEvent = 243,

    /// <summary>Staying at a settlement and speaking for its Side there.</summary>
    StayingAsEnvoy = 247,

    /// <summary>On its way to a settlement with a gift, or fetching that first.</summary>
    MovingAsEnvoy = 248,

    /// <summary>On its way to an enemy Cart it is to take, or holding it up.</summary>
    TakingCart = 228,

    /// <summary>It clears away a piece of a fill, or is on its way to one.</summary>
    Clearing = 175,

    /// <summary>It drives a Cart home that it took.</summary>
    DrivingTakenCart = 229,

    /// <summary>It leaves ground that closes soon, or waits beside it until that opens again.</summary>
    WaitingForGround = 249,
}

/// <summary>
/// A Unit's activity with what it works on: <see cref="Subject"/> is the Definition of the building
/// or Unit it heads for, builds, unloads at or attacks (null when none or hidden from the viewer);
/// <see cref="Good"/> the Good of the Deposit or Pile it gathers from or the cargo it delivers;
/// <see cref="Job"/> the Unit it Retrains into.
/// </summary>
public readonly record struct UnitActivity(UnitActivityKind Kind, DefinitionId? Subject = null, DefinitionId? Good = null, DefinitionId? Job = null)
{
    /// <summary>How much of the work at the piece of a fill it clears is done, in whole percent; null while it walks to one, and for everything else it may do.</summary>
    public int? ClearedPercent { get; init; }
}

/// <summary>One point on a Unit's route: the kind of Order and where it leads.</summary>
public readonly record struct RoutePoint(MatchOrderKind Kind, Vector3 Point);

/// <summary>
/// Where a Unit's Orders lead: its current Order's point, where it walks now (with the waypoints
/// left on its navigation path), and each queued Order's point.
/// </summary>
public sealed record RouteView(RoutePoint? Current, Vector3? Destination, ValueList<Vector3> Path, ValueList<RoutePoint> Queued)
{
    public bool IsEmpty => Current == null && Destination == null && Queued.Count == 0;
}

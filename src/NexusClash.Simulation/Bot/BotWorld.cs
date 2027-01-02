using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// What one Bot decision sees and does: its Side of the match, the match's rules and the Bot tuning,
/// read-only queries over the match, and the orders it gives, through the same sink as any other
/// source, so every order is validated by the match. Units and buildings are listed in entity-id order.
/// </summary>
internal sealed partial class BotWorld
{
    private readonly BotGroundPaths _paths;
    private readonly List<UnitState> _units = new();
    private readonly List<BuildingState> _buildings = new();

    public BotWorld(Match match, SideId side, IOrderSink sink, BotGroundPaths paths, BotRoster roster)
    {
        Match = match;
        Side = side;
        Sink = sink;
        _paths = paths;
        Rules = match.Definitions.Rules;
        Tuning = match.Definitions.BotTuning;
        Roster = roster;
        Refresh();
    }

    /// <summary>Those that something else than the usual work of a base has the say over: a crew at a Glade, a post at a Map event, a crowd at a show.</summary>
    public IReadOnlySet<EntityId> Abroad { get; init; } = _emptyAbroad;

    /// <summary>Those who do what they are told though the bell rings.</summary>
    public IReadOnlyCollection<EntityId> StayOut { get; set; } = [];

    /// <summary>The groups of animals it has seen that keep others from a Deposit.</summary>
    public IReadOnlyCollection<AnimalGroup> Guards { get; init; } = [];

    private static readonly System.Collections.Frozen.FrozenSet<EntityId> _emptyAbroad = System.Collections.Frozen.FrozenSet<EntityId>.Empty;

    /// <summary>True for one of its own that nobody at home gives any work.</summary>
    public bool IsAbroad(EntityId unit) => Abroad.Contains(unit) || Match.IsAtMapEvent(unit) || Match.IsAtGlade(unit) || Match.HasClearErrand(unit);

    /// <summary>True for a Construction site that a crew abroad sees to itself, at which nobody from home is any help.</summary>
    public bool IsBuiltByCrew(BuildingState site) => Match.IsCamp(site.Definition) || Match.Definitions.GetBuilding(site.Definition).Ruin is Glades.Ruins.Rebuilt;

    /// <summary>The enemy that has to be stopped first, whose HQ is attacked before nearer ones; null for none.</summary>
    public SideId? Foremost { get; init; }

    /// <summary>Enemies whose defenders just turned a wave back: their HQs are attacked only when there is no other.</summary>
    public IReadOnlyCollection<SideId> Shunned { get; set; } = [];

    public Match Match { get; }
    public SideId Side { get; }
    public IOrderSink Sink { get; }
    public MatchRulesRecord Rules { get; }
    public BotTuningRecord Tuning { get; }
    public BotRoster Roster { get; }

    /// <summary>The Side's Units, dead ones not yet removed included and without those that charge or are flat, in entity-id order.</summary>
    public IReadOnlyList<UnitState> Units => _units;

    /// <summary>The Side's buildings, destroyed ones not yet removed included, in entity-id order.</summary>
    public IReadOnlyList<BuildingState> Buildings => _buildings;

    /// <summary>The Side's main HQ: its first live finished HQ, else its first live HQ site; null with none.</summary>
    public BuildingState? Hq { get; private set; }

    /// <summary><see cref="Hq"/>, for a director that only runs while the Side has one.</summary>
    public BuildingState RequiredHq => Hq ?? throw new InvalidOperationException($"{Side} has no HQ.");

    /// <summary>Lists the Side's Units and buildings again, after an order may have added a building.</summary>
    public void Refresh()
    {
        _units.Clear();
        foreach (UnitState unit in Match.Units)
        {
            // One that charges comes back by itself, and nobody can tell a flat one anything.
            if (unit.Side == Side && !unit.IsFlat && unit.Battery is not { IsCharging: true } && unit.Air is not { IsAway: true })
            {
                _units.Add(unit);
            }
        }

        _buildings.Clear();
        Hq = null;
        BuildingState? site = null;
        foreach (BuildingState building in Match.Buildings)
        {
            if (building.Side != Side)
            {
                continue;
            }

            _buildings.Add(building);
            if (building.IsAlive && IsHq(building))
            {
                if (!building.IsUnderConstruction)
                {
                    Hq ??= building;
                }
                else
                {
                    site ??= building;
                }
            }
        }

        Hq ??= site;
    }

    public GoodAmounts Stockpile => Match.Goods.Available(Side, GoodsContext.SideWide);

    /// <summary>How much Hoard (<see cref="HoardRecord"/>) this decision leaves unspent; 0 for a Faction without that rule.</summary>
    public int KeptHoard { get; set; }

    public bool CanAfford(GoodAmounts cost) => Match.Goods.CanAfford(Side, GoodsContext.SideWide, cost);

    /// <summary>True when the Side can pay <paramref name="cost"/> and still has the Hoard it keeps.</summary>
    public bool CanSpend(GoodAmounts cost) => CanAfford(cost) && SparesHoard(cost);

    /// <summary>True when paying <paramref name="cost"/> leaves the Hoard the Side keeps, or nothing is kept.</summary>
    public bool SparesHoard(GoodAmounts cost) => cost.IsEmpty || SparesHoard(HoardRecord.WeightOf(cost, Match.Definitions.Goods));

    /// <summary>The same for what weighs <paramref name="weight"/> in the Hoard.</summary>
    public bool SparesHoard(int weight) => KeptHoard == 0 || Match.HoardOf(Side) - weight >= KeptHoard;

    public GoodAmounts BuildingCost(DefinitionId building) => Match.Definitions.GetBuilding(building).Cost;

    public Vector2 Footprint(DefinitionId building) => BuildGrid.FootprintOf(Match.Definitions.GetBuilding(building), BuildRotation.Deg0);

    /// <summary>The unturned Build grid placement of <paramref name="building"/> whose footprint centre is nearest <paramref name="point"/>.</summary>
    public BuildPlacement GridPlacementNear(DefinitionId building, Vector3 point) =>
        Match.BuildGrid.Near(Match.Definitions.GetBuilding(building), point);

    public bool IsHq(BuildingState building) => Match.Definitions.GetBuilding(building.Definition).IsHq;

    /// <summary>True for a building that defends itself.</summary>
    public bool IsDefensive(BuildingState building) => Match.Definitions.GetBuilding(building.Definition).WeaponDamage > 0;

    public bool IsResourceStation(BuildingState building) => StationGoodOf(building) != null;

    public bool IsFactory(BuildingState building)
    {
        BuildingRecord record = Match.Definitions.GetBuilding(building.Definition);
        return record.IsAutomaticFactory || record.IsProductionBuilding;
    }

    /// <summary>The Raw resource <paramref name="building"/> gathers as a Resource Station; null when it is not one.</summary>
    public DefinitionId? StationGoodOf(BuildingState building) => Match.Definitions.GetBuilding(building.Definition).StationGood;

    public UnitState? Unit(EntityId id) => Match.TryGetUnit(id, out UnitState unit) ? unit : null;

    public BuildingState? Building(EntityId id) => !id.IsNone && Match.TryGetBuilding(id, out BuildingState building) ? building : null;

    public bool IsLive(EntityId unit) => Unit(unit) is { IsAlive: true };

    public bool IsVisible(EntityId entity) => Match.Fog.IsVisibleTo(Side, entity);

    // --- Orders -------------------------------------------------------------------------------

    public OrderOutcome Submit(MatchOrder order)
    {
        if (order.Units.Count > 0 && Match.IsBellOn(Side))
        {
            // An Order would call people out of their Shelter, into the Storm.
            EntityId[] free = [.. order.Units.Where(id => StayOut.Contains(id) || !Match.IsSheltering(id))];
            if (free.Length == 0)
            {
                return OrderOutcome.Refuse(default, order.Kind, OrderRejection.BellIsOn, order.Units.Count);
            }

            order = order with { Units = free };
        }

        if (order.Units.Count > 0 && Match.HasTimedGround)
        {
            // Nor does it send anybody where the ground closes before they are back.
            EntityId[] free = [.. order.Units.Where(id => Unit(id) is not { } unit || Match.HasTimeFor(unit, order))];
            if (free.Length == 0)
            {
                return OrderOutcome.Refuse(default, order.Kind, OrderRejection.GroundClosed, order.Units.Count);
            }

            order = order with { Units = free };
        }

        OrderOutcome outcome = Sink.Submit(Side, order);
        if (order.Kind is MatchOrderKind.PlaceBuilding or MatchOrderKind.Deconstruct or MatchOrderKind.ReleaseCrew)
        {
            // A new Construction site joins the Side's buildings at once, as in the views, and a released crew its Units.
            Refresh();
        }

        return outcome;
    }

    /// <summary>Sends everybody to open ground who has just the time left for the way there, unless they go by themselves as Workers do. Afterwards they get Orders like anybody else, and find a way that is open.</summary>
    public void LeaveClosingGround()
    {
        if (!Match.HasTimedGround)
        {
            return;
        }

        foreach (UnitState unit in _units)
        {
            if (unit is { IsAlive: true, Ashore: null } && !Match.MindsGround(unit) && Match.MustLeaveGround(unit) && Match.WayAshore(unit) is Vector3 shore && HorizontalDistance(unit.Mover.IsMoving ? unit.Mover.Destination : unit.Position, shore) > 2f)
            {
                Sink.Submit(Side, MatchOrder.GroupMove(MatchOrderKind.Move, Side, One(unit.Id), shore, -1f, Match.Definitions.Rules.MoveStoppingDistance));
            }
        }
    }

    public OrderOutcome Move(IReadOnlyList<EntityId> units, Vector3 point, float stoppingDistance) =>
        Submit(MatchOrder.GroupMove(MatchOrderKind.Move, Side, Ids(units), point, -1f, stoppingDistance));

    public OrderOutcome Move(EntityId unit, Vector3 point, float stoppingDistance) =>
        Submit(MatchOrder.GroupMove(MatchOrderKind.Move, Side, One(unit), point, -1f, stoppingDistance));

    public OrderOutcome AttackMove(IReadOnlyList<EntityId> units, Vector3 point, float stoppingDistance) =>
        Submit(MatchOrder.GroupMove(MatchOrderKind.AttackMove, Side, Ids(units), point, -1f, stoppingDistance));

    public OrderOutcome ForUnit(MatchOrderKind kind, EntityId unit, EntityId target) =>
        Submit(MatchOrder.ForUnits(kind, Side, One(unit), target));

    public OrderOutcome ForUnits(MatchOrderKind kind, IReadOnlyList<EntityId> units, EntityId target) =>
        Submit(MatchOrder.ForUnits(kind, Side, Ids(units), target));

    public OrderOutcome SetAutoRearm(IReadOnlyList<EntityId> units) => Submit(MatchOrder.SetAutoRearm(Side, Ids(units), true));

    public OrderOutcome PlaceBuilding(DefinitionId building, BuildPlacement placement) =>
        Submit(MatchOrder.PlaceBuilding(Side, building, placement));

    public OrderOutcome EnqueueUnit(BuildingState factory, DefinitionId unit) =>
        Submit(MatchOrder.EnqueueUnit(Side, factory.Id, unit));

    public OrderOutcome Retrain(EntityId unit, BuildingState building, DefinitionId to) =>
        Submit(MatchOrder.Retrain(Side, One(unit), building.Id, to));

    /// <summary>Lets <paramref name="units"/> out of <paramref name="building"/>, which they crew; everyone when none are named.</summary>
    public OrderOutcome ReleaseCrew(BuildingState building, IReadOnlyList<EntityId> units) =>
        Submit(MatchOrder.ReleaseCrew(Side, building.Id, Ids(units)));

    public OrderOutcome SetCranked(BuildingState building, bool cranked) => Submit(MatchOrder.SetCranked(Side, building.Id, cranked));

    public OrderOutcome SetPaidArrivals(BuildingState building, bool pays) => Submit(MatchOrder.SetPaidArrivals(Side, building.Id, pays));

    public OrderOutcome Deconstruct(BuildingState building) =>
        Submit(MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, Side, building.Id));

    /// <summary>Whether the Side could place it there. Only with <paramref name="mayClear"/> where its Workers had to clear the ground first: Bots do that when there is no other place.</summary>
    public PlacementCheck CheckPlacement(DefinitionId building, BuildPlacement placement, bool mayClear = false) => mayClear
        ? OutOfRings(Match.CheckPlacement(Side, building, placement, PlacementPurpose.Site))
        : CheckOpenGround(Match, Side, building, placement, PlacementPurpose.Site);

    /// <summary>The match's answer, but that pieces of a fill keep a building away.</summary>
    internal static PlacementCheck CheckOpenGround(Match match, SideId side, DefinitionId building, BuildPlacement placement, PlacementPurpose purpose) => match.NeedsClearing(side, building, placement)
        ? new PlacementCheck(PlacementRejection.BlockedByDeposit, match.BuildGrid.CenterOf(match.Definitions.GetBuilding(building), placement), placement)
        : OutOfRings(match.CheckPlacement(side, building, placement, purpose));

    /// <summary><paramref name="check"/>, but a Bot takes no risk: where something is about to come down it doesn't build.</summary>
    internal static PlacementCheck OutOfRings(PlacementCheck check) => check.IsInRing ? check with { Rejection = PlacementRejection.RingThere } : check;

    private static EntityId[] One(EntityId unit) => [unit];

    /// <summary>A copy of <paramref name="units"/>: an order keeps its own list.</summary>
    private static EntityId[] Ids(IReadOnlyList<EntityId> units) => [.. units];

    // --- Ground paths -------------------------------------------------------------------------

    /// <summary>Ground-path metres from <paramref name="hq"/> to <paramref name="point"/>; infinite when no path reaches it.</summary>
    public float FromHq(BuildingState hq, Vector3 point) => _paths.FromHq(Match, hq, point);

    /// <summary>Ground-path metres from <paramref name="hq"/> to where a Worker stands to use a footprint at <paramref name="center"/>.</summary>
    public float ApproachFromHq(BuildingState hq, Vector3 center, Vector2 footprint) =>
        _paths.ApproachFromHq(Match, hq, center, footprint, Roster.WorkerInteractionReach);

    /// <summary>The ground round its HQ as the Side knows it, where a fill covers the land; null in every other match, and without an HQ.</summary>
    public BotFillGround? Fill => Hq is BuildingState hq ? _paths.FillRound(Match, hq) : null;

    /// <summary>The Elevation level under <paramref name="point"/>; 0 without a generated Map.</summary>
    public int LevelAt(Vector3 point) => Match.Map?.Terrain.LevelAt(point) ?? 0;

    // --- Geometry -----------------------------------------------------------------------------

    public static float HorizontalSqrDistance(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return dx * dx + dz * dz;
    }

    public static float HorizontalDistance(Vector3 a, Vector3 b) => SimMath.Sqrt(HorizontalSqrDistance(a, b));

    public static float GetAlternatingRingAngle(float baseAngle, int stepIndex, int totalSteps)
    {
        int offset = stepIndex == 0 ? 0 : ((stepIndex % 2 == 1) ? (stepIndex + 1) / 2 : -(stepIndex / 2));
        return baseAngle + offset * (float)(SimMath.Pi * 2.0 / totalSteps);
    }

    public static float Atan2(float y, float x) => (float)SimMath.Atan2(y, x);

    public static Vector3 OnRing(Vector3 center, float angle, float radius) =>
        center + new Vector3((float)SimMath.Cos(angle) * radius, 0f, (float)SimMath.Sin(angle) * radius);
}

using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// What one Bot decision sees and does: its Side of the match, the match's rules and the Bot tuning,
/// read-only queries over the match, and the orders it gives, through the same sink as any other
/// source, so every order is validated by the match. Robots and buildings are listed in entity-id order.
/// </summary>
internal sealed partial class BotWorld
{
    private readonly BotGroundPaths _paths;
    private readonly List<RobotState> _robots = new();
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

    public Match Match { get; }
    public SideId Side { get; }
    public IOrderSink Sink { get; }
    public MatchRulesRecord Rules { get; }
    public BotTuningRecord Tuning { get; }
    public BotRoster Roster { get; }

    /// <summary>The Side's Robots, dead ones not yet removed included, in entity-id order.</summary>
    public IReadOnlyList<RobotState> Robots => _robots;

    /// <summary>The Side's buildings, destroyed ones not yet removed included, in entity-id order.</summary>
    public IReadOnlyList<BuildingState> Buildings => _buildings;

    /// <summary>The Side's main HQ: its first live finished HQ, else its first live HQ site; null with none.</summary>
    public BuildingState? Hq { get; private set; }

    /// <summary>Lists the Side's Robots and buildings again, after an order may have added a building.</summary>
    public void Refresh()
    {
        _robots.Clear();
        foreach (RobotState robot in Match.Robots)
        {
            if (robot.Side == Side)
            {
                _robots.Add(robot);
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

    /// <summary>How much of one Good the Stockpile holds, without listing the rest.</summary>
    public int InStockpile(DefinitionId good) => Match.Goods.Available(Side, GoodsContext.SideWide, good);

    public bool CanAfford(GoodAmounts cost) => Match.Goods.CanAfford(Side, GoodsContext.SideWide, cost);

    public GoodAmounts BuildingCost(DefinitionId building) => Match.Definitions.GetBuilding(building).Cost;

    public Vector2 Footprint(DefinitionId building) => BuildGrid.FootprintOf(Match.Definitions.GetBuilding(building), BuildRotation.Deg0);

    /// <summary>The unturned Build grid placement of <paramref name="building"/> whose footprint centre is nearest <paramref name="point"/>.</summary>
    public BuildPlacement GridPlacementNear(DefinitionId building, Vector3 point) =>
        Match.BuildGrid.Near(Match.Definitions.GetBuilding(building), point);

    public bool IsHq(BuildingState building) => Match.Definitions.GetBuilding(building.Definition).IsHq;

    /// <summary>True for a building that defends itself, such as a Turret.</summary>
    public bool IsDefensive(BuildingState building) => Match.Definitions.GetBuilding(building.Definition).WeaponDamage > 0;

    public bool IsResourceStation(BuildingState building) => StationGoodOf(building) != null;

    public bool IsFactory(BuildingState building)
    {
        BuildingRecord record = Match.Definitions.GetBuilding(building.Definition);
        return record.IsAutomaticFactory || record.IsRobotFactory;
    }

    /// <summary>The Raw resource <paramref name="building"/> gathers as a Resource Station; null when it is not one.</summary>
    public DefinitionId? StationGoodOf(BuildingState building) => Match.Definitions.GetBuilding(building.Definition).StationGood;

    public RobotState? Robot(EntityId id) => Match.TryGetRobot(id, out RobotState robot) ? robot : null;

    public BuildingState? Building(EntityId id) => !id.IsNone && Match.TryGetBuilding(id, out BuildingState building) ? building : null;

    public bool IsLive(EntityId robot) => Robot(robot) is { IsAlive: true };

    public bool IsVisible(EntityId entity) => Match.Fog.IsVisibleTo(Side, entity);

    // --- Orders -------------------------------------------------------------------------------

    public OrderOutcome Submit(MatchOrder order)
    {
        OrderOutcome outcome = Sink.Submit(Side, order);
        if (order.Kind is MatchOrderKind.PlaceBuilding or MatchOrderKind.Deconstruct)
        {
            // A new Construction site joins the Side's buildings at once, as in the views.
            Refresh();
        }

        return outcome;
    }

    public OrderOutcome Move(IReadOnlyList<EntityId> robots, Vector3 point, float stoppingDistance) =>
        Submit(MatchOrder.GroupMove(MatchOrderKind.Move, Side, Ids(robots), point, -1f, stoppingDistance));

    public OrderOutcome Move(EntityId robot, Vector3 point, float stoppingDistance) =>
        Submit(MatchOrder.GroupMove(MatchOrderKind.Move, Side, One(robot), point, -1f, stoppingDistance));

    public OrderOutcome AttackMove(IReadOnlyList<EntityId> robots, Vector3 point, float stoppingDistance) =>
        Submit(MatchOrder.GroupMove(MatchOrderKind.AttackMove, Side, Ids(robots), point, -1f, stoppingDistance));

    public OrderOutcome ForRobot(MatchOrderKind kind, EntityId robot, EntityId target) =>
        Submit(MatchOrder.ForRobots(kind, Side, One(robot), target));

    public OrderOutcome ForRobots(MatchOrderKind kind, IReadOnlyList<EntityId> robots, EntityId target) =>
        Submit(MatchOrder.ForRobots(kind, Side, Ids(robots), target));

    public OrderOutcome SetAutoRearm(IReadOnlyList<EntityId> robots) => Submit(MatchOrder.SetAutoRearm(Side, Ids(robots), true));

    public OrderOutcome PlaceBuilding(DefinitionId building, BuildPlacement placement) =>
        Submit(MatchOrder.PlaceBuilding(Side, building, placement));

    public OrderOutcome EnqueueRobot(BuildingState factory, DefinitionId robot) =>
        Submit(MatchOrder.EnqueueRobot(Side, factory.Id, robot));

    public OrderOutcome Deconstruct(BuildingState building) =>
        Submit(MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, Side, building.Id));

    public PlacementCheck CheckPlacement(DefinitionId building, BuildPlacement placement) => Match.CheckPlacement(Side, building, placement);

    private static EntityId[] One(EntityId robot) => [robot];

    /// <summary>A copy of <paramref name="robots"/>: an order keeps its own list.</summary>
    private static EntityId[] Ids(IReadOnlyList<EntityId> robots) => [.. robots];

    // --- Ground paths -------------------------------------------------------------------------

    /// <summary>Ground-path metres from <paramref name="hq"/> to <paramref name="point"/>; infinite when no path reaches it.</summary>
    public float FromHq(BuildingState hq, Vector3 point) => _paths.FromHq(Match, hq, point);

    /// <summary>Ground-path metres from <paramref name="hq"/> to where a Worker stands to use a footprint at <paramref name="center"/>.</summary>
    public float ApproachFromHq(BuildingState hq, Vector3 center, Vector2 footprint) =>
        _paths.ApproachFromHq(Match, hq, center, footprint, Roster.WorkerInteractionReach);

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

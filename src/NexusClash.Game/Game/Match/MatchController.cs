using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots;
using NexusClash.Entities;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Bot;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.World;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Replays;

namespace NexusClash.Match;

/// <summary>
/// The thin adapter between Godot and the match (ADR 0011): it builds the match from its config,
/// drives the real-time clock that runs the <see cref="Simulation.Runner.MatchRunner"/>, feeds it
/// tagged orders from input and LAN, and passes the outcomes and the local viewer's
/// <see cref="MatchView"/> on. Drawing lives in the view syncs: <see cref="HostViewSync"/> where the
/// match runs here, <see cref="GuestViewSync"/> on a LAN Guest; both fill <see cref="MatchViewNodes"/>.
/// </summary>
public sealed partial class MatchController : Node
{
    public const string GroupName = "match_controller";

    [Export] private FogOfWarSystem? _fogOfWar;
    [Export] private LanMatchSync? _lanSync;

    private MatchConfig? _config;
    private LanSession? _subscribedLanSession;
    private bool _botEnabledForMatch = true;
    private GeneratedMap? _map;

    private readonly Dictionary<SideId, MatchBot> _seatedBots = new();
    private readonly MatchViewNodes _nodes;
    private HostViewSync? _hostViews;
    private GuestViewSync? _guestViews;
    private bool _initialized;
    private string _interruptedReason = string.Empty;
    private SideId? _localSideOverride;

    public MatchController()
    {
        _nodes = new MatchViewNodes(this);
    }

    public event Action<MatchResult>? MatchEnded;
    /// <summary>An HQ of a Side the local viewer is Team with was hit: its Side, the HQ and the damage.</summary>
    public event Action<SideId, EntityId, int>? HqDamaged;
    public event Action<CombatRobotLogic, string>? CombatRobotStoppedWithNote;
    internal void NotifyCombatRobotStoppedWithNote(CombatRobotLogic combat, string note) => CombatRobotStoppedWithNote?.Invoke(combat, note);

    /// <summary>The match config: the one <see cref="ConfigureReferences"/> gave, else the default rules'.</summary>
    public MatchConfig Config => _config ??= MatchConfig.LoadDefault();
    public FogOfWarSystem? FogOfWar => _fogOfWar;
    public LanMatchSync? LanSync => _lanSync;
    public Building? PlayerHq => GetHq(SideId.Cyan);
    public Building? OrangeHq => GetHq(SideId.Orange);
    /// <summary>The LAN session this match runs in; none while playing a Replay, which runs alone.</summary>
    /// <summary>True on a LAN Guest, whose match only shows the Host's replicated state.</summary>
    internal bool IsLanGuestView => ActiveLanSession?.IsLanGuest ?? false;

    private LanSession? ActiveLanSession => _recordedOrders != null ? null : _subscribedLanSession ?? LanSession.From(this);
    /// <summary>The Side the local player sees the match as: the Seat they hold (or held), or Cyan while spectating from the start.</summary>
    public SideId LocalSide => ActiveLanSession != null && ActiveLanSession.IsLanMatch
        ? ActiveLanSession.LocalSide
        : _localSideOverride ?? _config?.Seats.HostSide ?? SideId.Cyan;
    /// <summary>The HQ of the Side the local player controls, or null while spectating.</summary>
    public Building? LocalHq => IsSpectating ? null : GetHq(LocalSide);

    /// <summary>
    /// True when the local player controls no Side: the Host of a match with a Bot in every Seat, or
    /// a player whose Side is Defeated. Orders and building placement are refused while spectating.
    /// </summary>
    public bool IsSpectating => !HoldsSeat || IsDefeated(LocalSide);

    /// <summary>True when the local player holds a Seat (a Side), Defeated or not.</summary>
    public bool HoldsSeat => ActiveLanSession != null && ActiveLanSession.IsLanMatch
        ? ActiveLanSession.LocalSeat != null
        : _config == null || _config.Seats.HostSide != null || _localSideOverride != null;

    /// <summary>The Side the local player gives orders to, or null while spectating.</summary>
    public SideId? ControlledSide => IsSpectating ? null : LocalSide;

    /// <summary>The Bot playing <paramref name="side"/>'s Seat, or null when no Bot plays it.</summary>
    public MatchBot? BotFor(SideId side) => _seatedBots.GetValueOrDefault(side);

    /// <summary>
    /// The HQ <paramref name="side"/> started with: the view of the match's starting HQ of the Side,
    /// or the scene HQ given before the match initialized.
    /// </summary>
    public Building? GetHq(SideId side)
    {
        if (_simulation != null)
        {
            EntityId id = _simulation.StartingHqOf(side);
            if (!id.IsNone && _nodes.Entities.TryGetBuilding(id, out Building? hq))
            {
                return hq;
            }
        }

        return _nodes.SceneHqs.GetValueOrDefault(side);
    }

    public Node3D? BuildingsContainer => _nodes.BuildingsContainer;
    public Node3D? DepositsContainer => _nodes.DepositsContainer;
    public Node3D? RobotsContainer => _nodes.RobotsContainer;
    public bool IsInitialized => _initialized;

    /// <summary>What the match's end means for the local Seat (or Spectator): None until it ends.</summary>
    public MatchResult Result => _interrupted ? MatchResult.Interrupted : MatchResults.For(Outcome, HoldsSeat ? LocalSide : null, Format);

    /// <summary>Why the match ended; None before the end and for an Interrupted match.</summary>
    public MatchEndReason EndReason => _interrupted ? MatchEndReason.None : Outcome.EndReason;
    public string InterruptedReason => _interruptedReason;

    /// <summary>True once the match is over or the session Interrupted it.</summary>
    public bool HasMatchEnded => _interrupted || Outcome.IsOver;
    public IReadOnlyList<Deposit> Deposits => _nodes.Deposits;

    /// <summary>The match RNG for gameplay draws: the simulation's, seeded from the Map seed when the match initializes.</summary>
    public MatchRandom Random => _simulation?.Random ?? new MatchRandom(0);

    /// <summary>The generated Map this match is played on: terrain, HQ positions and Clusters.</summary>
    public GeneratedMap? Map => _map;

    /// <summary>Width (X) and Depth (Z) of the Map's bounds in metres, centred on the origin.</summary>
    public Vector2 MapSize => _map != null ? _map.Size.ToGodot() : new Vector2(MatchSettings.Default.Map.Width, MatchSettings.Default.Map.EffectiveDepth);

    /// <summary>True when every cell under the XZ rectangle is walkable ground inside the Map outline.</summary>
    public bool IsAreaInsideMap(Vector3 center, float halfX, float halfZ)
    {
        return _map == null || _map.Terrain.IsAreaWalkable(center.ToNumerics(), halfX, halfZ);
    }

    /// <summary>Ground height of the Map at <paramref name="world"/>'s X and Z (0 without a Map).</summary>
    public float GroundHeightAt(Vector3 world) => _map?.Terrain.HeightAt(world.ToNumerics()) ?? 0f;

    /// <summary><paramref name="world"/> moved up or down onto the Map's ground.</summary>
    public Vector3 OnGround(Vector3 world) => new(world.X, GroundHeightAt(world), world.Z);

    /// <summary>Has <paramref name="robot"/> follow the Map's ground as it moves.</summary>
    public void KeepOnGround(Robot robot)
    {
        if (robot.Mover != null)
        {
            robot.Mover.GroundHeight = GroundHeightAt;
        }
    }

    public int CountDepositsInRange(Vector3 center, RawResourceType resourceType, float range) =>
        _nodes.CountDepositsInRange(center, resourceType, range);

    public int CountDepositsServing(Building? station)
    {
        if (station == null || !station.TryGetStationResourceType(out RawResourceType resourceType))
        {
            return 0;
        }

        Vector3 center = station.IsInsideTree() ? station.GlobalPosition : station.Position;
        return CountDepositsInRange(center, resourceType, ResourceStationDepositRange);
    }

    public void ConfigureReferences(
        MatchConfig? matchConfig,
        Building? playerHqBuilding,
        Building? orangeHqBuilding,
        Node3D? buildingsRoot,
        Node3D? depositsRoot,
        Node3D? robotsRoot,
        GeneratedMap? generatedMap = null,
        FogOfWarSystem? fogOfWarSystem = null)
    {
        _config = matchConfig ?? MatchConfig.LoadDefault();
        _fogOfWar = fogOfWarSystem ?? _fogOfWar;
        _nodes.SceneHqs.Clear();
        if (playerHqBuilding != null)
        {
            _nodes.SceneHqs[SideId.Cyan] = playerHqBuilding;
        }

        if (orangeHqBuilding != null)
        {
            _nodes.SceneHqs[SideId.Orange] = orangeHqBuilding;
        }

        _nodes.BuildingsContainer = buildingsRoot;
        _nodes.DepositsContainer = depositsRoot;
        _nodes.RobotsContainer = robotsRoot;
        _map = generatedMap;
        _pathfinder = generatedMap != null ? CreatePathfinder(generatedMap.Terrain) : null;
    }

    /// <summary>Optional test hook to clone a cached base pathfinder for a terrain; null in normal runs.</summary>
    internal static System.Func<MapTerrain, DotRecastPathfinder>? PathfinderFactoryOverride { get; set; }

    private static DotRecastPathfinder CreatePathfinder(MapTerrain terrain) =>
        PathfinderFactoryOverride != null ? PathfinderFactoryOverride(terrain) : new DotRecastPathfinder(terrain);

    /// <summary>Sets the scene HQ of <paramref name="side"/>, for Sides after Orange; call after <see cref="ConfigureReferences"/>.</summary>
    public void ConfigureHq(SideId side, Building hq)
    {
        _nodes.SceneHqs[side] = hq;
    }

    public void SetLocalSide(SideId side)
    {
        _localSideOverride = side;
    }

    /// <summary>True while the match's seated Bots play.</summary>
    public bool IsBotEnabled => _botEnabledForMatch;

    public void SetBotEnabled(bool enabled)
    {
        _botEnabledForMatch = enabled;
        foreach (MatchBot bot in _seatedBots.Values)
        {
            bot.Enabled = enabled;
        }
    }

    public override void _EnterTree()
    {
        if (!IsInGroup(GroupName))
        {
            AddToGroup(GroupName);
        }
    }

    public override void _ExitTree()
    {
        UnsubscribeLanSession();
    }

    public SideState GetSide(SideId side)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        return _nodes.Sides[side];
    }

    /// <summary>
    /// The only door to every Side's Goods (the simulation's logistics): charges, deposits and what
    /// is available, each at a building or location. A LAN Guest runs no match, so it has none.
    /// </summary>
    public ILogistics Goods
    {
        get
        {
            if (!_initialized)
            {
                InitializeMatch();
            }

            return _simulation?.Goods ?? throw new InvalidOperationException("A LAN Guest runs no match: its Goods are in its view.");
        }
    }

    /// <summary>
    /// Everything <paramref name="side"/> holds, side-wide. Where no match runs (a LAN Guest), what
    /// the last view shows of it: its own Side's, nothing of another's.
    /// </summary>
    public GoodAmounts GoodsOf(SideId side)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        return _simulation != null
            ? _simulation.Goods.Available(side, GoodsContext.SideWide)
            : _lastView?.SideOf(side)?.Goods ?? default;
    }

    /// <summary>What <paramref name="side"/> may spend at <paramref name="context"/>; side-wide from the last view where no match runs.</summary>
    public GoodAmounts GoodsAt(SideId side, GoodsContext context) =>
        _simulation != null ? _simulation.Goods.Available(side, context) : GoodsOf(side);

    public IReadOnlyList<Robot> GetRobots(SideId side)
    {
        return GetSide(side).Robots;
    }

    public IReadOnlyList<Building> GetBuildings(SideId side)
    {
        return GetSide(side).Buildings;
    }

    public void RegisterBuilding(Building? building)
    {
        if (building == null)
        {
            return;
        }

        GetSide(building.Side);
        _hostViews?.Bind(building);
        _nodes.List(building);
        GetSide(building.Side).RegisterBuilding(building);
        if (building.IsHq)
        {
            _hostViews?.RegisterHq(building);
        }

        if (_fogOfWar != null && _fogOfWar.IsInitialized)
        {
            SideId local = LocalSide;
            bool visible = AreAllies(building.Side, local) || _fogOfWar.IsFullMapRevealEnabled
                || _fogOfWar.IsEntityVisibleTo(local, building);
            building.SetVisibleToPlayer(visible);
        }

        // It draws what the view shows of it from now on.
        RefreshViewBetweenTicks();
    }

    public void UnregisterBuilding(Building? building)
    {
        if (building == null || !_nodes.Sides.TryGetValue(building.Side, out SideState? side))
        {
            return;
        }

        _nodes.Entities.Remove(building);
        side.UnregisterBuilding(building);
    }

    public void RegisterRobot(Robot? robot)
    {
        if (robot == null)
        {
            return;
        }

        KeepOnGround(robot);
        _hostViews?.Bind(robot);
        _nodes.List(robot);
        GetSide(robot.Side).RegisterRobot(robot);
    }

    public void UnregisterRobot(Robot? robot)
    {
        if (robot == null || !_nodes.Sides.TryGetValue(robot.Side, out SideState? side))
        {
            return;
        }

        _nodes.Entities.Remove(robot);
        side.UnregisterRobot(robot);
    }

    /// <summary>The live node drawing Robot <paramref name="id"/>.</summary>
    public bool TryGetRobot(EntityId id, [NotNullWhen(true)] out Robot? robot) => _nodes.Entities.TryGetRobot(id, out robot);

    /// <summary>The live node drawing building <paramref name="id"/>.</summary>
    public bool TryGetBuilding(EntityId id, [NotNullWhen(true)] out Building? building) => _nodes.Entities.TryGetBuilding(id, out building);

    /// <summary>The live node drawing Deposit <paramref name="id"/>.</summary>
    public bool TryGetDeposit(EntityId id, [NotNullWhen(true)] out Deposit? deposit) => _nodes.Entities.TryGetDeposit(id, out deposit);

    /// <summary>The live node drawing Robot or building <paramref name="id"/>.</summary>
    public bool TryGetEntity(EntityId id, [NotNullWhen(true)] out SideEntity? entity) => _nodes.Entities.TryGetEntity(id, out entity);

    /// <summary>
    /// Spawns a <paramref name="type"/> of <paramref name="side"/> and returns its node. The views
    /// draw only what the local viewer sees, so a Robot spawned out of its sight loses the node at
    /// once: stage one by id with <see cref="MatchStaging.SpawnRobot"/>.
    /// </summary>
    public Robot SpawnRobot(
        SideId side,
        DefinitionId type,
        Vector3 worldPosition,
        float yawRadians = 0f,
        bool registerImmediately = true)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        Robot robot = MatchSetup.SpawnRobot(this, _nodes, _fogOfWar, side, type, worldPosition, yawRadians, registerImmediately);
        // A Robot staged between ticks sees and is seen at once.
        if (_inTick || _simulation == null)
        {
            RefreshViewBetweenTicks();
        }
        else
        {
            RedrawStaged();
        }

        return robot;
    }

    /// <summary>
    /// Places <paramref name="type"/> for <paramref name="side"/> through the order path and runs the
    /// tick it applies in: staging and tests, which want the site at once.
    /// </summary>
    public bool TryPlaceBuilding(
        SideId side,
        DefinitionId type,
        Vector3 worldPosition,
        [NotNullWhen(true)] out Building? placedBuilding,
        out PlacementValidationResult validation)
    {
        placedBuilding = null;
        EntityId created = EntityId.None;
        if (!BuildingPlacementService.TryPlaceBuilding(side, side, type, worldPosition, out validation, this, outcome => created = outcome.Created))
        {
            return false;
        }

        RunTicks(1);
        return !created.IsNone && TryGetBuilding(created, out placedBuilding);
    }

    public void InitializeMatch()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _interrupted = false;
        _interruptedReason = string.Empty;
        _nodes.Entities.Clear();
        Definitions = Config.BuildDefinitions();

        LanSession? lan = ActiveLanSession;
        if (lan != null && lan.IsLanGuest)
        {
            // A LAN Guest runs no simulation: it draws the views the Host sends.
            InitializeAsLanGuest();
            return;
        }

        CreateSimulation();
        _hostViews = new HostViewSync(this, _nodes, _simulation!);

        foreach (SideId side in Sides)
        {
            _nodes.Sides[side] = new SideState(side);
        }

        foreach (SideId side in Sides)
        {
            ConfigureAndRegisterHq(GetHq(side), side);
        }

        MatchSetup.SpawnDeposits(_simulation!, _map, Config, _nodes);

        // The opening Workers the match made get their nodes from the first view (RefreshView).
        _fogOfWar?.SetLanMatch(lan != null && lan.IsLanMatch);
        _fogOfWar?.Initialize(this);

        // Bots play the Bot Seats; over LAN the Guests hold the Guest Seats or spectate.
        MatchSetup.SeatBots(Config.Seats, _botEnabledForMatch, _seatedBots);
        CreateRunner();
        if (lan != null && lan.IsLanHost)
        {
            EnsureLanSync();
            SubscribeLanSession();
        }

        RefreshView();
    }

    private void ConfigureAndRegisterHq(Building? hq, SideId side)
    {
        if (hq == null)
        {
            return;
        }

        hq.ConfigureBuilding(side, Config.Buildings.Hq.DefinitionId, hq.FootprintSize, Config);
        _hostViews!.Bind(hq);
        _nodes.List(hq);
        _nodes.Sides[side].RegisterBuilding(hq);
    }
}

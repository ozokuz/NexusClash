using NexusClash.Simulation;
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
using NexusClash.Systems.Bot;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.World;
using NexusClash.Simulation.Victory;

namespace NexusClash.Match;

/// <summary>
/// Port of Unity's MatchController (Slice 1: match setup, HQ registration, opening roster,
/// robot spawning, and navigation sync, see MatchController.Navigation.cs).
/// </summary>
public sealed partial class MatchController : Node
{
    public const string GroupName = "match_controller";

    [Export] private FogOfWarSystem? _fogOfWar;
    [Export] private BotController? _botController;
    [Export] private LanMatchSync? _lanSync;

    private MatchConfig? _config;
    private LanSession? _subscribedLanSession;
    private bool _botEnabledForMatch = true;
    private readonly Dictionary<SideId, Building> _hqs = new();
    private Node3D? _buildingsContainer;
    private Node3D? _depositsContainer;
    private Node3D? _robotsContainer;
    private GeneratedMap? _map;

    private readonly Dictionary<SideId, SideState> _sides = new();
    private readonly Dictionary<SideId, BotController> _seatedBots = new();
    private readonly List<Deposit> _deposits = new();
    private readonly MatchNetIdRegistry _netIds = new();
    private bool _initialized;
    private string _interruptedReason = string.Empty;
    private SideId? _localSideOverride;
    private MatchRandom _random = new(0);

    public event Action<MatchResult>? MatchEnded;
    public event Action<Building, int>? HqDamaged;
    public event Action<CombatRobotLogic, string>? CombatRobotStoppedWithNote;
    internal void NotifyCombatRobotStoppedWithNote(CombatRobotLogic combat, string note) => CombatRobotStoppedWithNote?.Invoke(combat, note);

    public MatchConfig? Config => _config;
    public FogOfWarSystem? FogOfWar => _fogOfWar;
    public BotController? BotController => _botController;
    public LanMatchSync? LanSync => _lanSync;
    public Building? PlayerHq => GetHq(SideId.Cyan);
    public Building? OrangeHq => GetHq(SideId.Orange);
    /// <summary>The LAN session this match runs in; none while playing a Replay, which runs alone.</summary>
    private LanSession? ActiveLanSession => _orderFeed != null ? null : _subscribedLanSession ?? LanSession.From(this);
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
    public BotController? BotFor(SideId side) => _seatedBots.GetValueOrDefault(side);

    /// <summary>
    /// The HQ <paramref name="side"/> started with: the view of the match's starting HQ of the Side,
    /// or the scene HQ given before the match initialized.
    /// </summary>
    public Building? GetHq(SideId side)
    {
        if (_simulation != null)
        {
            EntityId id = _simulation.StartingHqOf(side);
            if (!id.IsNone && _netIds.TryGetBuilding(id.Value, out Building? hq) && hq != null)
            {
                return hq;
            }
        }

        return _hqs.GetValueOrDefault(side);
    }

    public Node3D? BuildingsContainer => _buildingsContainer;
    public Node3D? DepositsContainer => _depositsContainer;
    public Node3D? RobotsContainer => _robotsContainer;
    public bool IsInitialized => _initialized;

    /// <summary>What the match's end means for the local Seat (or Spectator): None until it ends.</summary>
    public MatchResult Result => _interrupted ? MatchResult.Interrupted : MatchResults.For(Outcome, HoldsSeat ? LocalSide : null, Format);

    /// <summary>Why the match ended; None before the end and for an Interrupted match.</summary>
    public MatchEndReason EndReason => _interrupted ? MatchEndReason.None : Outcome.EndReason;
    public string InterruptedReason => _interruptedReason;

    /// <summary>True once the match is over or the session Interrupted it.</summary>
    public bool HasMatchEnded => _interrupted || Outcome.IsOver;
    public IReadOnlyList<Deposit> Deposits => _deposits;

    /// <summary>The match RNG for gameplay draws: the simulation's, seeded from the Map seed when the match initializes.</summary>
    public MatchRandom Random => _random;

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
            robot.Mover.Pathfinder = _pathfinder;
        }
    }

    public int CountDepositsInRange(Vector3 center, RawResourceType resourceType, float range)
    {
        float rangeSqr = range * range;
        int count = 0;
        for (int i = 0; i < _deposits.Count; i++)
        {
            Deposit d = _deposits[i];
            if (d == null || !GodotObject.IsInstanceValid(d) || d.IsDepleted || !d.Visible || d.ResourceType != resourceType)
            {
                continue;
            }

            Vector3 pos = d.IsInsideTree() ? d.GlobalPosition : d.Position;
            Vector3 delta = pos - center;
            delta.Y = 0f;
            if (delta.LengthSquared() <= rangeSqr)
            {
                count++;
            }
        }

        return count;
    }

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
        FogOfWarSystem? fogOfWarSystem = null,
        BotController? boundBotController = null)
    {
        _config = matchConfig ?? MatchConfig.LoadDefault();
        _fogOfWar = fogOfWarSystem ?? _fogOfWar;
        _botController = boundBotController ?? _botController;
        _hqs.Clear();
        if (playerHqBuilding != null)
        {
            _hqs[SideId.Cyan] = playerHqBuilding;
        }

        if (orangeHqBuilding != null)
        {
            _hqs[SideId.Orange] = orangeHqBuilding;
        }

        _buildingsContainer = buildingsRoot;
        _depositsContainer = depositsRoot;
        _robotsContainer = robotsRoot;
        _map = generatedMap;
        _pathfinder = generatedMap != null ? new DotRecastPathfinder(generatedMap.Terrain) : null;
        _obstacleKeys.Clear();
        _nextObstacleKey = -1;
    }

    /// <summary>Sets the scene HQ of <paramref name="side"/>, for Sides after Orange; call after <see cref="ConfigureReferences"/>.</summary>
    public void ConfigureHq(SideId side, Building hq)
    {
        _hqs[side] = hq;
    }

    public void SetLocalSide(SideId side)
    {
        _localSideOverride = side;
    }

    public void SetBotEnabled(bool enabled)
    {
        _botEnabledForMatch = enabled;
        _botController?.SetBotEnabled(enabled);
        foreach (BotController bot in _seatedBots.Values)
        {
            bot.SetBotEnabled(enabled);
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
        foreach (Building hq in _hqs.Values)
        {
            UnsubscribeHq(hq);
        }

        UnsubscribeLanSession();
    }

    public SideState GetSide(SideId side)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        return _sides[side];
    }

    /// <summary>
    /// The only door to every Side's Goods (the simulation's logistics): charges, deposits and what
    /// is available, each at a building or location.
    /// </summary>
    public ILogistics Goods
    {
        get
        {
            if (!_initialized)
            {
                InitializeMatch();
            }

            return _simulation!.Goods;
        }
    }

    /// <summary>Everything <paramref name="side"/> holds, side-wide: what the HUD and Bots read.</summary>
    public GoodAmounts GoodsOf(SideId side) => Goods.Available(side, GoodsContext.SideWide);

    /// <summary>
    /// Sets <paramref name="side"/>'s Goods outright: a LAN Guest applying the Host's snapshot, and
    /// staging for tests and screenshots. Goes away when the Guest runs the simulation (#24).
    /// </summary>
    public void OverwriteGoods(SideId side, GoodAmounts amounts)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        _simulation!.OverwriteGoods(side, amounts);
    }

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
        BindBuilding(building);
        _netIds.AssignBuildingNetIdIfNeeded(building);
        GetSide(building.Side).RegisterBuilding(building);
        if (building.Type == BuildingType.HQ)
        {
            RegisterHq(building);
        }

        if (_fogOfWar != null && _fogOfWar.IsInitialized)
        {
            SideId local = LocalSide;
            bool visible = AreAllies(building.Side, local) || _fogOfWar.IsFullMapRevealEnabled
                || _fogOfWar.IsEntityVisibleTo(local, building);
            building.SetVisibleToPlayer(visible);
        }
    }

    public void UnregisterBuilding(Building? building)
    {
        if (building == null || !_sides.TryGetValue(building.Side, out SideState? side))
        {
            return;
        }

        _netIds.UnregisterBuildingIfMatches(building);
        side.UnregisterBuilding(building);
    }

    public void RegisterRobot(Robot? robot)
    {
        if (robot == null)
        {
            return;
        }

        KeepOnGround(robot);
        BindRobot(robot);
        _netIds.AssignRobotNetIdIfNeeded(robot);
        GetSide(robot.Side).RegisterRobot(robot);
    }

    public void UnregisterRobot(Robot? robot)
    {
        if (robot == null || !_sides.TryGetValue(robot.Side, out SideState? side))
        {
            return;
        }

        _netIds.UnregisterRobotIfMatches(robot);
        side.UnregisterRobot(robot);
        RemoveRobotOf(robot);
    }

    public bool TryGetRobotByNetId(int netId, out Robot? robot)
    {
        return _netIds.TryGetRobot(netId, out robot);
    }

    public bool TryGetBuildingByNetId(int netId, out Building? building)
    {
        return _netIds.TryGetBuilding(netId, out building);
    }

    public bool TryGetDepositByNetId(int netId, out Deposit? deposit)
    {
        return _netIds.TryGetDeposit(netId, out deposit);
    }

    public bool TryGetEntityByNetId(int netId, out SideEntity? entity)
    {
        return _netIds.TryGetEntity(netId, out entity);
    }

    public Robot SpawnRobot(
        SideId side,
        RobotType type,
        Vector3 worldPosition,
        float yawRadians = 0f,
        bool registerImmediately = true)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        Robot robot = MatchSetup.SpawnRobot(
            this, _netIds, _sides, _config, _robotsContainer, _fogOfWar, side, type, worldPosition, yawRadians, registerImmediately);
        RefreshViewBetweenTicks();
        return robot;
    }

    internal Robot SpawnReplicatedRobotProxy(int netId, SideId side, RobotType type, Vector3 worldPosition, float yawRadians)
    {
        if (!_initialized)
        {
            InitializeMatch();
        }

        return MatchReplicationProxy.SpawnRobotProxy(
            this, _netIds, _sides, _config, _robotsContainer, _fogOfWar, netId, side, type, worldPosition, yawRadians);
    }

    internal void DespawnReplicatedRobotProxy(int netId)
    {
        MatchReplicationProxy.DespawnRobotProxy(_netIds, _sides, netId);
    }

    internal void CollectRobotNetIdsNotIn(HashSet<int> keepIds, List<int> outRemove)
    {
        _netIds.CollectRobotNetIdsNotIn(keepIds, outRemove);
    }

    internal void ApplyReplicatedBuildingProxy(LanBuildingState state)
    {
        MatchReplicationProxy.ApplyBuildingProxy(this, _netIds, _sides, _config, _hqs, _buildingsContainer, state);
    }

    internal void DespawnOrHideReplicatedBuildingProxy(int netId)
    {
        MatchReplicationProxy.DespawnOrHideBuildingProxy(_netIds, _sides, netId);
    }

    internal void CollectBuildingNetIdsNotIn(HashSet<int> keepIds, List<int> outRemove)
    {
        _netIds.CollectBuildingNetIdsNotIn(keepIds, outRemove);
    }

    internal void ApplyReplicatedDepositProxy(LanDepositState state)
    {
        MatchReplicationProxy.ApplyDepositProxy(this, _netIds, _config, _deposits, ref _depositsContainer, _fogOfWar, state);
    }

    public bool TryPlaceBuilding(
        SideId side,
        BuildingType type,
        Vector3 worldPosition,
        [NotNullWhen(true)] out Building? placedBuilding,
        out PlacementValidationResult validation)
    {
        bool placed = BuildingPlacementService.TryPlaceBuilding(side, type, worldPosition, out placedBuilding, out validation, this);
        RefreshViewBetweenTicks();
        return placed;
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
        _netIds.Reset();
        _config ??= MatchConfig.LoadDefault();
        Definitions = _config.BuildDefinitions();

        LanSession? lan = ActiveLanSession;
        CreateSimulation(lanGuest: lan != null && lan.IsLanGuest);
        if (lan != null && lan.IsLanGuest)
        {
            InitializeAsLanGuest();
            return;
        }

        foreach (SideId side in Sides)
        {
            _sides[side] = new SideState(side, _simulation);
        }

        foreach (SideId side in Sides)
        {
            ConfigureAndRegisterHq(GetHq(side), side);
        }

        // The match put the HQ footprints in under their ids: drop the scene's copies.
        SyncNavigation();

        SpawnDeposits();

        foreach (SideId side in Sides)
        {
            SpawnOpeningWorkers(side, GetHq(side));
        }

        _fogOfWar?.SetLanMatch(lan != null && lan.IsLanMatch);
        _fogOfWar?.Initialize(this);

        // Bots play the Bot Seats; over LAN the Guests hold the Guest Seats or spectate.
        MatchSetup.SeatBots(this, _config.Seats, _botController, _botEnabledForMatch, _seatedBots);
        if (lan != null && lan.IsLanHost)
        {
            EnsureLanSync();
            SubscribeLanSession();
        }

        RefreshView();
    }

    public void NotifyReplicatedHqDamaged(SideId side, int amount)
    {
        if (HasMatchEnded)
        {
            return;
        }

        Building? hq = GetHq(side);
        if (hq != null)
        {
            HqDamaged?.Invoke(hq, amount);
        }
    }

    private void ConfigureAndRegisterHq(Building? hq, SideId side)
    {
        if (hq == null)
        {
            return;
        }

        hq.ConfigureBuilding(side, BuildingType.HQ, hq.FootprintSize, _config);
        BindBuilding(hq);
        _netIds.AssignBuildingNetIdIfNeeded(hq);
        _sides[side].RegisterBuilding(hq);
        SubscribeHq(hq);
    }

    private void SubscribeHq(Building? hq)
    {
        if (hq == null)
        {
            return;
        }

        hq.Damaged -= HandleHqDamaged;
        hq.Died -= HandleHqDied;
        hq.Destroyed -= HandleHqRemoved;
        hq.Damaged += HandleHqDamaged;
        hq.Died += HandleHqDied;
        hq.Destroyed += HandleHqRemoved;
    }

    private void UnsubscribeHq(Building? hq)
    {
        if (hq == null)
        {
            return;
        }

        hq.Damaged -= HandleHqDamaged;
        hq.Died -= HandleHqDied;
        hq.Destroyed -= HandleHqRemoved;
    }

    private void HandleHqDamaged(SideEntity entity, int amount)
    {
        if (HasMatchEnded || entity is not Building hq)
        {
            return;
        }

        HqDamaged?.Invoke(hq, amount);
    }

    private void StopAllRobotsOnMatchEnd()
    {
        MatchSetup.StopAllRobots(_sides);
    }

    private void SpawnOpeningWorkers(SideId side, Building? hq)
    {
        MatchSetup.SpawnOpeningWorkers(this, _config, side, hq);
    }

    private void SpawnDeposits()
    {
        MatchSetup.SpawnDeposits(
            this, _simulation!, _map, _config, _netIds, _deposits, ref _depositsContainer, HandleDepositDepleted);
    }

    private void HandleDepositDepleted(Deposit deposit)
    {
        SyncNavigation();
    }
}

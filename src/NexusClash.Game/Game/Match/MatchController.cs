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
using NexusClash.Systems.Bot;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.World;
using NexusClash.World.MapGeneration;

namespace NexusClash.Match;

/// <summary>
/// Port of Unity's MatchController (Slice 1: match setup, HQ registration, opening roster,
/// robot spawning, and synchronous navigation rebake helper).
/// </summary>
public sealed partial class MatchController : Node
{
    public const string GroupName = "match_controller";
    public const int PlayerHqNetId = 1;
    public const int OrangeHqNetId = 2;

    /// <summary>The fixed net ID of <paramref name="side"/>'s HQ, the same on Host and Guest: its Seat number, 1 to 4.</summary>
    public static int HqNetId(SideId side) => (int)side + 1;

    [Export] private FogOfWarSystem? fogOfWar;
    [Export] private BotController? botController;
    [Export] private LanMatchSync? lanSync;

    private MatchConfig? config;
    private NavigationRegion3D? navigationRegion;
    private LanSession? subscribedLanSession;
    private bool botEnabledForMatch = true;
    private readonly Dictionary<SideId, Building> hqs = new();
    private Node3D? buildingsContainer;
    private Node3D? depositsContainer;
    private Node3D? robotsContainer;
    private GeneratedMap? map;

    private readonly Dictionary<SideId, SideState> sides = new();
    private readonly Dictionary<SideId, BotController> seatedBots = new();
    private readonly List<Deposit> deposits = new();
    private readonly MatchNetIdRegistry netIds = new();
    private bool initialized;
    private MatchResult result = MatchResult.None;
    private SideId? winningSide;
    private MatchEndReason endReason = MatchEndReason.None;
    private string interruptedReason = string.Empty;
    private SideId? localSideOverride;
    private MatchRandom random = new(0);
    private readonly System.Random cosmeticRandom = new();

    public event Action<MatchResult>? MatchEnded;
    public event Action<Building, int>? HqDamaged;
    public event Action<CombatRobotLogic, string>? CombatRobotStoppedWithNote;
    internal void NotifyCombatRobotStoppedWithNote(CombatRobotLogic combat, string note) => CombatRobotStoppedWithNote?.Invoke(combat, note);

    public MatchConfig? Config => config;
    public NavigationRegion3D? NavigationRegion => navigationRegion;
    public FogOfWarSystem? FogOfWar => fogOfWar;
    public BotController? BotController => botController;
    public LanMatchSync? LanSync => lanSync;
    public Building? PlayerHq => GetHq(SideId.Cyan);
    public Building? OrangeHq => GetHq(SideId.Orange);
    /// <summary>The LAN session this match runs in; none while playing a Replay, which runs alone.</summary>
    private LanSession? ActiveLanSession => orderFeed != null ? null : subscribedLanSession ?? LanSession.From(this);
    /// <summary>The Side the local player sees the match as: the Seat they hold (or held), or Cyan while spectating from the start.</summary>
    public SideId LocalSide => ActiveLanSession != null && ActiveLanSession.IsLanMatch
        ? ActiveLanSession.LocalSide
        : localSideOverride ?? config?.Seats.HostSide ?? SideId.Cyan;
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
        : config == null || config.Seats.HostSide != null || localSideOverride != null;

    /// <summary>The Side the local player gives orders to, or null while spectating.</summary>
    public SideId? ControlledSide => IsSpectating ? null : LocalSide;

    /// <summary>The Bot playing <paramref name="side"/>'s Seat, or null when no Bot plays it.</summary>
    public BotController? BotFor(SideId side) => seatedBots.GetValueOrDefault(side);
    public Building? GetHq(SideId side) => hqs.GetValueOrDefault(side);

    public Node3D? BuildingsContainer => buildingsContainer;
    public Node3D? DepositsContainer => depositsContainer;
    public Node3D? RobotsContainer => robotsContainer;
    public bool IsInitialized => initialized;
    public MatchResult Result => result;
    public SideId? WinningSide => winningSide;
    public MatchEndReason EndReason => endReason;
    public string InterruptedReason => interruptedReason;
    public bool HasMatchEnded => result != MatchResult.None;
    public IReadOnlyList<Deposit> Deposits => deposits;

    /// <summary>The match RNG for gameplay draws, seeded from the Map seed when the match initializes.</summary>
    public MatchRandom Random => random;

    /// <summary>Randomness for looks only, such as tracer offsets; never use it for gameplay.</summary>
    public System.Random CosmeticRandom => cosmeticRandom;

    /// <summary>The generated Map this match is played on: terrain, HQ positions and Clusters.</summary>
    public GeneratedMap? Map => map;

    /// <summary>Width (X) and Depth (Z) of the Map's bounds in metres, centred on the origin.</summary>
    public Vector2 MapSize => map != null ? map.Size : new Vector2(MatchSettings.Default.Map.Width, MatchSettings.Default.Map.EffectiveDepth);

    /// <summary>True when every cell under the XZ rectangle is walkable ground inside the Map outline.</summary>
    public bool IsAreaInsideMap(Vector3 center, float halfX, float halfZ)
    {
        return map == null || map.Terrain.IsAreaWalkable(center, halfX, halfZ);
    }

    /// <summary>Ground height of the Map at <paramref name="world"/>'s X and Z (0 without a Map).</summary>
    public float GroundHeightAt(Vector3 world) => map?.Terrain.HeightAt(world) ?? 0f;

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

    public int CountDepositsInRange(Vector3 center, RawResourceType resourceType, float range)
    {
        float rangeSqr = range * range;
        int count = 0;
        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit d = deposits[i];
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
        NavigationRegion3D? navRegion,
        Building? playerHqBuilding,
        Building? orangeHqBuilding,
        Node3D? buildingsRoot,
        Node3D? depositsRoot,
        Node3D? robotsRoot,
        GeneratedMap? generatedMap = null,
        FogOfWarSystem? fogOfWarSystem = null,
        BotController? boundBotController = null)
    {
        config = matchConfig ?? MatchConfig.LoadDefault();
        navigationRegion = navRegion;
        fogOfWar = fogOfWarSystem ?? fogOfWar;
        botController = boundBotController ?? botController;
        hqs.Clear();
        if (playerHqBuilding != null)
        {
            hqs[SideId.Cyan] = playerHqBuilding;
        }

        if (orangeHqBuilding != null)
        {
            hqs[SideId.Orange] = orangeHqBuilding;
        }

        buildingsContainer = buildingsRoot;
        depositsContainer = depositsRoot;
        robotsContainer = robotsRoot;
        map = generatedMap;
    }

    /// <summary>Sets the scene HQ of <paramref name="side"/>, for Sides after Orange; call after <see cref="ConfigureReferences"/>.</summary>
    public void ConfigureHq(SideId side, Building hq)
    {
        hqs[side] = hq;
    }

    public void SetLocalSide(SideId side)
    {
        localSideOverride = side;
    }

    public void SetBotEnabled(bool enabled)
    {
        botEnabledForMatch = enabled;
        botController?.SetBotEnabled(enabled);
        foreach (BotController bot in seatedBots.Values)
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
        foreach (Building hq in hqs.Values)
        {
            UnsubscribeHq(hq);
        }

        UnsubscribeLanSession();
    }

    public SideState GetSide(SideId side)
    {
        if (!initialized)
        {
            InitializeMatch();
        }

        return sides[side];
    }

    public Stockpile GetStockpile(SideId side)
    {
        return GetSide(side).Stockpile;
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

        netIds.AssignBuildingNetIdIfNeeded(building);
        GetSide(building.Side).RegisterBuilding(building);
        if (building.Type == BuildingType.HQ)
        {
            RegisterHq(building);
        }

        if (fogOfWar != null && fogOfWar.IsInitialized)
        {
            SideId local = LocalSide;
            bool visible = AreAllies(building.Side, local) || fogOfWar.IsFullMapRevealEnabled
                || fogOfWar.IsEntityVisibleTo(local, building);
            building.SetVisibleToPlayer(visible);
        }
    }

    public void UnregisterBuilding(Building? building)
    {
        if (building == null || !sides.TryGetValue(building.Side, out SideState? side))
        {
            return;
        }

        netIds.UnregisterBuildingIfMatches(building);
        side.UnregisterBuilding(building);
    }

    public void RegisterRobot(Robot? robot)
    {
        if (robot == null)
        {
            return;
        }

        netIds.AssignRobotNetIdIfNeeded(robot);
        KeepOnGround(robot);
        GetSide(robot.Side).RegisterRobot(robot);
    }

    public void UnregisterRobot(Robot? robot)
    {
        if (robot == null || !sides.TryGetValue(robot.Side, out SideState? side))
        {
            return;
        }

        netIds.UnregisterRobotIfMatches(robot);
        side.UnregisterRobot(robot);
    }

    public void RegisterDeposit(Deposit? deposit)
    {
        if (deposit == null)
        {
            return;
        }

        netIds.AssignDepositNetIdIfNeeded(deposit);
        if (!deposits.Contains(deposit))
        {
            deposits.Add(deposit);
            deposit.Depleted -= HandleDepositDepleted;
            deposit.Depleted += HandleDepositDepleted;
        }
    }

    public bool TryGetRobotByNetId(int netId, out Robot? robot)
    {
        return netIds.TryGetRobot(netId, out robot);
    }

    public bool TryGetBuildingByNetId(int netId, out Building? building)
    {
        return netIds.TryGetBuilding(netId, out building);
    }

    public bool TryGetDepositByNetId(int netId, out Deposit? deposit)
    {
        return netIds.TryGetDeposit(netId, out deposit);
    }

    public bool TryGetEntityByNetId(int netId, out SideEntity? entity)
    {
        return netIds.TryGetEntity(netId, out entity);
    }

    private bool deferNavigationRebake;
    private bool pendingNavigationRebake;

    /// <summary>
    /// Rebakes the navigation mesh now, so path queries see it at once; moving Robots re-path on
    /// their next movement tick.
    /// </summary>
    public void RebakeNavigationSync()
    {
        if (deferNavigationRebake)
        {
            pendingNavigationRebake = true;
            navigationVersion++;
            return;
        }

        ArenaBuilder.RebakeNavigationSync(navigationRegion);
        navigationVersion++;
    }

    internal void BeginNavigationRebakeBatch()
    {
        deferNavigationRebake = true;
    }

    internal void EndNavigationRebakeBatch()
    {
        deferNavigationRebake = false;
        if (pendingNavigationRebake)
        {
            pendingNavigationRebake = false;
            ArenaBuilder.RebakeNavigationSync(navigationRegion);
        }
    }

    public Robot SpawnRobot(
        SideId side,
        RobotType type,
        Vector3 worldPosition,
        float yawRadians = 0f,
        bool registerImmediately = true)
    {
        if (!initialized)
        {
            InitializeMatch();
        }

        return MatchSetup.SpawnRobot(
            this, netIds, sides, config, navigationRegion, robotsContainer, fogOfWar, side, type, worldPosition, yawRadians, registerImmediately);
    }

    internal Robot SpawnReplicatedRobotProxy(int netId, SideId side, RobotType type, Vector3 worldPosition, float yawRadians)
    {
        if (!initialized)
        {
            InitializeMatch();
        }

        return MatchReplicationProxy.SpawnRobotProxy(
            this, netIds, sides, config, robotsContainer, fogOfWar, netId, side, type, worldPosition, yawRadians);
    }

    internal void DespawnReplicatedRobotProxy(int netId)
    {
        MatchReplicationProxy.DespawnRobotProxy(netIds, sides, netId);
    }

    internal void CollectRobotNetIdsNotIn(HashSet<int> keepIds, List<int> outRemove)
    {
        netIds.CollectRobotNetIdsNotIn(keepIds, outRemove);
    }

    internal void ApplyReplicatedBuildingProxy(LanBuildingState state)
    {
        MatchReplicationProxy.ApplyBuildingProxy(this, netIds, sides, config, hqs, buildingsContainer, state);
    }

    internal void DespawnOrHideReplicatedBuildingProxy(int netId)
    {
        MatchReplicationProxy.DespawnOrHideBuildingProxy(netIds, sides, netId);
    }

    internal void CollectBuildingNetIdsNotIn(HashSet<int> keepIds, List<int> outRemove)
    {
        netIds.CollectBuildingNetIdsNotIn(keepIds, outRemove);
    }

    internal void ApplyReplicatedDepositProxy(LanDepositState state)
    {
        MatchReplicationProxy.ApplyDepositProxy(this, netIds, config, deposits, ref depositsContainer, fogOfWar, state);
    }

    public bool TryPlaceBuilding(
        SideId side,
        BuildingType type,
        Vector3 worldPosition,
        [NotNullWhen(true)] out Building? placedBuilding,
        out PlacementValidationResult validation)
    {
        return BuildingPlacementService.TryPlaceBuilding(side, type, worldPosition, out placedBuilding, out validation, this);
    }

    public void InitializeMatch()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        result = MatchResult.None;
        winningSide = null;
        endReason = MatchEndReason.None;
        interruptedReason = string.Empty;
        ResetDefeats();
        netIds.Reset();
        config ??= MatchConfig.LoadDefault();
        random = new MatchRandom(map?.Seed ?? config.MapSeed);

        LanSession? lan = ActiveLanSession;
        if (lan != null && lan.IsLanGuest)
        {
            InitializeAsLanGuest();
            return;
        }

        foreach (SideId side in Sides)
        {
            sides[side] = new SideState(side, config.StartingStockpile);
        }

        foreach (SideId side in Sides)
        {
            ConfigureAndRegisterHq(GetHq(side), side);
        }

        SpawnDeposits();

        foreach (SideId side in Sides)
        {
            SpawnOpeningWorkers(side, GetHq(side));
        }

        fogOfWar?.SetLanMatch(lan != null && lan.IsLanMatch);
        fogOfWar?.Initialize(this);

        // Bots play the Bot Seats; over LAN the Guests hold the Guest Seats or spectate.
        MatchSetup.SeatBots(this, config.Seats, botController, botEnabledForMatch, seatedBots);
        if (lan != null && lan.IsLanHost)
        {
            EnsureLanSync();
            SubscribeLanSession();
        }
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

        hq.ConfigureBuilding(side, BuildingType.HQ, hq.FootprintSize, config);
        netIds.AssignBuildingNetIdIfNeeded(hq);
        sides[side].RegisterBuilding(hq);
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
        MatchSetup.StopAllRobots(sides);
    }

    private void SpawnOpeningWorkers(SideId side, Building? hq)
    {
        MatchSetup.SpawnOpeningWorkers(this, config, side, hq);
    }

    private void SpawnDeposits()
    {
        MatchSetup.SpawnDeposits(
            this, map, config, netIds, deposits, ref depositsContainer, HandleDepositDepleted);
    }

    private void HandleDepositDepleted(Deposit deposit)
    {
        if (navigationRegion != null && GodotObject.IsInstanceValid(navigationRegion) && navigationRegion.IsInsideTree())
        {
            RebakeNavigationSync();
        }
    }
}

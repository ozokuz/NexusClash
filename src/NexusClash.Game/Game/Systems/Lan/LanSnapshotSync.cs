using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Production;
using NexusClash.Simulation.Robots;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Builds Host-filtered state snapshots for each LAN Guest and reconciles received snapshots and
/// proxy pose interpolation on the Guest. A Guest in a Seat gets what its Team sees and only its own
/// Stockpile (ADR 0005); a Spectator gets everything (ADR 0010). The viewer is the Side whose Team
/// view a snapshot shows, or null for everything.
/// </summary>
internal sealed partial class LanSnapshotSync
{
    private const float ProxyPositionLerpSpeed = 18f;
    private const float ProxySnapDistance = 4f;

    private struct ProxyRobotPose
    {
        public Vector3 TargetPosition;
        public float TargetRotationY;
    }

    private uint _outgoingSequence;
    private uint _lastAppliedSequence;
    private readonly LanStateSnapshot _snapshotBuffer = new();
    private readonly Dictionary<int, Dictionary<int, LanDepositState>> _lastSeenDepositsByViewer = new();
    private readonly Dictionary<int, byte[]> _payloadByViewer = new();
    private readonly HashSet<int> _activeSnapshotRobotIds = new();
    private readonly HashSet<int> _activeSnapshotBuildingIds = new();
    private readonly List<int> _removeIdBuffer = new();
    private readonly Dictionary<int, ProxyRobotPose> _proxyRobotPoses = new();
    private readonly List<int> _lastReceivedEnemyRobotNetIds = new();
    private readonly List<int> _lastReceivedEnemyBuildingNetIds = new();
    private readonly List<int> _lastReceivedDepositNetIds = new();

    public int SnapshotsSent { get; private set; }
    public int SnapshotsReceived { get; private set; }
    public int LastReceivedFriendlyRobotCount { get; private set; }
    public int LastReceivedEnemyRobotCount { get; private set; }
    public int LastReceivedEnemyBuildingCount { get; private set; }
    public int LastReceivedDepositCount { get; private set; }
    public IReadOnlyList<int> LastReceivedEnemyRobotNetIds => _lastReceivedEnemyRobotNetIds;
    public IReadOnlyList<int> LastReceivedEnemyBuildingNetIds => _lastReceivedEnemyBuildingNetIds;
    public IReadOnlyList<int> LastReceivedDepositNetIds => _lastReceivedDepositNetIds;
    public GoodAmounts LastReceivedGuestStockpile { get; private set; }

    public void Reset()
    {
        _outgoingSequence = 0;
        _lastAppliedSequence = 0;
        _lastSeenDepositsByViewer.Clear();
        _proxyRobotPoses.Clear();
    }

    /// <summary>Builds the snapshot <paramref name="viewer"/>'s Team sees, or with a null viewer everything.</summary>
    public void BuildSnapshot(MatchController match, LanStateSnapshot target, SideId? viewer)
    {
        target.Clear();
        target.Sequence = ++_outgoingSequence;

        if (viewer is SideId own)
        {
            SideState ownSide = match.GetSide(own);
            target.GuestStockpile = match.GoodsOf(own);
            target.GuestReservedRobotSlots = ownSide.ReservedRobotSlots;
        }
        else
        {
            foreach (SideId side in match.Sides)
            {
                SideState state = match.GetSide(side);
                target.SideStockpiles.Add(new LanSideStockpileState(side, match.GoodsOf(side), state.ReservedRobotSlots));
            }
        }

        FogOfWarSystem? fog = match.FogOfWar;
        foreach (SideId side in match.Sides)
        {
            bool always = viewer is not SideId v || match.AreAllies(side, v);
            bool details = viewer == null || viewer == side;
            AddRobotsToSnapshot(match, target, side, fog, always ? null : viewer, details);
            AddBuildingsToSnapshot(match, target, side, fog, always ? null : viewer);
            if (details)
            {
                AddFactoriesToSnapshot(match, target, side);
            }

            if (viewer == side)
            {
                AddOrderRoutesToSnapshot(match, target, side);
            }
        }

        int viewerKey = viewer is SideId key ? (int)key : -1;
        if (!_lastSeenDepositsByViewer.TryGetValue(viewerKey, out Dictionary<int, LanDepositState>? lastSeen))
        {
            lastSeen = new Dictionary<int, LanDepositState>();
            _lastSeenDepositsByViewer[viewerKey] = lastSeen;
        }

        IReadOnlyList<Deposit> deposits = match.Deposits;
        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit d = deposits[i];
            if (d == null || !GodotObject.IsInstanceValid(d) || d.NetId <= 0)
            {
                continue;
            }

            Vector3 dPos = d.IsInsideTree() ? d.GlobalPosition : d.Position;
            bool inCurrentSight = viewer is not SideId sighted
                || (fog != null && (d.IsDepleted ? fog.IsPositionVisibleTo(sighted, dPos) : fog.IsDepositVisibleTo(sighted, d)));

            if (inCurrentSight)
            {
                if (!d.IsDepleted)
                {
                    LanDepositState liveState = new()
                    {
                        NetId = d.NetId,
                        ResourceType = d.ResourceType,
                        Position = dPos,
                        Footprint = d.FootprintSize,
                        MaxYield = d.MaxYield,
                        RemainingYield = d.RemainingYield
                    };
                    lastSeen[d.NetId] = liveState;
                    target.Deposits.Add(liveState);
                }
                else if (lastSeen.TryGetValue(d.NetId, out LanDepositState cached))
                {
                    cached.RemainingYield = 0;
                    lastSeen[d.NetId] = cached;
                    target.Deposits.Add(cached);
                }
            }
            else if (lastSeen.TryGetValue(d.NetId, out LanDepositState cached))
            {
                target.Deposits.Add(cached);
            }
        }
    }

    /// <summary>
    /// Sends every connected Guest its snapshot: each distinct view (<paramref name="viewerOf"/> a
    /// Guest's peer) is built and serialized once.
    /// </summary>
    public void SendSnapshotsToGuests(MatchController? match, LanSession? session, Func<ulong, SideId?> viewerOf)
    {
        if (match == null || session == null || session.Mode != MatchMode.LanHost || !session.HasGuest)
        {
            return;
        }

        _payloadByViewer.Clear();
        foreach (ulong guest in session.GuestPeerIds)
        {
            SideId? viewer = viewerOf(guest);
            int viewerKey = viewer is SideId key ? (int)key : -1;
            if (!_payloadByViewer.TryGetValue(viewerKey, out byte[]? payload))
            {
                BuildSnapshot(match, _snapshotBuffer, viewer);
                int estimatedBytes = 64
                    + _snapshotBuffer.Robots.Count * 88
                    + _snapshotBuffer.Buildings.Count * 44
                    + _snapshotBuffer.Deposits.Count * 36
                    + _snapshotBuffer.GuestAutoFactories.Count * 64
                    + _snapshotBuffer.GuestRobotFactories.Count * 96;
                using LanPacketWriter built = new(Mathf.Max(256, estimatedBytes));
                LanMessages.WriteStateSnapshot(built, _snapshotBuffer);
                payload = built.ToArray();
                _payloadByViewer[viewerKey] = payload;
            }

            using LanPacketWriter writer = new(payload.Length);
            writer.WriteRaw(payload);
            session.SendMessageToGuest(guest, LanMessages.StateSnapshot, writer);
            SnapshotsSent++;
        }
    }

    public void HandleStateSnapshotReceived(MatchController? match, LanSession? session, LanPacketReader reader, bool isInsideTree)
    {
        if (match == null || session == null || session.Mode != MatchMode.LanGuest)
        {
            return;
        }

        LanMessages.ReadStateSnapshot(reader, _snapshotBuffer);
        if (_snapshotBuffer.Sequence <= _lastAppliedSequence)
        {
            return;
        }

        _lastAppliedSequence = _snapshotBuffer.Sequence;
        ApplyGuestSnapshot(match, _snapshotBuffer, isInsideTree);
    }

    public void ApplyGuestSnapshot(MatchController match, LanStateSnapshot snapshot, bool isInsideTree)
    {
        SnapshotsReceived++;
        LastReceivedGuestStockpile = snapshot.GuestStockpile;

        if (match.HoldsSeat)
        {
            SideState guestSide = match.GetSide(match.LocalSide);
            match.OverwriteGoods(match.LocalSide, snapshot.GuestStockpile);
            guestSide.SetReplicatedReservedRobotSlots(snapshot.GuestReservedRobotSlots);
        }

        foreach (LanSideStockpileState state in snapshot.SideStockpiles)
        {
            SideState side = match.GetSide(state.Side);
            match.OverwriteGoods(state.Side, state.Stockpile);
            side.SetReplicatedReservedRobotSlots(state.ReservedRobotSlots);
        }

        ReconcileBuildingsOnGuest(match, snapshot.Buildings);
        ReconcileFactoriesOnGuest(match, snapshot.GuestAutoFactories, snapshot.GuestRobotFactories);
        ReconcileRobotsOnGuest(match, snapshot.Robots, isInsideTree);
        ApplyOrderRoutesOnGuest(match, snapshot.GuestOrderRoutes);
        ReconcileDepositsOnGuest(match, snapshot.Deposits);

        if (match.FogOfWar != null && match.FogOfWar.IsInitialized)
        {
            match.FogOfWar.RefreshVisibility();
        }
    }

    public void UpdateProxyRobotInterpolation(MatchController match, float dt)
    {
        if (dt <= 0f || _proxyRobotPoses.Count == 0)
        {
            return;
        }

        float t = Mathf.Clamp(dt * ProxyPositionLerpSpeed, 0f, 1f);
        foreach (KeyValuePair<int, ProxyRobotPose> kv in _proxyRobotPoses)
        {
            if (!match.TryGetRobotByNetId(kv.Key, out Robot? robot) || robot == null || !GodotObject.IsInstanceValid(robot))
            {
                continue;
            }

            Vector3 currentPos = robot.IsInsideTree() ? robot.GlobalPosition : robot.Position;
            Vector3 pos = currentPos.Lerp(kv.Value.TargetPosition, t);
            float currentYaw = robot.IsInsideTree() ? robot.GlobalRotation.Y : robot.Rotation.Y;
            float targetYaw = Mathf.DegToRad(kv.Value.TargetRotationY);
            float yaw = Mathf.LerpAngle(currentYaw, targetYaw, t);
            if (robot.IsInsideTree())
            {
                robot.GlobalPosition = pos;
                robot.GlobalRotation = new Vector3(0f, yaw, 0f);
            }
            else
            {
                robot.Position = pos;
                robot.Rotation = new Vector3(0f, yaw, 0f);
            }
        }
    }

    /// <summary>Adds <paramref name="side"/>'s Robots that <paramref name="sightOf"/> sees (all with null), with orders and cargo when <paramref name="details"/>.</summary>
    private static void AddRobotsToSnapshot(MatchController match, LanStateSnapshot target, SideId side, FogOfWarSystem? fog, SideId? sightOf, bool details)
    {
        IReadOnlyList<Robot> robots = match.GetRobots(side);
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || r.NetId <= 0)
            {
                continue;
            }

            if (sightOf is SideId viewing && (fog == null || !fog.IsEntityVisibleTo(viewing, r)))
            {
                continue;
            }

            WorkerBehavior? worker = r.Type == RobotType.Worker ? r.Worker : null;
            bool isGuestOwned = details;
            int assignedStationNetId = isGuestOwned && worker != null && worker.AssignedStation != null
                ? worker.AssignedStation.NetId
                : 0;
            int assignedSiteNetId = isGuestOwned && worker != null && worker.AssignedConstructionSite != null
                ? worker.AssignedConstructionSite.NetId
                : 0;
            CombatRobotLogic? combat = r.Type == RobotType.CombatRobot ? r.Combat : null;
            Vector3 pos = r.IsInsideTree() ? r.GlobalPosition : r.Position;
            float rotY = Mathf.RadToDeg(r.IsInsideTree() ? r.GlobalRotation.Y : r.Rotation.Y);

            target.Robots.Add(new LanRobotState
            {
                NetId = r.NetId,
                Side = r.Side,
                Type = r.Type,
                Position = pos,
                RotationY = rotY,
                CurrentHp = r.CurrentHp,
                MaxHp = r.MaxHp,
                IsMoving = r.Mover != null && r.Mover.IsMoving,
                WorkerState = isGuestOwned && worker != null ? worker.State : WorkerState.Idle,
                CargoType = isGuestOwned && worker != null ? worker.CargoType : RawResourceType.Wood,
                CargoAmount = isGuestOwned && worker != null ? worker.CargoAmount : 0,
                AssignedStationNetId = assignedStationNetId,
                AssignedConstructionSiteNetId = assignedSiteNetId,
                IsOneTimeDelivery = isGuestOwned && worker != null && worker.IsOneTimeDelivery,
                CombatState = combat != null ? combat.State : CombatRobotState.Idle,
                CurrentAmmo = isGuestOwned && combat != null ? combat.CurrentAmmo : 0,
                MagazineCapacity = isGuestOwned && combat != null ? combat.MagazineCapacity : 0,
                CombatStatusNote = isGuestOwned && combat != null ? (combat.LastStatusNote ?? string.Empty) : string.Empty,
                AutoRearm = isGuestOwned && combat != null && combat.AutoRearm
            });
        }
    }

    private static void AddBuildingsToSnapshot(MatchController match, LanStateSnapshot target, SideId side, FogOfWarSystem? fog, SideId? sightOf)
    {
        IReadOnlyList<Building> buildings = match.GetBuildings(side);
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive || b.NetId <= 0)
            {
                continue;
            }

            if (sightOf is SideId viewing && (fog == null || !fog.IsEntityVisibleTo(viewing, b)))
            {
                continue;
            }

            Vector3 pos = b.IsInsideTree() ? b.GlobalPosition : b.Position;
            target.Buildings.Add(new LanBuildingState
            {
                NetId = b.NetId,
                Side = b.Side,
                Type = b.Type,
                Position = pos,
                Footprint = b.FootprintSize,
                CurrentHp = b.CurrentHp,
                MaxHp = b.MaxHp,
                IsUnderConstruction = b.IsUnderConstruction,
                ConstructionProgress = b.ConstructionProgress,
                ActiveBuilderCount = b.ActiveBuilderCount,
                IsDeconstructing = b.IsDeconstructing,
                DeconstructProgress = b.DeconstructProgress,
                UnderAttackSecondsRemaining = b.UnderAttackSecondsRemaining
            });
        }
    }

    private static void AddFactoriesToSnapshot(MatchController match, LanStateSnapshot target, SideId side)
    {
        IReadOnlyList<Building> guestBuildings = match.GetBuildings(side);
        for (int i = 0; i < guestBuildings.Count; i++)
        {
            Building b = guestBuildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive || b.NetId <= 0 || b.Side != side)
            {
                continue;
            }

            if (b.IsAutomaticFactory && b.AutomaticFactory != null)
            {
                AutomaticFactory af = b.AutomaticFactory;
                target.GuestAutoFactories.Add(new LanAutoFactoryState
                {
                    BuildingNetId = b.NetId,
                    IsPaused = af.IsPaused,
                    IsProducing = af.IsProducing,
                    CycleDuration = af.CycleDuration,
                    CycleElapsed = af.CycleElapsed,
                    BlockReason = af.BlockReason ?? string.Empty
                });
            }
            else if (b.IsRobotFactory && b.RobotFactory != null)
            {
                RobotFactory rf = b.RobotFactory;
                IReadOnlyList<RobotType> queue = rf.WaitingQueue;
                List<RobotType> waitingCopy = new(queue.Count);
                for (int w = 0; w < queue.Count; w++)
                {
                    waitingCopy.Add(queue[w]);
                }

                target.GuestRobotFactories.Add(new LanRobotFactoryState
                {
                    BuildingNetId = b.NetId,
                    IsPaused = rf.IsPaused,
                    HasActiveBuild = rf.HasActiveBuild,
                    ActiveRobotType = rf.ActiveRobotType,
                    BuildDuration = rf.BuildDuration,
                    BuildElapsed = rf.BuildElapsed,
                    BlockReason = rf.BlockReason,
                    BlockMessage = rf.BlockMessage ?? string.Empty,
                    WaitingQueue = waitingCopy
                });
            }
        }
    }

    private void ReconcileRobotsOnGuest(MatchController match, List<LanRobotState> states, bool isInsideTree)
    {
        _activeSnapshotRobotIds.Clear();
        _lastReceivedEnemyRobotNetIds.Clear();
        int friendlyCount = 0;
        int enemyCount = 0;

        for (int i = 0; i < states.Count; i++)
        {
            LanRobotState s = states[i];
            _activeSnapshotRobotIds.Add(s.NetId);
            if (match.AreAllies(s.Side, match.LocalSide))
            {
                friendlyCount++;
            }
            else
            {
                enemyCount++;
                _lastReceivedEnemyRobotNetIds.Add(s.NetId);
            }

            if (!match.TryGetRobotByNetId(s.NetId, out Robot? robot) || robot == null || !GodotObject.IsInstanceValid(robot))
            {
                robot = match.SpawnReplicatedRobotProxy(s.NetId, s.Side, s.Type, s.Position, Mathf.DegToRad(s.RotationY));
            }

            if (robot != null)
            {
                robot.ApplyReplicatedState(s.CurrentHp, s.MaxHp, s.IsMoving);
                if (s.Type == RobotType.Worker)
                {
                    Building? assignedStation = null;
                    if (s.AssignedStationNetId > 0)
                    {
                        match.TryGetBuildingByNetId(s.AssignedStationNetId, out assignedStation);
                    }

                    Building? assignedSite = null;
                    if (s.AssignedConstructionSiteNetId > 0)
                    {
                        match.TryGetBuildingByNetId(s.AssignedConstructionSiteNetId, out assignedSite);
                    }

                    robot.ApplyReplicatedWorkerState(s.WorkerState, s.CargoType, s.CargoAmount, assignedStation, s.IsOneTimeDelivery, assignedSite);
                }
                else if (s.Type == RobotType.CombatRobot)
                {
                    robot.ApplyReplicatedCombatState(s.CombatState, s.CurrentAmmo, s.MagazineCapacity, s.CombatStatusNote);
                    robot.Combat?.SetAutoRearm(s.AutoRearm);
                }

                Vector3 currentPos = robot.IsInsideTree() ? robot.GlobalPosition : robot.Position;
                if (currentPos.DistanceTo(s.Position) > ProxySnapDistance || !isInsideTree)
                {
                    if (robot.IsInsideTree())
                    {
                        robot.GlobalPosition = s.Position;
                        robot.GlobalRotation = new Vector3(0f, Mathf.DegToRad(s.RotationY), 0f);
                    }
                    else
                    {
                        robot.Position = s.Position;
                        robot.Rotation = new Vector3(0f, Mathf.DegToRad(s.RotationY), 0f);
                    }
                }

                _proxyRobotPoses[s.NetId] = new ProxyRobotPose
                {
                    TargetPosition = s.Position,
                    TargetRotationY = s.RotationY
                };
            }
        }

        LastReceivedFriendlyRobotCount = friendlyCount;
        LastReceivedEnemyRobotCount = enemyCount;

        _removeIdBuffer.Clear();
        match.CollectRobotNetIdsNotIn(_activeSnapshotRobotIds, _removeIdBuffer);
        for (int i = 0; i < _removeIdBuffer.Count; i++)
        {
            int netId = _removeIdBuffer[i];
            _proxyRobotPoses.Remove(netId);
            match.DespawnReplicatedRobotProxy(netId);
        }
    }

    private void ReconcileBuildingsOnGuest(MatchController match, List<LanBuildingState> states)
    {
        _activeSnapshotBuildingIds.Clear();
        _lastReceivedEnemyBuildingNetIds.Clear();
        int enemyBuildingCount = 0;

        for (int i = 0; i < states.Count; i++)
        {
            LanBuildingState s = states[i];
            _activeSnapshotBuildingIds.Add(s.NetId);
            if (!match.AreAllies(s.Side, match.LocalSide))
            {
                enemyBuildingCount++;
                _lastReceivedEnemyBuildingNetIds.Add(s.NetId);
            }

            match.ApplyReplicatedBuildingProxy(s);
            if (match.TryGetBuildingByNetId(s.NetId, out Building? proxy) && proxy != null)
            {
                proxy.ApplyReplicatedRemovalState(s.IsDeconstructing, s.DeconstructProgress, s.UnderAttackSecondsRemaining);
            }
        }

        LastReceivedEnemyBuildingCount = enemyBuildingCount;

        _removeIdBuffer.Clear();
        match.CollectBuildingNetIdsNotIn(_activeSnapshotBuildingIds, _removeIdBuffer);
        for (int i = 0; i < _removeIdBuffer.Count; i++)
        {
            match.DespawnOrHideReplicatedBuildingProxy(_removeIdBuffer[i]);
        }
    }

    private static void ReconcileFactoriesOnGuest(
        MatchController match,
        List<LanAutoFactoryState> autoFactories,
        List<LanRobotFactoryState> robotFactories)
    {
        for (int i = 0; i < autoFactories.Count; i++)
        {
            LanAutoFactoryState s = autoFactories[i];
            if (match.TryGetBuildingByNetId(s.BuildingNetId, out Building? b)
                && b != null && b.AutomaticFactory != null)
            {
                b.AutomaticFactory.ApplyReplicatedState(s.IsPaused, s.IsProducing, s.CycleDuration, s.CycleElapsed, s.BlockReason);
            }
        }

        for (int i = 0; i < robotFactories.Count; i++)
        {
            LanRobotFactoryState s = robotFactories[i];
            if (match.TryGetBuildingByNetId(s.BuildingNetId, out Building? b)
                && b != null && b.RobotFactory != null)
            {
                b.RobotFactory.ApplyReplicatedState(
                    s.IsPaused, s.HasActiveBuild, s.ActiveRobotType, s.BuildDuration, s.BuildElapsed, s.BlockReason, s.BlockMessage, s.WaitingQueue);
            }
        }
    }

    private void ReconcileDepositsOnGuest(MatchController match, List<LanDepositState> states)
    {
        _lastReceivedDepositNetIds.Clear();
        LastReceivedDepositCount = states.Count;
        for (int i = 0; i < states.Count; i++)
        {
            _lastReceivedDepositNetIds.Add(states[i].NetId);
            match.ApplyReplicatedDepositProxy(states[i]);
        }
    }
}

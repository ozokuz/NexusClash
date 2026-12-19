using NexusClash.Simulation.Buildings;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Combat;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Ui.Hud;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Host-authoritative state replication and Guest-to-Host command router for LAN matches.
/// Attached to MatchController during LAN matches. Enforces ADR 0001 (Host runs simulation)
/// and ADR 0005 (raw ENet packets; a seated Guest receives only its own Stockpile, enemy entities
/// only in its Team's Current sight, and discovered Deposits). Each Guest's orders apply to the Side
/// of the Seat it holds; Spectators and Defeated players give none (LanMatchSync.Guests.cs).
/// </summary>
public sealed partial class LanMatchSync : Node
{
    private const float SnapshotIntervalSeconds = 0.05f; // 20 Hz

    private MatchController? _match;
    private LanSession? _session;
    private float _snapshotTimer;

    private readonly LanSnapshotSync _snapshots = new();
    private readonly LanHostCommandExecutor _hostCommands;
    private readonly List<int> _sendRobotIdBuffer = new();
    private readonly List<int> _receivedRobotIds = new();

    public LanMatchSync()
    {
        _hostCommands = new LanHostCommandExecutor(SendFeedbackToGuest, SendPlacementOutcomeToGuest, SendSnapshotToGuest);
    }

    // Observable diagnostics for automated verification.
    public int SnapshotsSent => _snapshots.SnapshotsSent;
    public int SnapshotsReceived => _snapshots.SnapshotsReceived;
    public int LastReceivedFriendlyRobotCount => _snapshots.LastReceivedFriendlyRobotCount;
    public int LastReceivedEnemyRobotCount => _snapshots.LastReceivedEnemyRobotCount;
    public int LastReceivedEnemyBuildingCount => _snapshots.LastReceivedEnemyBuildingCount;
    public int LastReceivedDepositCount => _snapshots.LastReceivedDepositCount;
    public IReadOnlyList<int> LastReceivedEnemyRobotNetIds => _snapshots.LastReceivedEnemyRobotNetIds;
    public IReadOnlyList<int> LastReceivedEnemyBuildingNetIds => _snapshots.LastReceivedEnemyBuildingNetIds;
    public IReadOnlyList<int> LastReceivedDepositNetIds => _snapshots.LastReceivedDepositNetIds;
    public GoodAmounts LastReceivedGuestStockpile => _snapshots.LastReceivedGuestStockpile;
    public string LastFeedbackMessage { get; private set; } = string.Empty;
    public int PlacementOutcomesReceived { get; private set; }
    public bool LastPlacementAccepted { get; private set; }
    public PlacementRejection LastPlacementRejection { get; private set; }
    public string LastPlacementMessage { get; private set; } = string.Empty;
    public int CombatShotsSentToGuest { get; private set; }
    public Vector3 LastSentShotStart { get; private set; }
    public Vector3 LastSentShotEnd { get; private set; }
    public bool LastSentShotMissed { get; private set; }
    public int CombatShotsReceived { get; private set; }
    public Vector3 LastReceivedShotStart { get; private set; }
    public Vector3 LastReceivedShotEnd { get; private set; }
    public SideId LastReceivedShotSide { get; private set; }
    public bool LastReceivedShotMissed { get; private set; }
    public int HqAlertsSentToGuest { get; private set; }
    public int HqAlertsReceived { get; private set; }

    public void Initialize(MatchController? controller, LanSession? lanSession)
    {
        DetachMatchEvents();
        _match = controller;
        _session = lanSession;
        _snapshotTimer = 0f;
        _snapshots.Reset();

        if (_session == null)
        {
            return;
        }

        UnsubscribeSessionEvents(_session);
        SubscribeSessionEvents(_session);
        if (_session.Mode == MatchMode.LanHost && _match != null)
        {
            _match.HqDamaged += HandleHostHqDamaged;
            _match.CombatRobotStoppedWithNote += HandleHostCombatRobotStoppedWithNote;
            SurrenderSeatsLeftDuringMatch();
        }
    }

    public override void _ExitTree()
    {
        DetachMatchEvents();
        if (_session != null)
        {
            UnsubscribeSessionEvents(_session);
        }
    }

    private void DetachMatchEvents()
    {
        if (_match == null)
        {
            return;
        }

        _match.HqDamaged -= HandleHostHqDamaged;
        _match.CombatRobotStoppedWithNote -= HandleHostCombatRobotStoppedWithNote;
    }

    public override void _Process(double delta)
    {
        if (_match == null || _session == null || !_session.IsLanMatch)
        {
            return;
        }

        float dt = (float)delta;
        if (_session.Mode == MatchMode.LanHost)
        {
            if (_session.Phase == LanSessionPhase.Playing && _session.HasGuest)
            {
                _snapshotTimer += dt;
                if (_snapshotTimer >= SnapshotIntervalSeconds)
                {
                    _snapshotTimer = 0f;
                    SendSnapshotToGuest();
                }
            }
        }
        else if (_session.Mode == MatchMode.LanGuest)
        {
            _snapshots.UpdateProxyRobotInterpolation(_match, dt);
        }
    }

    private void SubscribeSessionEvents(LanSession s)
    {
        s.MatchStarted += HandleMatchStarted;
        s.StateSnapshotReceived += HandleStateSnapshotReceived;
        s.MoveOrderReceived += HandleMoveOrderReceived;
        s.PlaceBuildingReceived += HandlePlaceBuildingReceived;
        s.PlacementOutcomeReceived += HandlePlacementOutcomeReceived;
        s.AssignWorkerReceived += HandleAssignWorkerReceived;
        s.BuildOrderReceived += HandleBuildOrderReceived;
        s.DeliverCargoReceived += HandleDeliverCargoReceived;
        s.ToggleFactoryPauseReceived += HandleToggleFactoryPauseReceived;
        s.BuildingRemovalReceived += HandleBuildingRemovalReceived;
        s.RobotFactoryEnqueueReceived += HandleRobotFactoryEnqueueReceived;
        s.RobotFactoryCancelWaitingReceived += HandleRobotFactoryCancelWaitingReceived;
        s.AttackOrderReceived += HandleAttackOrderReceived;
        s.RearmOrderReceived += HandleRearmOrderReceived;
        s.AttackMoveOrderReceived += HandleAttackMoveOrderReceived;
        s.SetAutoRearmReceived += HandleSetAutoRearmReceived;
        s.QueuedOrderReceived += HandleQueuedOrderReceived;
        s.CombatShotEventReceived += HandleCombatShotEventReceived;
        s.HqDamagedAlertReceived += HandleHqDamagedAlertReceived;
        s.MatchResultReceived += HandleMatchResultReceived;
        s.CommandFeedbackReceived += HandleCommandFeedbackReceived;
        s.SurrenderReceived += ApplySurrenderFromGuest;
        s.SeatedGuestLeftMatch += ApplySurrenderFromGuest;
        s.SidesDefeatedReceived += HandleSidesDefeatedReceived;
    }

    private void UnsubscribeSessionEvents(LanSession s)
    {
        s.MatchStarted -= HandleMatchStarted;
        s.StateSnapshotReceived -= HandleStateSnapshotReceived;
        s.MoveOrderReceived -= HandleMoveOrderReceived;
        s.PlaceBuildingReceived -= HandlePlaceBuildingReceived;
        s.PlacementOutcomeReceived -= HandlePlacementOutcomeReceived;
        s.AssignWorkerReceived -= HandleAssignWorkerReceived;
        s.BuildOrderReceived -= HandleBuildOrderReceived;
        s.DeliverCargoReceived -= HandleDeliverCargoReceived;
        s.ToggleFactoryPauseReceived -= HandleToggleFactoryPauseReceived;
        s.BuildingRemovalReceived -= HandleBuildingRemovalReceived;
        s.RobotFactoryEnqueueReceived -= HandleRobotFactoryEnqueueReceived;
        s.RobotFactoryCancelWaitingReceived -= HandleRobotFactoryCancelWaitingReceived;
        s.AttackOrderReceived -= HandleAttackOrderReceived;
        s.RearmOrderReceived -= HandleRearmOrderReceived;
        s.AttackMoveOrderReceived -= HandleAttackMoveOrderReceived;
        s.SetAutoRearmReceived -= HandleSetAutoRearmReceived;
        s.QueuedOrderReceived -= HandleQueuedOrderReceived;
        s.CombatShotEventReceived -= HandleCombatShotEventReceived;
        s.HqDamagedAlertReceived -= HandleHqDamagedAlertReceived;
        s.MatchResultReceived -= HandleMatchResultReceived;
        s.CommandFeedbackReceived -= HandleCommandFeedbackReceived;
        s.SurrenderReceived -= ApplySurrenderFromGuest;
        s.SeatedGuestLeftMatch -= ApplySurrenderFromGuest;
        s.SidesDefeatedReceived -= HandleSidesDefeatedReceived;
    }

    private void HandleMatchStarted()
    {
        if (_session != null && _session.Mode == MatchMode.LanHost)
        {
            _snapshotTimer = 0f;
            SendSnapshotToGuest();
        }
    }

    private static bool CollectRobotNetIds(IReadOnlyList<Robot>? robots, List<int> destination)
    {
        destination.Clear();
        if (robots == null || robots.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && r.NetId > 0)
            {
                destination.Add(r.NetId);
            }
        }

        return destination.Count > 0;
    }

    public void SendMoveOrderToHost(IReadOnlyList<Robot> robots, Vector3 targetPoint)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, _sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + _sendRobotIdBuffer.Count * 4);
        LanMessages.WriteMoveOrder(writer, _sendRobotIdBuffer, targetPoint);
        _session.SendMessageToHost(LanMessages.CmdMoveOrder, writer);
    }

    public void SendPlaceBuildingToHost(BuildingType buildingType, Vector3 worldPosition, bool keepPlacing)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        using LanPacketWriter writer = new(64);
        LanMessages.WritePlaceBuilding(writer, buildingType, worldPosition, keepPlacing);
        _session.SendMessageToHost(LanMessages.CmdPlaceBuilding, writer);
    }

    public void SendAssignWorkerToHost(IReadOnlyList<Robot> robots, Building? station)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (station == null || station.NetId <= 0 || !CollectRobotNetIds(robots, _sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + _sendRobotIdBuffer.Count * 4);
        LanMessages.WriteAssignWorker(writer, _sendRobotIdBuffer, station.NetId);
        _session.SendMessageToHost(LanMessages.CmdAssignWorker, writer);
    }

    public void SendBuildOrderToHost(IReadOnlyList<Robot> robots, Building? site)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (site == null || site.NetId <= 0 || !CollectRobotNetIds(robots, _sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + _sendRobotIdBuffer.Count * 4);
        LanMessages.WriteBuildOrder(writer, _sendRobotIdBuffer, site.NetId);
        _session.SendMessageToHost(LanMessages.CmdBuildOrder, writer);
    }

    public void SendDeliverCargoToHost(IReadOnlyList<Robot> robots, Building? station)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (station == null || station.NetId <= 0 || !CollectRobotNetIds(robots, _sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + _sendRobotIdBuffer.Count * 4);
        LanMessages.WriteDeliverCargo(writer, _sendRobotIdBuffer, station.NetId);
        _session.SendMessageToHost(LanMessages.CmdDeliverCargo, writer);
    }

    public void SendToggleFactoryPauseToHost(Building? factoryBuilding)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (factoryBuilding == null || factoryBuilding.NetId <= 0)
        {
            return;
        }

        using LanPacketWriter writer = new(16);
        LanMessages.WriteToggleFactoryPause(writer, factoryBuilding.NetId);
        _session.SendMessageToHost(LanMessages.CmdToggleFactoryPause, writer);
    }

    public void SendRobotFactoryEnqueueToHost(Building? factoryBuilding, RobotType robotType)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (factoryBuilding == null || factoryBuilding.NetId <= 0)
        {
            return;
        }

        using LanPacketWriter writer = new(16);
        LanMessages.WriteRobotFactoryEnqueue(writer, factoryBuilding.NetId, robotType);
        _session.SendMessageToHost(LanMessages.CmdRobotFactoryEnqueue, writer);
    }

    public void SendRobotFactoryCancelWaitingToHost(Building? factoryBuilding, int waitingIndex)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (factoryBuilding == null || factoryBuilding.NetId <= 0 || waitingIndex < 0)
        {
            return;
        }

        using LanPacketWriter writer = new(16);
        LanMessages.WriteRobotFactoryCancelWaiting(writer, factoryBuilding.NetId, waitingIndex);
        _session.SendMessageToHost(LanMessages.CmdRobotFactoryCancelWaiting, writer);
    }

    public void SendAttackOrderToHost(IReadOnlyList<Robot> robots, SideEntity? target)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (target == null || !target.IsAlive || target.NetId <= 0 || !CollectRobotNetIds(robots, _sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + _sendRobotIdBuffer.Count * 4);
        LanMessages.WriteAttackOrder(writer, _sendRobotIdBuffer, target.NetId);
        _session.SendMessageToHost(LanMessages.CmdAttackOrder, writer);
    }

    public void SendRearmOrderToHost(IReadOnlyList<Robot> robots, Building? munitionsFactory)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, _sendRobotIdBuffer))
        {
            return;
        }

        int factoryNetId = munitionsFactory != null && munitionsFactory.NetId > 0 ? munitionsFactory.NetId : 0;
        using LanPacketWriter writer = new(32 + _sendRobotIdBuffer.Count * 4);
        LanMessages.WriteRearmOrder(writer, _sendRobotIdBuffer, factoryNetId);
        _session.SendMessageToHost(LanMessages.CmdRearmOrder, writer);
    }

    /// <summary>Builds the snapshot the Guest holding <paramref name="viewer"/>'s Seat receives (Orange, the 1v1 Guest's, unless given); null builds a Spectator's.</summary>
    public void BuildGuestSnapshot(LanStateSnapshot target, SideId? viewer = SideId.Orange) => _snapshots.BuildSnapshot(_match!, target, viewer);
    public void SendSnapshotToGuest() => _snapshots.SendSnapshotsToGuests(_match, _session, ViewerOf);
    public void ApplyGuestSnapshot(LanStateSnapshot snapshot) => _snapshots.ApplyGuestSnapshot(_match!, snapshot, IsInsideTree());

    private void HandleStateSnapshotReceived(ulong senderClientId, LanPacketReader reader) =>
        _snapshots.HandleStateSnapshotReceived(_match, _session, reader, IsInsideTree());

    private void HandleMoveOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadMoveOrder(reader, _receivedRobotIds, out Vector3 targetPoint);
        ExecuteValidatedMoveOrderForSide(side, _receivedRobotIds, targetPoint, sendFeedbackToGuest: true);
    }

    public MoveOrderResult ExecuteValidatedMoveOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, Vector3 targetPoint, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteMoveOrder(_match!, senderSide, robotNetIds, targetPoint, sendFeedbackToGuest);

    private void HandlePlaceBuildingReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadPlaceBuilding(reader, out BuildingType buildingType, out Vector3 worldPosition, out bool keepPlacing);
        ExecuteValidatedPlaceBuildingForSide(side, buildingType, worldPosition, keepPlacing, out _, out _, sendOutcomeToGuest: true);
    }

    public bool ExecuteValidatedPlaceBuildingForSide(
        SideId senderSide, BuildingType buildingType, Vector3 worldPosition, bool keepPlacing,
        [NotNullWhen(true)] out Building? placedBuilding, out PlacementValidationResult validation, bool sendOutcomeToGuest) =>
        _hostCommands.ExecutePlaceBuilding(_match!, senderSide, buildingType, worldPosition, keepPlacing, out placedBuilding, out validation, sendOutcomeToGuest);

    private void SendPlacementOutcomeToGuest(bool accepted, PlacementRejection reason, string message, Vector3 placementPosition, bool keepPlacing)
    {
        if (_session == null || _session.Mode != MatchMode.LanHost || !_session.HasGuest)
        {
            return;
        }

        using LanPacketWriter writer = new(256);
        LanMessages.WritePlacementOutcome(writer, accepted, reason, message, placementPosition, keepPlacing);
        _session.SendMessageToGuest(_commandPeer, LanMessages.PlacementOutcome, writer);
    }

    private void HandlePlacementOutcomeReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest)
        {
            return;
        }

        LanMessages.ReadPlacementOutcome(reader, out bool accepted, out PlacementRejection reason, out string message, out Vector3 placementPosition, out bool keepPlacing);
        ApplyPlacementOutcomeOnGuest(accepted, reason, message, placementPosition, keepPlacing);
    }

    public void ApplyPlacementOutcomeOnGuest(bool accepted, PlacementRejection reason, string? message, Vector3 placementPosition, bool keepPlacing)
    {
        PlacementOutcomesReceived++;
        LastPlacementAccepted = accepted;
        LastPlacementRejection = reason;
        LastPlacementMessage = message ?? string.Empty;
        if (!accepted && !string.IsNullOrEmpty(message))
        {
            LastFeedbackMessage = message;
        }

        BuildingPlacementController? placement = FindNodeInContext<BuildingPlacementController>();
        if (placement != null)
        {
            placement.ApplyNetworkPlacementOutcome(accepted, reason, message ?? string.Empty, placementPosition, keepPlacing);
        }
        else if (!accepted && !string.IsNullOrEmpty(message))
        {
            FindNodeInContext<ArenaHudController>()?.RefuseAtCursor(message, Vector2.Zero);
        }
    }

    private void HandleAssignWorkerReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadAssignWorker(reader, _receivedRobotIds, out int stationNetId);
        ExecuteValidatedAssignWorkerForSide(side, _receivedRobotIds, stationNetId, sendFeedbackToGuest: true);
    }

    public AssignWorkerOrderResult ExecuteValidatedAssignWorkerForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int stationNetId, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteAssignWorker(_match!, senderSide, robotNetIds, stationNetId, sendFeedbackToGuest);

    private void HandleBuildOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadBuildOrder(reader, _receivedRobotIds, out int siteNetId);
        ExecuteValidatedBuildOrderForSide(side, _receivedRobotIds, siteNetId, sendFeedbackToGuest: true);
    }

    public BuildOrderResult ExecuteValidatedBuildOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int siteNetId, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteBuildOrder(_match!, senderSide, robotNetIds, siteNetId, sendFeedbackToGuest);

    private void HandleDeliverCargoReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadDeliverCargo(reader, _receivedRobotIds, out int stationNetId);
        ExecuteValidatedDeliverCargoForSide(side, _receivedRobotIds, stationNetId, sendFeedbackToGuest: true);
    }

    public DeliverCargoOrderResult ExecuteValidatedDeliverCargoForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int stationNetId, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteDeliverCargo(_match!, senderSide, robotNetIds, stationNetId, sendFeedbackToGuest);

    private void HandleToggleFactoryPauseReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadToggleFactoryPause(reader, out int buildingNetId);
        ExecuteValidatedToggleFactoryPauseForSide(side, buildingNetId, sendFeedbackToGuest: true);
    }

    public bool ExecuteValidatedToggleFactoryPauseForSide(SideId senderSide, int buildingNetId, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteToggleFactoryPause(_match!, senderSide, buildingNetId, sendFeedbackToGuest);

    private void HandleRobotFactoryEnqueueReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadRobotFactoryEnqueue(reader, out int buildingNetId, out RobotType robotType);
        ExecuteValidatedRobotFactoryEnqueueForSide(side, buildingNetId, robotType, sendFeedbackToGuest: true);
    }

    public bool ExecuteValidatedRobotFactoryEnqueueForSide(SideId senderSide, int buildingNetId, RobotType robotType, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteRobotFactoryEnqueue(_match!, senderSide, buildingNetId, robotType, sendFeedbackToGuest);

    private void HandleRobotFactoryCancelWaitingReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadRobotFactoryCancelWaiting(reader, out int buildingNetId, out int waitingIndex);
        ExecuteValidatedRobotFactoryCancelWaitingForSide(side, buildingNetId, waitingIndex, sendFeedbackToGuest: true);
    }

    public bool ExecuteValidatedRobotFactoryCancelWaitingForSide(SideId senderSide, int buildingNetId, int waitingIndex, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteRobotFactoryCancelWaiting(_match!, senderSide, buildingNetId, waitingIndex, sendFeedbackToGuest);

    private void HandleAttackOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadAttackOrder(reader, _receivedRobotIds, out int targetNetId);
        ExecuteValidatedAttackOrderForSide(side, _receivedRobotIds, targetNetId, sendFeedbackToGuest: true);
    }

    public AttackOrderResult ExecuteValidatedAttackOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int targetNetId, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteAttackOrder(_match!, senderSide, robotNetIds, targetNetId, sendFeedbackToGuest);

    private void HandleRearmOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadRearmOrder(reader, _receivedRobotIds, out int munitionsFactoryNetId);
        ExecuteValidatedRearmOrderForSide(side, _receivedRobotIds, munitionsFactoryNetId, sendFeedbackToGuest: true);
    }

    public RearmOrderResult ExecuteValidatedRearmOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int munitionsFactoryNetId, bool sendFeedbackToGuest) =>
        _hostCommands.ExecuteRearmOrder(_match!, senderSide, robotNetIds, munitionsFactoryNetId, sendFeedbackToGuest);

    private void HandleCombatShotEventReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest)
        {
            return;
        }

        LanMessages.ReadCombatShotEvent(reader, out Vector3 startPos, out Vector3 endPos, out SideId shooterSide, out bool isMiss);
        ApplyCombatShotEventOnGuest(startPos, endPos, shooterSide, isMiss);
    }

    public void ApplyCombatShotEventOnGuest(Vector3 startPos, Vector3 endPos, SideId shooterSide, bool isMiss = false)
    {
        CombatShotsReceived++;
        LastReceivedShotStart = startPos;
        LastReceivedShotEnd = endPos;
        LastReceivedShotSide = shooterSide;
        LastReceivedShotMissed = isMiss;

        CombatTracer.Spawn(startPos, endPos, shooterSide, isMiss: isMiss);
        if (startPos.DistanceTo(endPos) >= 0.05f)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Shoot);
        }

        if (!isMiss)
        {
            NexusClashAudio.PlayCue(this, AudioCue.Hit);
        }
    }

    private void HandleHostHqDamaged(Building hq, int damage)
    {
        if (_session == null || _session.Mode != MatchMode.LanHost || hq == null || hq.Side == _session.LocalSeat)
        {
            return;
        }

        if (hq.Side == SideId.Orange)
        {
            HqAlertsSentToGuest++;
        }

        foreach (ulong guest in _session.GuestPeerIds)
        {
            if (_session.SeatOf(guest) != hq.Side)
            {
                continue;
            }

            using LanPacketWriter writer = new(16);
            LanMessages.WriteHqDamagedAlert(writer, damage);
            _session.SendMessageToGuest(guest, LanMessages.HqDamagedAlert, writer);
        }
    }

    private void HandleHqDamagedAlertReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest)
        {
            return;
        }

        LanMessages.ReadHqDamagedAlert(reader, out int damage);
        ApplyHqDamagedAlertOnGuest(damage);
    }

    public void ApplyHqDamagedAlertOnGuest(int damage)
    {
        HqAlertsReceived++;
        if (_match != null)
        {
            _match.NotifyReplicatedHqDamaged(_match.LocalSide, damage);
        }
    }

    private void HandleHostCombatRobotStoppedWithNote(CombatRobotLogic combat, string note)
    {
        if (_session == null || _session.Mode != MatchMode.LanHost || combat == null || string.IsNullOrEmpty(note))
        {
            return;
        }

        if (combat.GetParent() is not Robot robot)
        {
            return;
        }

        foreach (ulong guest in _session.GuestPeerIds)
        {
            if (_session.SeatOf(guest) != robot.Side)
            {
                continue;
            }

            using LanPacketWriter writer = new(256);
            LanMessages.WriteCommandFeedback(writer, LanFeedbackChannel.Notice, note);
            _session.SendMessageToGuest(guest, LanMessages.CommandFeedback, writer);
        }
    }

    private void SendFeedbackToGuest(LanFeedbackChannel channel, string message)
    {
        if (_session == null || _session.Mode != MatchMode.LanHost || !_session.HasGuest)
        {
            return;
        }

        using LanPacketWriter writer = new(256);
        LanMessages.WriteCommandFeedback(writer, channel, message);
        _session.SendMessageToGuest(_commandPeer, LanMessages.CommandFeedback, writer);
    }

    private void HandleCommandFeedbackReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (_session == null || _session.Mode != MatchMode.LanGuest)
        {
            return;
        }

        LanMessages.ReadCommandFeedback(reader, out LanFeedbackChannel channel, out string message);
        LastFeedbackMessage = message ?? string.Empty;

        ArenaHudController? hud = FindNodeInContext<ArenaHudController>();
        if (hud != null && !string.IsNullOrEmpty(message))
        {
            if (channel == LanFeedbackChannel.Notice)
            {
                hud.RefuseWithNotice(message);
            }
            else
            {
                hud.RefuseAtCursor(message, Vector2.Zero);
            }
        }
    }

    private T? FindNodeInContext<T>() where T : Node
    {
        Node? searchRoot = _match?.GetParent() ?? GetParent();
        T? found = FindRecursive<T>(searchRoot);
        if (found != null)
        {
            return found;
        }

        Node? scene = GetTree()?.CurrentScene;
        return scene != null && scene != searchRoot ? FindRecursive<T>(scene) : null;
    }

    private static T? FindRecursive<T>(Node? root) where T : Node
    {
        if (root == null || !GodotObject.IsInstanceValid(root))
        {
            return null;
        }

        if (root is T matchNode)
        {
            return matchNode;
        }

        foreach (Node child in root.GetChildren())
        {
            T? found = FindRecursive<T>(child);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }
}

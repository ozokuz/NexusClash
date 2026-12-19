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
using NexusClash.Systems.Combat;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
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

    private MatchController? match;
    private LanSession? session;
    private float snapshotTimer;

    private readonly LanSnapshotSync snapshots = new();
    private readonly LanHostCommandExecutor hostCommands;
    private readonly List<int> sendRobotIdBuffer = new();
    private readonly List<int> receivedRobotIds = new();

    public LanMatchSync()
    {
        hostCommands = new LanHostCommandExecutor(SendFeedbackToGuest, SendPlacementOutcomeToGuest, SendSnapshotToGuest);
    }

    // Observable diagnostics for automated verification.
    public int SnapshotsSent => snapshots.SnapshotsSent;
    public int SnapshotsReceived => snapshots.SnapshotsReceived;
    public int LastReceivedFriendlyRobotCount => snapshots.LastReceivedFriendlyRobotCount;
    public int LastReceivedEnemyRobotCount => snapshots.LastReceivedEnemyRobotCount;
    public int LastReceivedEnemyBuildingCount => snapshots.LastReceivedEnemyBuildingCount;
    public int LastReceivedDepositCount => snapshots.LastReceivedDepositCount;
    public IReadOnlyList<int> LastReceivedEnemyRobotNetIds => snapshots.LastReceivedEnemyRobotNetIds;
    public IReadOnlyList<int> LastReceivedEnemyBuildingNetIds => snapshots.LastReceivedEnemyBuildingNetIds;
    public IReadOnlyList<int> LastReceivedDepositNetIds => snapshots.LastReceivedDepositNetIds;
    public GoodAmounts LastReceivedGuestStockpile => snapshots.LastReceivedGuestStockpile;
    public string LastFeedbackMessage { get; private set; } = string.Empty;
    public int PlacementOutcomesReceived { get; private set; }
    public bool LastPlacementAccepted { get; private set; }
    public PlacementFailureReason LastPlacementFailureReason { get; private set; }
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
        match = controller;
        session = lanSession;
        snapshotTimer = 0f;
        snapshots.Reset();

        if (session == null)
        {
            return;
        }

        UnsubscribeSessionEvents(session);
        SubscribeSessionEvents(session);
        if (session.Mode == MatchMode.LanHost && match != null)
        {
            match.HqDamaged += HandleHostHqDamaged;
            match.CombatRobotStoppedWithNote += HandleHostCombatRobotStoppedWithNote;
            SurrenderSeatsLeftDuringMatch();
        }
    }

    public override void _ExitTree()
    {
        DetachMatchEvents();
        if (session != null)
        {
            UnsubscribeSessionEvents(session);
        }
    }

    private void DetachMatchEvents()
    {
        if (match == null)
        {
            return;
        }

        match.HqDamaged -= HandleHostHqDamaged;
        match.CombatRobotStoppedWithNote -= HandleHostCombatRobotStoppedWithNote;
    }

    public override void _Process(double delta)
    {
        if (match == null || session == null || !session.IsLanMatch)
        {
            return;
        }

        float dt = (float)delta;
        if (session.Mode == MatchMode.LanHost)
        {
            if (session.Phase == LanSessionPhase.Playing && session.HasGuest)
            {
                snapshotTimer += dt;
                if (snapshotTimer >= SnapshotIntervalSeconds)
                {
                    snapshotTimer = 0f;
                    SendSnapshotToGuest();
                }
            }
        }
        else if (session.Mode == MatchMode.LanGuest)
        {
            snapshots.UpdateProxyRobotInterpolation(match, dt);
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
        if (session != null && session.Mode == MatchMode.LanHost)
        {
            snapshotTimer = 0f;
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
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + sendRobotIdBuffer.Count * 4);
        LanMessages.WriteMoveOrder(writer, sendRobotIdBuffer, targetPoint);
        session.SendMessageToHost(LanMessages.CmdMoveOrder, writer);
    }

    public void SendPlaceBuildingToHost(BuildingType buildingType, Vector3 worldPosition, bool keepPlacing)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        using LanPacketWriter writer = new(64);
        LanMessages.WritePlaceBuilding(writer, buildingType, worldPosition, keepPlacing);
        session.SendMessageToHost(LanMessages.CmdPlaceBuilding, writer);
    }

    public void SendAssignWorkerToHost(IReadOnlyList<Robot> robots, Building? station)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (station == null || station.NetId <= 0 || !CollectRobotNetIds(robots, sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + sendRobotIdBuffer.Count * 4);
        LanMessages.WriteAssignWorker(writer, sendRobotIdBuffer, station.NetId);
        session.SendMessageToHost(LanMessages.CmdAssignWorker, writer);
    }

    public void SendBuildOrderToHost(IReadOnlyList<Robot> robots, Building? site)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (site == null || site.NetId <= 0 || !CollectRobotNetIds(robots, sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + sendRobotIdBuffer.Count * 4);
        LanMessages.WriteBuildOrder(writer, sendRobotIdBuffer, site.NetId);
        session.SendMessageToHost(LanMessages.CmdBuildOrder, writer);
    }

    public void SendDeliverCargoToHost(IReadOnlyList<Robot> robots, Building? station)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (station == null || station.NetId <= 0 || !CollectRobotNetIds(robots, sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + sendRobotIdBuffer.Count * 4);
        LanMessages.WriteDeliverCargo(writer, sendRobotIdBuffer, station.NetId);
        session.SendMessageToHost(LanMessages.CmdDeliverCargo, writer);
    }

    public void SendToggleFactoryPauseToHost(Building? factoryBuilding)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (factoryBuilding == null || factoryBuilding.NetId <= 0)
        {
            return;
        }

        using LanPacketWriter writer = new(16);
        LanMessages.WriteToggleFactoryPause(writer, factoryBuilding.NetId);
        session.SendMessageToHost(LanMessages.CmdToggleFactoryPause, writer);
    }

    public void SendRobotFactoryEnqueueToHost(Building? factoryBuilding, RobotType robotType)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (factoryBuilding == null || factoryBuilding.NetId <= 0)
        {
            return;
        }

        using LanPacketWriter writer = new(16);
        LanMessages.WriteRobotFactoryEnqueue(writer, factoryBuilding.NetId, robotType);
        session.SendMessageToHost(LanMessages.CmdRobotFactoryEnqueue, writer);
    }

    public void SendRobotFactoryCancelWaitingToHost(Building? factoryBuilding, int waitingIndex)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (factoryBuilding == null || factoryBuilding.NetId <= 0 || waitingIndex < 0)
        {
            return;
        }

        using LanPacketWriter writer = new(16);
        LanMessages.WriteRobotFactoryCancelWaiting(writer, factoryBuilding.NetId, waitingIndex);
        session.SendMessageToHost(LanMessages.CmdRobotFactoryCancelWaiting, writer);
    }

    public void SendAttackOrderToHost(IReadOnlyList<Robot> robots, SideEntity? target)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (target == null || !target.IsAlive || target.NetId <= 0 || !CollectRobotNetIds(robots, sendRobotIdBuffer))
        {
            return;
        }

        using LanPacketWriter writer = new(32 + sendRobotIdBuffer.Count * 4);
        LanMessages.WriteAttackOrder(writer, sendRobotIdBuffer, target.NetId);
        session.SendMessageToHost(LanMessages.CmdAttackOrder, writer);
    }

    public void SendRearmOrderToHost(IReadOnlyList<Robot> robots, Building? munitionsFactory)
    {
        if (session == null || session.Mode != MatchMode.LanGuest || !session.IsGameplayReady)
        {
            return;
        }

        if (!CollectRobotNetIds(robots, sendRobotIdBuffer))
        {
            return;
        }

        int factoryNetId = munitionsFactory != null && munitionsFactory.NetId > 0 ? munitionsFactory.NetId : 0;
        using LanPacketWriter writer = new(32 + sendRobotIdBuffer.Count * 4);
        LanMessages.WriteRearmOrder(writer, sendRobotIdBuffer, factoryNetId);
        session.SendMessageToHost(LanMessages.CmdRearmOrder, writer);
    }

    /// <summary>Builds the snapshot the Guest holding <paramref name="viewer"/>'s Seat receives (Orange, the 1v1 Guest's, unless given); null builds a Spectator's.</summary>
    public void BuildGuestSnapshot(LanStateSnapshot target, SideId? viewer = SideId.Orange) => snapshots.BuildSnapshot(match!, target, viewer);
    public void SendSnapshotToGuest() => snapshots.SendSnapshotsToGuests(match, session, ViewerOf);
    public void ApplyGuestSnapshot(LanStateSnapshot snapshot) => snapshots.ApplyGuestSnapshot(match!, snapshot, IsInsideTree());

    private void HandleStateSnapshotReceived(ulong senderClientId, LanPacketReader reader) =>
        snapshots.HandleStateSnapshotReceived(match, session, reader, IsInsideTree());

    private void HandleMoveOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadMoveOrder(reader, receivedRobotIds, out Vector3 targetPoint);
        ExecuteValidatedMoveOrderForSide(side, receivedRobotIds, targetPoint, sendFeedbackToGuest: true);
    }

    public MoveOrderResult ExecuteValidatedMoveOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, Vector3 targetPoint, bool sendFeedbackToGuest) =>
        hostCommands.ExecuteMoveOrder(match!, senderSide, robotNetIds, targetPoint, sendFeedbackToGuest);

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
        hostCommands.ExecutePlaceBuilding(match!, senderSide, buildingType, worldPosition, keepPlacing, out placedBuilding, out validation, sendOutcomeToGuest);

    private void SendPlacementOutcomeToGuest(bool accepted, PlacementFailureReason reason, string message, Vector3 placementPosition, bool keepPlacing)
    {
        if (session == null || session.Mode != MatchMode.LanHost || !session.HasGuest)
        {
            return;
        }

        using LanPacketWriter writer = new(256);
        LanMessages.WritePlacementOutcome(writer, accepted, reason, message, placementPosition, keepPlacing);
        session.SendMessageToGuest(commandPeer, LanMessages.PlacementOutcome, writer);
    }

    private void HandlePlacementOutcomeReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (session == null || session.Mode != MatchMode.LanGuest)
        {
            return;
        }

        LanMessages.ReadPlacementOutcome(reader, out bool accepted, out PlacementFailureReason reason, out string message, out Vector3 placementPosition, out bool keepPlacing);
        ApplyPlacementOutcomeOnGuest(accepted, reason, message, placementPosition, keepPlacing);
    }

    public void ApplyPlacementOutcomeOnGuest(bool accepted, PlacementFailureReason reason, string? message, Vector3 placementPosition, bool keepPlacing)
    {
        PlacementOutcomesReceived++;
        LastPlacementAccepted = accepted;
        LastPlacementFailureReason = reason;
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

        LanMessages.ReadAssignWorker(reader, receivedRobotIds, out int stationNetId);
        ExecuteValidatedAssignWorkerForSide(side, receivedRobotIds, stationNetId, sendFeedbackToGuest: true);
    }

    public AssignWorkerOrderResult ExecuteValidatedAssignWorkerForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int stationNetId, bool sendFeedbackToGuest) =>
        hostCommands.ExecuteAssignWorker(match!, senderSide, robotNetIds, stationNetId, sendFeedbackToGuest);

    private void HandleBuildOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadBuildOrder(reader, receivedRobotIds, out int siteNetId);
        ExecuteValidatedBuildOrderForSide(side, receivedRobotIds, siteNetId, sendFeedbackToGuest: true);
    }

    public BuildOrderResult ExecuteValidatedBuildOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int siteNetId, bool sendFeedbackToGuest) =>
        hostCommands.ExecuteBuildOrder(match!, senderSide, robotNetIds, siteNetId, sendFeedbackToGuest);

    private void HandleDeliverCargoReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadDeliverCargo(reader, receivedRobotIds, out int stationNetId);
        ExecuteValidatedDeliverCargoForSide(side, receivedRobotIds, stationNetId, sendFeedbackToGuest: true);
    }

    public DeliverCargoOrderResult ExecuteValidatedDeliverCargoForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int stationNetId, bool sendFeedbackToGuest) =>
        hostCommands.ExecuteDeliverCargo(match!, senderSide, robotNetIds, stationNetId, sendFeedbackToGuest);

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
        hostCommands.ExecuteToggleFactoryPause(match!, senderSide, buildingNetId, sendFeedbackToGuest);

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
        hostCommands.ExecuteRobotFactoryEnqueue(match!, senderSide, buildingNetId, robotType, sendFeedbackToGuest);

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
        hostCommands.ExecuteRobotFactoryCancelWaiting(match!, senderSide, buildingNetId, waitingIndex, sendFeedbackToGuest);

    private void HandleAttackOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadAttackOrder(reader, receivedRobotIds, out int targetNetId);
        ExecuteValidatedAttackOrderForSide(side, receivedRobotIds, targetNetId, sendFeedbackToGuest: true);
    }

    public AttackOrderResult ExecuteValidatedAttackOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int targetNetId, bool sendFeedbackToGuest) =>
        hostCommands.ExecuteAttackOrder(match!, senderSide, robotNetIds, targetNetId, sendFeedbackToGuest);

    private void HandleRearmOrderReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (!TryGetCommandSide(senderClientId, out SideId side))
        {
            return;
        }

        LanMessages.ReadRearmOrder(reader, receivedRobotIds, out int munitionsFactoryNetId);
        ExecuteValidatedRearmOrderForSide(side, receivedRobotIds, munitionsFactoryNetId, sendFeedbackToGuest: true);
    }

    public RearmOrderResult ExecuteValidatedRearmOrderForSide(SideId senderSide, IReadOnlyList<int> robotNetIds, int munitionsFactoryNetId, bool sendFeedbackToGuest) =>
        hostCommands.ExecuteRearmOrder(match!, senderSide, robotNetIds, munitionsFactoryNetId, sendFeedbackToGuest);

    private void HandleCombatShotEventReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (session == null || session.Mode != MatchMode.LanGuest)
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
        if (session == null || session.Mode != MatchMode.LanHost || hq == null || hq.Side == session.LocalSeat)
        {
            return;
        }

        if (hq.Side == SideId.Orange)
        {
            HqAlertsSentToGuest++;
        }

        foreach (ulong guest in session.GuestPeerIds)
        {
            if (session.SeatOf(guest) != hq.Side)
            {
                continue;
            }

            using LanPacketWriter writer = new(16);
            LanMessages.WriteHqDamagedAlert(writer, damage);
            session.SendMessageToGuest(guest, LanMessages.HqDamagedAlert, writer);
        }
    }

    private void HandleHqDamagedAlertReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (session == null || session.Mode != MatchMode.LanGuest)
        {
            return;
        }

        LanMessages.ReadHqDamagedAlert(reader, out int damage);
        ApplyHqDamagedAlertOnGuest(damage);
    }

    public void ApplyHqDamagedAlertOnGuest(int damage)
    {
        HqAlertsReceived++;
        if (match != null)
        {
            match.NotifyReplicatedHqDamaged(match.LocalSide, damage);
        }
    }

    private void HandleHostCombatRobotStoppedWithNote(CombatRobotLogic combat, string note)
    {
        if (session == null || session.Mode != MatchMode.LanHost || combat == null || string.IsNullOrEmpty(note))
        {
            return;
        }

        if (combat.GetParent() is not Robot robot)
        {
            return;
        }

        foreach (ulong guest in session.GuestPeerIds)
        {
            if (session.SeatOf(guest) != robot.Side)
            {
                continue;
            }

            using LanPacketWriter writer = new(256);
            LanMessages.WriteCommandFeedback(writer, LanFeedbackChannel.Notice, note);
            session.SendMessageToGuest(guest, LanMessages.CommandFeedback, writer);
        }
    }

    private void SendFeedbackToGuest(LanFeedbackChannel channel, string message)
    {
        if (session == null || session.Mode != MatchMode.LanHost || !session.HasGuest)
        {
            return;
        }

        using LanPacketWriter writer = new(256);
        LanMessages.WriteCommandFeedback(writer, channel, message);
        session.SendMessageToGuest(commandPeer, LanMessages.CommandFeedback, writer);
    }

    private void HandleCommandFeedbackReceived(ulong senderClientId, LanPacketReader reader)
    {
        if (session == null || session.Mode != MatchMode.LanGuest)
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
        Node? searchRoot = match?.GetParent() ?? GetParent();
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

using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;

namespace NexusClash.Systems.Lan;

public sealed partial class LanSession
{
    private void SendNamedPacket(int targetPeerId, string messageName, byte[]? payload)
    {
        if (peer == null || peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Disconnected)
        {
            return;
        }

        using LanPacketWriter envelope = new(32 + (payload != null ? payload.Length : 0));
        envelope.Write(messageName);
        if (payload != null && payload.Length > 0)
        {
            envelope.Write(payload.Length);
            byte[] packet = new byte[envelope.Length + payload.Length];
            byte[] header = envelope.ToArray();
            Buffer.BlockCopy(header, 0, packet, 0, header.Length);
            Buffer.BlockCopy(payload, 0, packet, header.Length, payload.Length);
            peer.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
            peer.TransferChannel = 0;
            peer.SetTargetPeer(targetPeerId);
            peer.PutPacket(packet);
        }
        else
        {
            envelope.Write(0);
            peer.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
            peer.TransferChannel = 0;
            peer.SetTargetPeer(targetPeerId);
            peer.PutPacket(envelope.ToArray());
        }
    }

    private void PollTransport(float dt)
    {
        if (peer == null)
        {
            return;
        }

        // A peer Godot already closed (the other side left) must not be polled again.
        if (peer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected)
        {
            // Disconnect callbacks fire from inside Poll(); a shutdown they trigger must not free the
            // peer while ENet is still iterating it, so the peer is closed after Poll() returns.
            pollingPeer = peer;
            try
            {
                peer.Poll();
            }
            finally
            {
                pollingPeer = null;
                CloseRetiredPeer();
            }
        }

        if (peer == null)
        {
            return;
        }

        if (mode == MatchMode.LanHost)
        {
            TickJoiningGuest(dt);
        }

        if (mode == MatchMode.LanGuest)
        {
            MultiplayerPeer.ConnectionStatus status = peer.GetConnectionStatus();
            if (status == MultiplayerPeer.ConnectionStatus.Connected && lastGuestStatus != MultiplayerPeer.ConnectionStatus.Connected)
            {
                lastGuestStatus = status;
                ENetPacketPeer? hostPacketPeer = peer.GetPeer((int)HostPeerId);
                hostPacketPeer?.SetTimeout(32, 3000, 5000);
                if (phase == LanSessionPhase.Connecting)
                {
                    SetPhase(LanSessionPhase.Connecting, "Connected to Host. Joining Match setup...");
                    SendJoinRequest();
                }
            }
            else if (status == MultiplayerPeer.ConnectionStatus.Disconnected)
            {
                lastGuestStatus = status;
                HandleGuestDisconnected();
                return;
            }
            else if (status == MultiplayerPeer.ConnectionStatus.Connecting)
            {
                lastGuestStatus = status;
                connectElapsed += dt;
                if (connectElapsed >= ConnectTimeoutSeconds && phase == LanSessionPhase.Connecting)
                {
                    string reason = $"Could not connect to {hostAddressDisplay}.";
                    ShutdownSession(silent: true);
                    lastError = reason;
                    SetPhase(LanSessionPhase.Idle, reason);
                    return;
                }
            }
        }

        while (peer != null && peer.GetAvailablePacketCount() > 0)
        {
            int senderPeerId = peer.GetPacketPeer();
            byte[] rawPacket = peer.GetPacket();
            if (rawPacket == null || rawPacket.Length == 0)
            {
                continue;
            }

            DispatchRawPacket((ulong)senderPeerId, rawPacket);
        }
    }

    private void DispatchRawPacket(ulong senderClientId, byte[] rawPacket)
    {
        try
        {
            using LanPacketReader envelope = new(rawPacket);
            string messageName = envelope.ReadString();
            int payloadLength = envelope.ReadInt32();
            if (!messageHandlers.TryGetValue(messageName, out Action<ulong, LanPacketReader>? handler))
            {
                return;
            }

            int headerBytes = rawPacket.Length - payloadLength;
            if (payloadLength < 0 || headerBytes < 0 || headerBytes > rawPacket.Length)
            {
                return;
            }

            using LanPacketReader payloadReader = new(rawPacket, headerBytes, payloadLength);
            handler(senderClientId, payloadReader);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"LanSession: Failed to decode raw ENet packet: {ex.Message}");
        }
    }

    private void BindPeerCallbacks()
    {
        if (peer == null || peerCallbacksBound)
        {
            return;
        }

        peer.PeerConnected += HandlePeerConnected;
        peer.PeerDisconnected += HandlePeerDisconnected;
        peerCallbacksBound = true;
    }

    private void UnbindPeerCallbacks()
    {
        if (peer == null || !peerCallbacksBound)
        {
            return;
        }

        peer.PeerConnected -= HandlePeerConnected;
        peer.PeerDisconnected -= HandlePeerDisconnected;
        peerCallbacksBound = false;
    }

    private void ShutdownTransportOnly()
    {
        messageHandlers.Clear();
        joiningGuests.Clear();
        if (peer != null)
        {
            UnbindPeerCallbacks();
            retiredPeer = peer;
            peer = null;
            if (pollingPeer == null)
            {
                CloseRetiredPeer();
            }
        }
        lastGuestStatus = MultiplayerPeer.ConnectionStatus.Disconnected;
    }

    private void CloseRetiredPeer()
    {
        if (retiredPeer == null)
        {
            return;
        }

        if (retiredPeer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected)
        {
            retiredPeer.Close();
        }

        retiredPeer.Dispose();
        retiredPeer = null;
    }

    private void RegisterMessageHandlers()
    {
        messageHandlers.Clear();
        messageHandlers[LanMessages.LoadArena] = HandleLoadArenaMessage;
        messageHandlers[LanMessages.ArenaReady] = HandleArenaReadyMessage;
        messageHandlers[LanMessages.MatchStart] = HandleMatchStartMessage;
        messageHandlers[LanMessages.StateSnapshot] = HandleStateSnapshotMessage;
        messageHandlers[LanMessages.CmdMoveOrder] = HandleMoveOrderMessage;
        messageHandlers[LanMessages.CmdPlaceBuilding] = HandlePlaceBuildingMessage;
        messageHandlers[LanMessages.PlacementOutcome] = HandlePlacementOutcomeMessage;
        messageHandlers[LanMessages.CmdAssignWorker] = HandleAssignWorkerMessage;
        messageHandlers[LanMessages.CmdBuildOrder] = HandleBuildOrderMessage;
        messageHandlers[LanMessages.CmdDeliverCargo] = HandleDeliverCargoMessage;
        messageHandlers[LanMessages.CmdToggleFactoryPause] = HandleToggleFactoryPauseMessage;
        messageHandlers[LanMessages.CmdBuildingRemoval] = HandleBuildingRemovalMessage;
        messageHandlers[LanMessages.CmdRobotFactoryEnqueue] = HandleRobotFactoryEnqueueMessage;
        messageHandlers[LanMessages.CmdRobotFactoryCancelWaiting] = HandleRobotFactoryCancelWaitingMessage;
        messageHandlers[LanMessages.CmdAttackOrder] = HandleAttackOrderMessage;
        messageHandlers[LanMessages.CmdRearmOrder] = HandleRearmOrderMessage;
        messageHandlers[LanMessages.CmdAttackMoveOrder] = HandleAttackMoveOrderMessage;
        messageHandlers[LanMessages.CmdSetAutoRearm] = HandleSetAutoRearmMessage;
        messageHandlers[LanMessages.CmdQueuedOrder] = HandleQueuedOrderMessage;
        messageHandlers[LanMessages.CombatShotEvent] = HandleCombatShotEventMessage;
        messageHandlers[LanMessages.HqDamagedAlert] = HandleHqDamagedAlertMessage;
        messageHandlers[LanMessages.MatchResultEvent] = HandleMatchResultMessage;
        messageHandlers[LanMessages.CommandFeedback] = HandleCommandFeedbackMessage;
        messageHandlers[LanMessages.MatchLeave] = HandleMatchLeaveMessage;
        messageHandlers[LanMessages.CmdSurrender] = HandleSurrenderMessage;
        messageHandlers[LanMessages.MatchSettingsUpdate] = HandleMatchSettingsMessage;
        messageHandlers[LanMessages.MatchClosed] = HandleMatchClosedMessage;
        messageHandlers[LanMessages.GuestLeave] = HandleGuestLeaveMessage;
        messageHandlers[LanMessages.ReturnToMatchSetup] = HandleReturnToMatchSetupMessage;
        messageHandlers[LanMessages.JoinRequest] = HandleJoinRequestMessage;
        messageHandlers[LanMessages.JoinRejected] = HandleJoinRejectedMessage;
        messageHandlers[LanMessages.Roster] = HandleRosterMessage;
        messageHandlers[LanMessages.CmdTakeSeat] = HandleTakeSeatMessage;
        messageHandlers[LanMessages.SidesDefeated] = HandleSidesDefeatedMessage;
        messageHandlers[LanMessages.ReplayFile] = HandleReplayFileMessage;
    }

    private void HandlePeerDisconnected(long peerId)
    {
        if (isLeaving)
        {
            return;
        }

        if (mode == MatchMode.LanHost)
        {
            if (ForgetJoiningGuest(peerId))
            {
                return;
            }

            // A Guest dropping never ends the match (ADR 0010); a seated one surrenders.
            RemoveGuest(peerId, GuestLeftReason.Disconnected, "Guest disconnected.");
        }
        else if (mode == MatchMode.LanGuest)
        {
            if (peerId == HostPeerId)
            {
                HandleGuestDisconnected();
            }
        }
    }

    private void HandleGuestDisconnected()
    {
        // A deliberate leave is already shutting down; the Host dropping us must not cancel its completion.
        if (isLeaving)
        {
            return;
        }

        if (phase == LanSessionPhase.Connecting)
        {
            string reason = $"Could not connect to {hostAddressDisplay}.";
            ShutdownSession(silent: true);
            lastError = reason;
            SetPhase(LanSessionPhase.Idle, reason);
        }
        else if (phase == LanSessionPhase.InMatchSetup || phase == LanSessionPhase.OnResultScreen)
        {
            EndSessionWithTitleNotice("Connection to Host lost.");
        }
        else if (phase == LanSessionPhase.LoadingArena || phase == LanSessionPhase.Playing)
        {
            InterruptConnection("Connection to Host lost.");
        }
    }

    private void HandleMatchLeaveMessage(ulong senderClientId, LanPacketReader reader)
    {
        LanMessages.ReadReason(reader, out string reason);
        if (mode == MatchMode.LanHost)
        {
            string guestReason = string.IsNullOrEmpty(reason) ? "Guest left the match." : reason;
            RemoveGuest((long)senderClientId, GuestLeftReason.Disconnected, guestReason);
        }
        else if (mode == MatchMode.LanGuest)
        {
            // On the result screen the match already ended with its reason (a mid-match Quit to
            // title is a Surrender); the Host leaving afterwards is just status, like "Guest left.".
            if (phase == LanSessionPhase.OnResultScreen)
            {
                EndSessionWithTitleNotice("Host left.");
            }
            else
            {
                InterruptConnection(string.IsNullOrEmpty(reason) ? "Host left the match." : reason);
            }
        }
    }

    private void InterruptConnection(string reason, bool allowFromAnyLanPhase = false)
    {
        var activeMatch = MatchController.FindFor(this);
        if (isLeaving || matchEnded || (activeMatch != null && activeMatch.HasMatchEnded))
        {
            return;
        }

        if (!allowFromAnyLanPhase && phase != LanSessionPhase.LoadingArena && phase != LanSessionPhase.Playing)
        {
            return;
        }

        if (phase == LanSessionPhase.Interrupted)
        {
            return;
        }

        string finalReason = string.IsNullOrEmpty(reason) ? "Connection lost." : reason;
        ForgetRoster();

        // Release network resources immediately so ports and callbacks do not leak,
        // while keeping phase == Interrupted until the player returns to Title.
        ShutdownTransportOnly();

        SetPhase(LanSessionPhase.Interrupted, finalReason);
        ConnectionInterrupted?.Invoke(finalReason);
    }

    private void HandleLoadArenaMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode != MatchMode.LanGuest)
        {
            return;
        }

        SetPhase(LanSessionPhase.LoadingArena, "Loading arena...");
        // The Host runs the match (ADR 0001); its settings are applied here only so the Guest's
        // arena is built from the same Match settings it was shown.
        SceneRoutes.LoadMatchScene(hostMatchSettings);
    }

    private void HandleArenaReadyMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode != MatchMode.LanHost || !guests.TryGetValue((long)senderClientId, out GuestSlot? guest))
        {
            return;
        }

        guest.ArenaLoaded = true;
        TryBeginArenaPlay();
    }

    private void HandleMatchStartMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode != MatchMode.LanGuest)
        {
            return;
        }

        SetPhase(LanSessionPhase.Playing, "Match started.");
        MatchStarted?.Invoke();
    }

    private void HandleStateSnapshotMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanGuest)
        {
            StateSnapshotReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleMoveOrderMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            MoveOrderReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandlePlaceBuildingMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            PlaceBuildingReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandlePlacementOutcomeMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanGuest)
        {
            PlacementOutcomeReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleAssignWorkerMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            AssignWorkerReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleBuildOrderMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            BuildOrderReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleDeliverCargoMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            DeliverCargoReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleToggleFactoryPauseMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            ToggleFactoryPauseReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleRobotFactoryEnqueueMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            RobotFactoryEnqueueReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleRobotFactoryCancelWaitingMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            RobotFactoryCancelWaitingReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleAttackOrderMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            AttackOrderReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleRearmOrderMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost)
        {
            RearmOrderReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleCombatShotEventMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanGuest)
        {
            CombatShotEventReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleHqDamagedAlertMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanGuest)
        {
            HqDamagedAlertReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleMatchResultMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode != MatchMode.LanGuest)
        {
            return;
        }

        NotifyMatchEnded();
        MatchResultReceived?.Invoke(senderClientId, reader);
    }

    private void HandleSurrenderMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanHost && SeatOf(senderClientId) is SideId side)
        {
            SurrenderReceived?.Invoke(side);
        }
    }

    private void HandleSidesDefeatedMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanGuest)
        {
            SidesDefeatedReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleCommandFeedbackMessage(ulong senderClientId, LanPacketReader reader)
    {
        if (mode == MatchMode.LanGuest)
        {
            CommandFeedbackReceived?.Invoke(senderClientId, reader);
        }
    }

    private void TryBeginArenaPlay()
    {
        if (mode != MatchMode.LanHost || phase != LanSessionPhase.LoadingArena)
        {
            return;
        }

        if (!hostArenaLoaded)
        {
            return;
        }

        foreach (GuestSlot guest in guests.Values)
        {
            if (!guest.ArenaLoaded)
            {
                return;
            }
        }

        SetPhase(LanSessionPhase.Playing, "Match started.");
        foreach (ulong guest in GuestPeerIds)
        {
            SendEmptyMessage(LanMessages.MatchStart, (int)guest);
        }

        MatchStarted?.Invoke();
    }

    private void SendEmptyMessage(string messageName, int targetPeerId)
    {
        if (!IsListening)
        {
            return;
        }

        using LanPacketWriter writer = new(4);
        writer.Write((byte)1);
        SendNamedPacket(targetPeerId, messageName, writer.ToArray());
    }

    private void SendReasonMessage(string messageName, int targetPeerId, string reason)
    {
        if (!IsListening)
        {
            return;
        }

        using LanPacketWriter writer = new(128);
        LanMessages.WriteReason(writer, reason);
        SendNamedPacket(targetPeerId, messageName, writer.ToArray());
    }

    private void SetPhase(LanSessionPhase nextPhase, string message)
    {
        phase = nextPhase;
        statusMessage = message ?? string.Empty;
        StateChanged?.Invoke(phase, statusMessage);
    }

    public static string FormatAddress(string ip, ushort port)
    {
        return $"{ip}:{port}";
    }

    public static bool TryParseAddress(string input, out string ip, out ushort port, out string error)
    {
        ip = string.Empty;
        port = DefaultPort;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(input))
        {
            error = "Enter a Host address (for example 192.168.1.10:7777).";
            return false;
        }

        string trimmed = input.Trim();
        string hostPart = trimmed;
        int colonIndex = trimmed.LastIndexOf(':');
        if (colonIndex > 0)
        {
            hostPart = trimmed.Substring(0, colonIndex).Trim();
            string portPart = trimmed.Substring(colonIndex + 1).Trim();
            if (!ushort.TryParse(portPart, out port) || port == 0)
            {
                error = "Port must be a number between 1 and 65535.";
                return false;
            }
        }

        if (string.Equals(hostPart, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            ip = "127.0.0.1";
            return true;
        }

        if (IPAddress.TryParse(hostPart, out IPAddress? parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
        {
            ip = parsed.ToString();
            return true;
        }

        error = "Enter a valid IPv4 address (for example 192.168.1.10 or 127.0.0.1:7777).";
        return false;
    }

    public static string ResolveLocalLanIpv4()
    {
        try
        {
            string? fallback = null;
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback
                    || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                IPInterfaceProperties props = ni.GetIPProperties();
                foreach (UnicastIPAddressInformation unicast in props.UnicastAddresses)
                {
                    IPAddress addr = unicast.Address;
                    if (addr.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(addr))
                    {
                        continue;
                    }

                    byte[] bytes = addr.GetAddressBytes();
                    // Skip link-local 169.254.x.x if a real LAN address exists.
                    if (bytes[0] == 169 && bytes[1] == 254)
                    {
                        continue;
                    }

                    bool isPrivateLan = bytes[0] == 192 && bytes[1] == 168
                        || bytes[0] == 10
                        || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31);

                    if (isPrivateLan)
                    {
                        return addr.ToString();
                    }

                    fallback ??= addr.ToString();
                }
            }

            if (!string.IsNullOrEmpty(fallback))
            {
                return fallback;
            }
        }
        catch (Exception)
        {
            // Fall back to loopback if network interface enumeration fails.
        }

        return "127.0.0.1";
    }
}

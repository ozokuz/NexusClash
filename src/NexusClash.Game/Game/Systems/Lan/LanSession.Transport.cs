using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

public sealed partial class LanSession
{
    private void SendNamedPacket(int targetPeerId, string messageName, byte[]? payload)
    {
        if (_peer == null || _peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Disconnected)
        {
            return;
        }

        using PacketWriter envelope = new(32 + (payload != null ? payload.Length : 0));
        envelope.Write(messageName);
        if (payload != null && payload.Length > 0)
        {
            envelope.Write(payload.Length);
            byte[] packet = new byte[envelope.Length + payload.Length];
            byte[] header = envelope.ToArray();
            Buffer.BlockCopy(header, 0, packet, 0, header.Length);
            Buffer.BlockCopy(payload, 0, packet, header.Length, payload.Length);
            _peer.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
            _peer.TransferChannel = 0;
            _peer.SetTargetPeer(targetPeerId);
            _peer.PutPacket(packet);
        }
        else
        {
            envelope.Write(0);
            _peer.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
            _peer.TransferChannel = 0;
            _peer.SetTargetPeer(targetPeerId);
            _peer.PutPacket(envelope.ToArray());
        }
    }

    private void PollTransport(float dt)
    {
        if (_peer == null)
        {
            return;
        }

        // A peer Godot already closed (the other side left) must not be polled again.
        if (_peer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected)
        {
            // Disconnect callbacks fire from inside Poll(); a shutdown they trigger must not free the
            // peer while ENet is still iterating it, so the peer is closed after Poll() returns.
            _pollingPeer = _peer;
            try
            {
                _peer.Poll();
            }
            finally
            {
                _pollingPeer = null;
                CloseRetiredPeer();
            }
        }

        if (_peer == null)
        {
            return;
        }

        if (_mode == NetworkRole.LanHost)
        {
            TickJoiningGuest(dt);
        }

        if (_mode == NetworkRole.LanGuest)
        {
            MultiplayerPeer.ConnectionStatus status = _peer.GetConnectionStatus();
            if (status == MultiplayerPeer.ConnectionStatus.Connected && _lastGuestStatus != MultiplayerPeer.ConnectionStatus.Connected)
            {
                _lastGuestStatus = status;
                ApplyPeerTimeout((int)HostPeerId);
                if (_phase == LanSessionPhase.Connecting)
                {
                    SetPhase(LanSessionPhase.Connecting, "Connected to Host. Joining Match setup...");
                    SendJoinRequest();
                }
            }
            else if (status == MultiplayerPeer.ConnectionStatus.Disconnected)
            {
                _lastGuestStatus = status;
                HandleGuestDisconnected();
                return;
            }
            else if (status == MultiplayerPeer.ConnectionStatus.Connecting)
            {
                _lastGuestStatus = status;
                _connectElapsed += dt;
                if (_connectElapsed >= ConnectTimeoutSeconds && _phase == LanSessionPhase.Connecting)
                {
                    string reason = $"Could not connect to {_hostAddressDisplay}.";
                    ShutdownSession(silent: true);
                    _lastError = reason;
                    SetPhase(LanSessionPhase.Idle, reason);
                    return;
                }
            }
        }

        while (_peer != null && _peer.GetAvailablePacketCount() > 0)
        {
            int senderPeerId = _peer.GetPacketPeer();
            byte[] rawPacket = _peer.GetPacket();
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
            using PacketReader envelope = new(rawPacket);
            string messageName = envelope.ReadString();
            int payloadLength = envelope.ReadInt32();
            if (!_messageHandlers.TryGetValue(messageName, out Action<ulong, PacketReader>? handler))
            {
                return;
            }

            int headerBytes = rawPacket.Length - payloadLength;
            if (payloadLength < 0 || headerBytes < 0 || headerBytes > rawPacket.Length)
            {
                return;
            }

            using PacketReader payloadReader = new(rawPacket, headerBytes, payloadLength);
            handler(senderClientId, payloadReader);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"LanSession: Failed to decode raw ENet packet: {ex.Message}");
        }
    }

    private void BindPeerCallbacks()
    {
        if (_peer == null || _peerCallbacksBound)
        {
            return;
        }

        _peer.PeerConnected += HandlePeerConnected;
        _peer.PeerDisconnected += HandlePeerDisconnected;
        _peerCallbacksBound = true;
    }

    private void UnbindPeerCallbacks()
    {
        if (_peer == null || !_peerCallbacksBound)
        {
            return;
        }

        _peer.PeerConnected -= HandlePeerConnected;
        _peer.PeerDisconnected -= HandlePeerDisconnected;
        _peerCallbacksBound = false;
    }

    private void ShutdownTransportOnly()
    {
        _messageHandlers.Clear();
        _joiningGuests.Clear();
        if (_peer != null)
        {
            UnbindPeerCallbacks();
            _retiredPeer = _peer;
            _peer = null;
            if (_pollingPeer == null)
            {
                CloseRetiredPeer();
            }
        }
        _lastGuestStatus = MultiplayerPeer.ConnectionStatus.Disconnected;
    }

    private void CloseRetiredPeer()
    {
        if (_retiredPeer == null)
        {
            return;
        }

        if (_retiredPeer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected)
        {
            _retiredPeer.Close();
        }

        _retiredPeer.Dispose();
        _retiredPeer = null;
    }

    private void RegisterMessageHandlers()
    {
        _messageHandlers.Clear();
        _messageHandlers[LanMessages.LoadArena] = HandleLoadArenaMessage;
        _messageHandlers[LanMessages.ArenaReady] = HandleArenaReadyMessage;
        _messageHandlers[LanMessages.MatchStart] = HandleMatchStartMessage;
        _messageHandlers[LanMessages.StateSnapshot] = HandleStateSnapshotMessage;
        _messageHandlers[LanMessages.SnapshotMissed] = HandleSnapshotMissedMessage;
        _messageHandlers[LanMessages.CmdOrder] = HandleOrderMessage;
        _messageHandlers[LanMessages.OrderOutcome] = HandleOrderOutcomeMessage;
        _messageHandlers[LanMessages.PlacementQuery] = HandlePlacementQueryMessage;
        _messageHandlers[LanMessages.PlacementAnswer] = HandlePlacementAnswerMessage;
        _messageHandlers[LanMessages.MatchLeave] = HandleMatchLeaveMessage;
        _messageHandlers[LanMessages.MatchSettingsUpdate] = HandleMatchSettingsMessage;
        _messageHandlers[LanMessages.MatchClosed] = HandleMatchClosedMessage;
        _messageHandlers[LanMessages.GuestLeave] = HandleGuestLeaveMessage;
        _messageHandlers[LanMessages.ReturnToMatchSetup] = HandleReturnToMatchSetupMessage;
        _messageHandlers[LanMessages.JoinRequest] = HandleJoinRequestMessage;
        _messageHandlers[LanMessages.JoinRejected] = HandleJoinRejectedMessage;
        _messageHandlers[LanMessages.Roster] = HandleRosterMessage;
        _messageHandlers[LanMessages.CmdTakeSeat] = HandleTakeSeatMessage;
        _messageHandlers[LanMessages.ReplayFile] = HandleReplayFileMessage;
    }

    private void HandlePeerDisconnected(long peerId)
    {
        if (_isLeaving)
        {
            return;
        }

        if (_mode == NetworkRole.LanHost)
        {
            if (ForgetJoiningGuest(peerId))
            {
                return;
            }

            // A Guest dropping never ends the match (ADR 0010); a seated one surrenders.
            RemoveGuest(peerId, GuestLeftReason.Disconnected, "Guest disconnected.");
        }
        else if (_mode == NetworkRole.LanGuest)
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
        if (_isLeaving)
        {
            return;
        }

        if (_phase == LanSessionPhase.Connecting)
        {
            string reason = $"Could not connect to {_hostAddressDisplay}.";
            ShutdownSession(silent: true);
            _lastError = reason;
            SetPhase(LanSessionPhase.Idle, reason);
        }
        else if (_phase == LanSessionPhase.InMatchSetup || _phase == LanSessionPhase.OnResultScreen)
        {
            EndSessionWithTitleNotice("Connection to Host lost.");
        }
        else if (_phase == LanSessionPhase.LoadingArena || _phase == LanSessionPhase.Playing)
        {
            InterruptConnection("Connection to Host lost.");
        }
    }

    private void HandleMatchLeaveMessage(ulong senderClientId, PacketReader reader)
    {
        LanMessages.ReadReason(reader, out string reason);
        if (_mode == NetworkRole.LanHost)
        {
            string guestReason = string.IsNullOrEmpty(reason) ? "Guest left the match." : reason;
            RemoveGuest((long)senderClientId, GuestLeftReason.Disconnected, guestReason);
        }
        else if (_mode == NetworkRole.LanGuest)
        {
            // On the result screen the match already ended with its reason (a mid-match Quit to
            // title is a Surrender); the Host leaving afterwards is just status, like "Guest left.".
            if (_phase == LanSessionPhase.OnResultScreen)
            {
                EndSessionWithTitleNotice("Host left.");
            }
            else
            {
                InterruptConnection(string.IsNullOrEmpty(reason) ? "Host left the match." : reason);
            }
        }
    }

    private void InterruptConnection(string reason)
    {
        var activeMatch = MatchController.FindFor(this);
        if (_isLeaving || _matchEnded || (activeMatch != null && activeMatch.HasMatchEnded))
        {
            return;
        }

        if (_phase != LanSessionPhase.LoadingArena && _phase != LanSessionPhase.Playing)
        {
            return;
        }

        if (_phase == LanSessionPhase.Interrupted)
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

    private void HandleLoadArenaMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanGuest)
        {
            return;
        }

        SetPhase(LanSessionPhase.LoadingArena, "Loading arena...");
        // The Host runs the match (ADR 0001); its settings are applied here only so the Guest's
        // arena is built from the same Match settings it was shown.
        SceneRoutes.LoadMatchScene(_hostMatchSettings);
    }

    private void HandleArenaReadyMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanHost || !_guests.TryGetValue((long)senderClientId, out GuestSlot? guest))
        {
            return;
        }

        guest.ArenaLoaded = true;
        TryBeginArenaPlay();
    }

    private void HandleMatchStartMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanGuest)
        {
            return;
        }

        SetPhase(LanSessionPhase.Playing, "Match started.");
        MatchStarted?.Invoke();
    }

    private void HandleStateSnapshotMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanGuest)
        {
            StateSnapshotReceived?.Invoke(senderClientId, reader);
        }
    }

    private void HandleSnapshotMissedMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode == NetworkRole.LanHost)
        {
            SnapshotMissed?.Invoke(senderClientId);
        }
    }

    private void TryBeginArenaPlay()
    {
        if (_mode != NetworkRole.LanHost || _phase != LanSessionPhase.LoadingArena)
        {
            return;
        }

        if (!_hostArenaLoaded)
        {
            return;
        }

        foreach (GuestSlot guest in _guests.Values)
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

        using PacketWriter writer = new(4);
        writer.Write((byte)1);
        SendNamedPacket(targetPeerId, messageName, writer.ToArray());
    }

    private void SendReasonMessage(string messageName, int targetPeerId, string reason)
    {
        if (!IsListening)
        {
            return;
        }

        using PacketWriter writer = new(128);
        LanMessages.WriteReason(writer, reason);
        SendNamedPacket(targetPeerId, messageName, writer.ToArray());
    }

    /// <summary>
    /// How long each peer may stay silent before ENet drops it. Loading an arena blocks a computer's main
    /// thread, so that may take far longer than a player who left a running match should go unnoticed.
    /// </summary>
    private void ApplyPeerTimeouts()
    {
        if (_mode == NetworkRole.LanHost)
        {
            foreach (ulong guest in GuestPeerIds)
            {
                ApplyPeerTimeout((int)guest);
            }
        }
        else if (_mode == NetworkRole.LanGuest && _lastGuestStatus == MultiplayerPeer.ConnectionStatus.Connected)
        {
            ApplyPeerTimeout((int)HostPeerId);
        }
    }

    private void ApplyPeerTimeout(int peerId)
    {
        bool loading = _phase == LanSessionPhase.LoadingArena;
        _peer?.GetPeer(peerId)?.SetTimeout(
            32,
            loading ? LoadingPeerTimeoutMs : PeerTimeoutMinMs,
            loading ? LoadingPeerTimeoutMs : PeerTimeoutMaxMs);
    }

    private void SetPhase(LanSessionPhase nextPhase, string message)
    {
        _phase = nextPhase;
        _statusMessage = message ?? string.Empty;
        ApplyPeerTimeouts();
        StateChanged?.Invoke(_phase, _statusMessage);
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

using System;
using System.Collections.Generic;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The join handshake: a connecting Guest sends its <see cref="LanBuildVersion"/> and the Host lets it
/// into Match setup, as a Spectator, only when both run the same game and Map generator version (ADR 0008).
/// Otherwise the Guest is turned away with the reason, and the Host keeps waiting for other Guests.
/// Several Guests may be joining at once. Guests join Match setup only: one connecting while a
/// match is loading, running or on the result screen is turned away with that reason.
/// </summary>
public sealed partial class LanSession
{
    private const float JoinRequestTimeoutSeconds = 5f;

    private LanBuildVersion? _buildVersionOverride;
    private readonly Dictionary<long, float> _joiningGuests = new();

    /// <summary>Raised on the Host after it turned away a Guest on another version, with a notice for Match setup.</summary>
    public event Action<string>? GuestTurnedAway;

    /// <summary>The version this session reports and checks on join: this build's, unless <see cref="UseBuildVersion"/> set another.</summary>
    public LanBuildVersion BuildVersion => _buildVersionOverride ?? LanBuildVersion.Current;

    /// <summary>
    /// Makes this session report and check <paramref name="version"/> on join, as a build on that
    /// version would (the LAN loopback's version scenario plays an older Guest); null restores this build's.
    /// </summary>
    public void UseBuildVersion(LanBuildVersion? version)
    {
        _buildVersionOverride = version;
    }

    private void HandlePeerConnected(long peerId)
    {
        if (_mode == NetworkRole.LanHost)
        {
            if (peerId == HostPeerId)
            {
                return;
            }

            // At most MaxGuests at once; one joining outside Match setup is told why after its version.
            if (_guests.Count + _joiningGuests.Count >= MaxGuests)
            {
                _peer?.DisconnectPeer((int)peerId, force: true);
                return;
            }

            _peer?.GetPeer((int)peerId)?.SetTimeout(32, 3000, 5000);
            _joiningGuests[peerId] = 0f;
        }
        else if (_mode == NetworkRole.LanGuest)
        {
            if (peerId == HostPeerId && _phase == LanSessionPhase.Connecting)
            {
                SetPhase(LanSessionPhase.Connecting, "Connected to Host. Joining Match setup...");
            }
        }
    }

    private void SendJoinRequest()
    {
        using PacketWriter writer = new(32);
        LanMessages.WriteJoinRequest(writer, BuildVersion);
        SendMessageToHost(LanMessages.JoinRequest, writer);
    }

    private void HandleJoinRequestMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanHost || !_joiningGuests.Remove((long)senderClientId))
        {
            return;
        }

        LanBuildVersion guestVersion = LanMessages.ReadJoinRequest(reader);
        if (!IsInMatchSetup)
        {
            TurnAwayGuest(senderClientId, MatchAlreadyStartedReason);
            return;
        }

        if (guestVersion != BuildVersion)
        {
            TurnAwayGuest(senderClientId, LanBuildVersion.DescribeMismatch(BuildVersion, guestVersion));
            GuestTurnedAway?.Invoke(LanBuildVersion.DescribeTurnedAway(BuildVersion, guestVersion));
            return;
        }

        AdmitGuest(senderClientId);
        _hostArenaLoaded = false;

        // The arena loads only when the Host presses Start (BeginMatch); the Guest joins Match setup as a Spectator.
        SetPhase(LanSessionPhase.InMatchSetup, "Guest joined Match setup.");
        SendMatchSettingsToGuest();
        SendRosterToGuests();
    }

    /// <summary>
    /// Tells a joining Guest why it can't join, then drops it once the reason is delivered. With
    /// <paramref name="matchClosed"/>, a Match closed message follows for a build without the handshake.
    /// </summary>
    private void TurnAwayGuest(ulong clientId, string reason, byte[]? matchClosed = null)
    {
        using PacketWriter writer = new(128);
        LanMessages.WriteReason(writer, reason);
        SendNamedPacket((int)clientId, LanMessages.JoinRejected, writer.ToArray());
        if (matchClosed != null)
        {
            SendNamedPacket((int)clientId, LanMessages.MatchClosed, matchClosed);
        }

        _peer?.GetPeer((int)clientId)?.PeerDisconnectLater();
        if (_guests.Count == 0 && IsInMatchSetup)
        {
            SetPhase(LanSessionPhase.HostingWaiting, WaitingForGuestStatus);
        }
    }

    /// <summary>Why a Guest connecting after the Host pressed Start is turned away.</summary>
    private const string MatchAlreadyStartedReason = "The match has already started. Join once the Host is back in Match setup.";

    /// <summary>True on the Host while Guests may join: waiting for one or in Match setup.</summary>
    private bool IsInMatchSetup => _phase == LanSessionPhase.HostingWaiting || _phase == LanSessionPhase.InMatchSetup;

    private void HandleJoinRejectedMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanGuest || _phase != LanSessionPhase.Connecting)
        {
            return;
        }

        LanMessages.ReadReason(reader, out string reason);
        EndJoin(reason);
    }

    /// <summary>The Guest gives up joining: networking stops and the Join Match dialog shows <paramref name="reason"/>.</summary>
    private void EndJoin(string reason)
    {
        ShutdownSession(silent: true);
        _lastError = reason;
        SetPhase(LanSessionPhase.Idle, reason);
    }

    /// <summary>
    /// A joining Guest that never sent its version is most likely the shipped build without the
    /// join handshake. That build only understands being told the match is closed, so it gets that
    /// (after the real reason, for a slow Guest with the handshake) instead of a silent drop.
    /// </summary>
    private void TickJoiningGuest(float dt)
    {
        if (_joiningGuests.Count == 0)
        {
            return;
        }

        long overdue = 0;
        foreach (long joining in new List<long>(_joiningGuests.Keys))
        {
            _joiningGuests[joining] += dt;
            if (overdue == 0 && _joiningGuests[joining] >= JoinRequestTimeoutSeconds)
            {
                overdue = joining;
            }
        }

        if (overdue == 0)
        {
            return;
        }

        ulong clientId = (ulong)overdue;
        _joiningGuests.Remove(overdue);
        using PacketWriter closed = new(4);
        LanMessages.WriteMatchClosed(closed, MatchClosedReason.HostClosed);
        TurnAwayGuest(clientId, LanBuildVersion.DescribeNoVersionSent(BuildVersion), closed.ToArray());
        GuestTurnedAway?.Invoke(LanBuildVersion.DescribePreHandshakeGuestTurnedAway(BuildVersion));
    }

    /// <summary>True when <paramref name="peerId"/> was still joining; it is forgotten.</summary>
    private bool ForgetJoiningGuest(long peerId)
    {
        return _joiningGuests.Remove(peerId);
    }
}

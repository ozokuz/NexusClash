using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Net;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Match setup part of the LAN session (ADR 0007): the Host owns the Match settings and sends them
/// to every Guest on join and after every change; the arena loads for everyone only when the Host starts.
/// </summary>
public sealed partial class LanSession
{
    private MatchSettings _hostMatchSettings = MatchSettings.Default;
    private string _titleNotice = string.Empty;

    /// <summary>Raised on the Guest whenever the Host's Match settings arrive.</summary>
    public event Action<MatchSettings>? MatchSettingsReceived;

    /// <summary>
    /// Raised on the Guest after the Host closed the session, with why. The session is already shut
    /// down and <see cref="TitleNotice"/> holds the message for the title menu.
    /// </summary>
    public event Action<MatchClosedReason>? MatchClosed;

    /// <summary>
    /// Raised on the Host when the Guest left Match setup or dropped there, or chose Leave on the
    /// result screen; the Host keeps hosting and waits for another Guest.
    /// </summary>
    public event Action<GuestLeftReason>? GuestLeft;

    /// <summary>
    /// Why the Guest's session ended, for the title menu to show ("Host closed the match"); empty
    /// when the player left on their own. Cleared by <see cref="TakeTitleNotice"/>.
    /// </summary>
    public string TitleNotice => _titleNotice;

    /// <summary>
    /// The Host's Match settings: on the Host, the settings it last published; on the Guest, the
    /// settings it last received (for display only; the Host runs the match).
    /// </summary>
    public MatchSettings HostMatchSettings => _hostMatchSettings;

    /// <summary>True on the Host in Match setup while Guests are connected and hold every Seat for a Guest.</summary>
    public bool CanBeginMatch => IsHostWithGuest && _phase == LanSessionPhase.InMatchSetup && AllGuestSeatsHeld;

    /// <summary>
    /// Stores the Host's Match settings and sends them to the connected Guests; a Guest whose Seat
    /// is no longer for a Guest spectates.
    /// </summary>
    public void UpdateMatchSettings(MatchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _hostMatchSettings = settings;
        if (!IsLanHost)
        {
            return;
        }

        ReconcileGuestSeats();
        SendMatchSettingsToGuest();
        SendRosterToGuests();
    }

    /// <summary>
    /// The Host's Start: loads the arena on both machines through the load-arena / arena-ready /
    /// match-start handshake, with the Host's Match settings applied to the Host's match.
    /// </summary>
    public void BeginMatch()
    {
        if (!CanBeginMatch)
        {
            return;
        }

        _hostArenaLoaded = false;
        foreach (GuestSlot guest in _guests.Values)
        {
            guest.ArenaLoaded = false;
        }

        _seatsLeftDuringMatch.Clear();
        _matchEnded = false;
        SetPhase(LanSessionPhase.LoadingArena, "Loading arena...");
        foreach (ulong guest in GuestPeerIds)
        {
            SendEmptyMessage(LanMessages.LoadArena, (int)guest);
        }

        SceneRoutes.LoadMatchScene(_hostMatchSettings);
    }

    /// <summary>Returns and clears <see cref="TitleNotice"/>.</summary>
    public string TakeTitleNotice()
    {
        string notice = _titleNotice;
        _titleNotice = string.Empty;
        return notice;
    }

    /// <summary>
    /// The Host ends the session: a connected Guest is sent to the title menu with
    /// <paramref name="reason"/>. Hosting stops once the message has been flushed (at once without a
    /// Guest), then <paramref name="onComplete"/> runs.
    /// </summary>
    public void CloseMatch(MatchClosedReason reason, Action? onComplete = null)
    {
        if (_isLeaving)
        {
            return;
        }

        if (!IsLanHost || !HasGuest || !IsListening)
        {
            ShutdownSession(silent: false);
            onComplete?.Invoke();
            return;
        }

        using PacketWriter writer = new(4);
        LanMessages.WriteMatchClosed(writer, reason);
        SendMessageToGuest(LanMessages.MatchClosed, writer);
        ShutdownAfterFlush(onComplete);
    }

    /// <summary>
    /// The Guest leaves the session to the title menu: the Host is told and waits for another Guest.
    /// Networking stops once the message has been flushed, then <paramref name="onComplete"/> runs.
    /// </summary>
    public void LeaveAsGuest(Action? onComplete = null)
    {
        if (_isLeaving)
        {
            return;
        }

        if (!IsConnectedClient)
        {
            ShutdownSession(silent: false);
            onComplete?.Invoke();
            return;
        }

        SendMessageToHost(LanMessages.GuestLeave, null);
        ShutdownAfterFlush(onComplete);
    }

    private void SendMatchSettingsToGuest()
    {
        if (!IsLanHost || !HasGuest)
        {
            return;
        }

        using PacketWriter writer = new(16);
        LanMessages.WriteMatchSettings(writer, _hostMatchSettings);
        SendMessageToGuest(LanMessages.MatchSettingsUpdate, writer);
    }

    private void HandleMatchSettingsMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanGuest)
        {
            return;
        }

        if (!LanMessages.TryReadMatchSettings(reader, out MatchSettings received))
        {
            // A Host without the join handshake sends its own, shorter settings as soon as we connect.
            if (_phase == LanSessionPhase.Connecting)
            {
                EndJoin(LanBuildVersion.DescribePreHandshakeHost(BuildVersion));
            }
            else
            {
                GD.PushWarning("LanSession: Ignored Match settings this build can't read.");
            }

            return;
        }

        if (WhyUnplayable(received) is { } reason)
        {
            if (_phase == LanSessionPhase.Connecting)
            {
                EndJoin(reason);
            }
            else
            {
                EndSessionWithTitleNotice(reason);
            }

            return;
        }

        _hostMatchSettings = received;
        if (_phase == LanSessionPhase.Connecting)
        {
            SetPhase(LanSessionPhase.InMatchSetup, "Joined the Host's Match setup.");
        }

        MatchSettingsReceived?.Invoke(_hostMatchSettings);
    }

    /// <summary>Why this build couldn't show or play the Host's match: a Match mode, Environment or Faction it doesn't have. Null when it can.</summary>
    private static string? WhyUnplayable(MatchSettings settings)
    {
        if (MatchConfig.FindMode(settings.Mode) == null)
        {
            return $"The Host picked a Match mode this game doesn't have ({settings.Mode}).";
        }

        if (MatchConfig.FindEnvironment(settings.Environment) == null)
        {
            return $"The Host picked an Environment this game doesn't have ({settings.Environment}).";
        }

        return settings.FindUnknownFaction() is { } faction ? $"The Host picked a Faction this game doesn't have ({faction})." : null;
    }

    private void HandleMatchClosedMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanGuest)
        {
            return;
        }

        MatchClosedReason reason = LanMessages.ReadMatchClosed(reader);
        EndSessionWithTitleNotice(LanMessages.Describe(reason));
        MatchClosed?.Invoke(reason);
    }

    private void HandleGuestLeaveMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanHost || !_guests.ContainsKey((long)senderClientId))
        {
            return;
        }

        if (_phase == LanSessionPhase.InMatchSetup)
        {
            _peer?.DisconnectPeer((int)senderClientId);
            RemoveGuest((long)senderClientId, GuestLeftReason.LeftMatchSetup, string.Empty);
        }
        else if (_phase == LanSessionPhase.OnResultScreen)
        {
            _peer?.DisconnectPeer((int)senderClientId);
            RemoveGuest((long)senderClientId, GuestLeftReason.LeftResultScreen, "Guest left.");
        }
    }

    /// <summary>
    /// The Host's Back to Match setup from the result screen: a connected Guest is told to follow,
    /// and the title scene loads with Match setup open; without a Guest, the Host waits for one there.
    /// </summary>
    public void ReturnToMatchSetup()
    {
        if (!IsLanHost || _phase != LanSessionPhase.OnResultScreen)
        {
            return;
        }

        _matchEnded = false;
        _hostArenaLoaded = false;
        if (HasGuest)
        {
            foreach (ulong guest in GuestPeerIds)
            {
                SendEmptyMessage(LanMessages.ReturnToMatchSetup, (int)guest);
            }

            SetPhase(LanSessionPhase.InMatchSetup, "Back in Match setup.");
            SendRosterToGuests();
        }
        else
        {
            SetPhase(LanSessionPhase.HostingWaiting, WaitingForGuestStatus);
        }

        SceneRoutes.LoadTitleSceneWithMatchSetup();
    }

    private void HandleReturnToMatchSetupMessage(ulong senderClientId, PacketReader reader)
    {
        if (_mode != NetworkRole.LanGuest || _phase != LanSessionPhase.OnResultScreen)
        {
            return;
        }

        _matchEnded = false;
        SetPhase(LanSessionPhase.InMatchSetup, "Back in the Host's Match setup.");
        SceneRoutes.LoadTitleSceneWithMatchSetup();
    }

    /// <summary>The Guest's session ended without the Guest choosing it: shut down and keep why for the title menu.</summary>
    private void EndSessionWithTitleNotice(string notice)
    {
        ShutdownSession(silent: true);
        _lastError = notice;
        _titleNotice = notice;
        SetPhase(LanSessionPhase.Idle, notice);
    }

    private string WaitingForGuestStatus => $"Waiting for Guest on {_hostAddressDisplay}...";
}

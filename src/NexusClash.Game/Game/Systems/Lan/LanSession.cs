using System.Collections.Generic;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;

namespace NexusClash.Systems.Lan;

/// <summary>
/// App-lifetime autoload coordinating LAN sessions over Godot's ENetMultiplayerPeer for raw byte
/// packets (ADR 0001, ADR 0005). Hosting starts when the Host switches Match setup to LAN; the Guest
/// joins by address and follows the Host's Match settings (ADR 0007). Handles cancellation before
/// play, approval of up to seven Guests (LanSession.Roster.cs), the arena-ready handshake the Host's
/// Start begins, and the result screen, from which the Host takes everyone back to Match setup for a rematch.
/// </summary>
public sealed partial class LanSession : Node
{
    public const string AutoloadName = "LanSession";
    public const ushort DefaultPort = 7777;
    public const long HostPeerId = 1;
    private const float ConnectTimeoutSeconds = 10f;

    private ENetMultiplayerPeer? peer;
    private ENetMultiplayerPeer? pollingPeer;
    private ENetMultiplayerPeer? retiredPeer;
    private bool peerCallbacksBound;
    private MultiplayerPeer.ConnectionStatus lastGuestStatus = MultiplayerPeer.ConnectionStatus.Disconnected;
    private float connectElapsed;

    private MatchMode mode = MatchMode.Solo;
    private LanSessionPhase phase = LanSessionPhase.Idle;
    private ushort hostPort = DefaultPort;
    private string hostAddressDisplay = string.Empty;
    private string statusMessage = string.Empty;
    private string lastError = string.Empty;

    private bool hostArenaLoaded;
    private bool matchEnded;
    private bool isLeaving;
    private int leaveFlushFrames;
    private float leaveFlushTimer;
    private Action? pendingLeaveComplete;

    private readonly Dictionary<string, Action<ulong, LanPacketReader>> messageHandlers = new(StringComparer.Ordinal);

    public event Action<LanSessionPhase, string>? StateChanged;
    public event Action? MatchStarted;
    public event Action<string>? ConnectionInterrupted;
    public event Action<ulong, LanPacketReader>? StateSnapshotReceived;
    public event Action<ulong, LanPacketReader>? MoveOrderReceived;
    public event Action<ulong, LanPacketReader>? PlaceBuildingReceived;
    public event Action<ulong, LanPacketReader>? PlacementOutcomeReceived;
    public event Action<ulong, LanPacketReader>? AssignWorkerReceived;
    public event Action<ulong, LanPacketReader>? BuildOrderReceived;
    public event Action<ulong, LanPacketReader>? DeliverCargoReceived;
    public event Action<ulong, LanPacketReader>? ToggleFactoryPauseReceived;
    public event Action<ulong, LanPacketReader>? RobotFactoryEnqueueReceived;
    public event Action<ulong, LanPacketReader>? RobotFactoryCancelWaitingReceived;
    public event Action<ulong, LanPacketReader>? AttackOrderReceived;
    public event Action<ulong, LanPacketReader>? RearmOrderReceived;
    public event Action<ulong, LanPacketReader>? CombatShotEventReceived;
    public event Action<ulong, LanPacketReader>? HqDamagedAlertReceived;
    public event Action<ulong, LanPacketReader>? MatchResultReceived;
    public event Action<ulong, LanPacketReader>? CommandFeedbackReceived;
    /// <summary>Raised on the Host when a seated Guest surrenders, with that Guest's Side.</summary>
    public event Action<SideId>? SurrenderReceived;
    /// <summary>Raised on the Guest when the Host reports Sides Defeated together.</summary>
    public event Action<ulong, LanPacketReader>? SidesDefeatedReceived;

    public MatchMode Mode => mode;
    public bool IsLanMatch => mode != MatchMode.Solo;
    public bool IsLanHost => mode == MatchMode.LanHost;
    public bool IsLanGuest => mode == MatchMode.LanGuest;
    /// <summary>The Side the local player sees the match as: their Seat's, or Cyan while spectating.</summary>
    public SideId LocalSide => LocalSeat ?? SideId.Cyan;
    public bool IsGameplayReady => !IsLanMatch || (phase == LanSessionPhase.Playing && !isLeaving);
    public LanSessionPhase Phase => phase;
    public ushort HostPort => hostPort;
    public string HostAddressDisplay => hostAddressDisplay;
    public string StatusMessage => statusMessage;
    public string LastError => lastError;
    /// <summary>True on the Host while at least one Guest is connected.</summary>
    public bool HasGuest => guests.Count > 0;
    /// <summary>True on the Host while a Guest is connected.</summary>
    public bool IsHostWithGuest => IsLanHost && HasGuest;
    /// <summary>True in a LAN session after the match ended, while the players are on the result screen.</summary>
    public bool IsOnResultScreen => IsLanMatch && phase == LanSessionPhase.OnResultScreen;
    public ENetMultiplayerPeer? Peer => peer;
    public bool IsListening => peer != null && peer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected;
    public bool IsConnectedClient => mode == MatchMode.LanGuest
        && peer != null
        && peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected;

    /// <summary>Resolves the app-lifetime LanSession autoload from the active SceneTree.</summary>
    public static LanSession? From(Node? context)
    {
        return AutoloadLookup.Find<LanSession>(context);
    }

    /// <summary>Returns true when a LAN match should pause local simulation on this node.</summary>
    public static bool IsSimulationSuspendedFor(Node? context)
    {
        LanSession? lan = From(context);
        return lan != null && (lan.IsLanGuest || (lan.IsLanMatch && !lan.IsGameplayReady));
    }

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _ExitTree()
    {
        ShutdownSession(silent: true);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        PollTransport(dt);

        if (!isLeaving)
        {
            return;
        }

        leaveFlushFrames++;
        leaveFlushTimer += dt;
        if (leaveFlushFrames >= 2 && leaveFlushTimer >= 0.05f)
        {
            Action? onComplete = pendingLeaveComplete;
            pendingLeaveComplete = null;
            isLeaving = false;
            ShutdownSession(silent: true);
            onComplete?.Invoke();
        }
    }

    /// <summary>
    /// Fakes a LAN role without sockets: a 1v1 between the Host (Cyan) and a Guest who holds
    /// <paramref name="guestSeat"/> (Orange unless given; null spectates).
    /// </summary>
    public void ConfigureModeForTesting(MatchMode testMode, LanSessionPhase testPhase = LanSessionPhase.Playing, SideId? guestSeat = SideId.Orange)
    {
        ShutdownTransportOnly();
        ForgetRoster();
        mode = testMode;
        phase = testPhase;
        matchEnded = false;
        isLeaving = false;
        hostMatchSettings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest };
        if (testMode == MatchMode.LanGuest)
        {
            localGuestNumber = 1;
            localSeat = guestSeat;
            receivedRoster.Add(new LanRosterEntry(1, guestSeat));
        }
    }

    /// <summary>
    /// Marks the LAN match as cleanly concluded (Victory/Defeat): both players move to the result
    /// screen, still connected, and later departures no longer count as Interrupted.
    /// </summary>
    public void NotifyMatchEnded()
    {
        matchEnded = true;
        if (IsLanMatch && (phase == LanSessionPhase.Playing || phase == LanSessionPhase.LoadingArena))
        {
            SetPhase(LanSessionPhase.OnResultScreen, "Match over.");
        }
    }

    public bool StartHost(ushort port = DefaultPort)
    {
        ShutdownSession(silent: true);

        hostPort = port == 0 ? DefaultPort : port;
        string localIp = ResolveLocalLanIpv4();
        hostAddressDisplay = FormatAddress(localIp, hostPort);
        lastError = string.Empty;
        titleNotice = string.Empty;
        ForgetRoster();
        matchEnded = false;
        isLeaving = false;
        leaveFlushFrames = 0;
        leaveFlushTimer = 0f;
        pendingLeaveComplete = null;
        connectElapsed = 0f;

        peer = new ENetMultiplayerPeer();
        Error err = peer.CreateServer(hostPort, maxClients: MaxGuests + 1);
        if (err != Error.Ok)
        {
            string msg = $"Could not start LAN host on port {hostPort}.";
            ShutdownSession(silent: true);
            lastError = msg;
            SetPhase(LanSessionPhase.Idle, msg);
            return false;
        }

        peer.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
        peer.TransferChannel = 0;
        BindPeerCallbacks();
        RegisterMessageHandlers();

        mode = MatchMode.LanHost;
        SetPhase(LanSessionPhase.HostingWaiting, WaitingForGuestStatus);
        return true;
    }

    public bool StartGuest(string addressInput)
    {
        if (!TryParseAddress(addressInput, out string ip, out ushort port, out string parseError))
        {
            lastError = parseError;
            SetPhase(LanSessionPhase.Idle, parseError);
            return false;
        }

        ShutdownSession(silent: true);

        hostPort = port;
        hostAddressDisplay = FormatAddress(ip, port);
        lastError = string.Empty;
        titleNotice = string.Empty;
        ForgetRoster();
        matchEnded = false;
        isLeaving = false;
        leaveFlushFrames = 0;
        leaveFlushTimer = 0f;
        pendingLeaveComplete = null;
        connectElapsed = 0f;

        peer = new ENetMultiplayerPeer();
        Error err = peer.CreateClient(ip, port);
        if (err != Error.Ok)
        {
            string msg = $"Could not connect to {hostAddressDisplay}.";
            ShutdownSession(silent: true);
            lastError = msg;
            SetPhase(LanSessionPhase.Idle, msg);
            return false;
        }

        peer.TransferMode = MultiplayerPeer.TransferModeEnum.Reliable;
        peer.TransferChannel = 0;
        lastGuestStatus = peer.GetConnectionStatus();
        BindPeerCallbacks();
        RegisterMessageHandlers();

        mode = MatchMode.LanGuest;
        SetPhase(LanSessionPhase.Connecting, $"Connecting to {hostAddressDisplay}...");
        return true;
    }

    /// <summary>The Guest abandons joining: the connection attempt or Match setup connection is dropped.</summary>
    public void CancelJoin()
    {
        ShutdownSession(silent: false);
    }

    /// <summary>
    /// Gracefully leaves an active LAN match, notifying the peer if still connected,
    /// giving ENet a brief flush window so MatchLeave reaches the peer before shutting down
    /// networking and invoking <paramref name="onComplete"/>.
    /// </summary>
    public void LeaveMatch(Action? onComplete = null)
    {
        if (isLeaving)
        {
            return;
        }

        bool sentLeaveNotice = false;
        if (mode == MatchMode.LanHost && HasGuest && IsListening)
        {
            foreach (ulong guest in GuestPeerIds)
            {
                SendReasonMessage(LanMessages.MatchLeave, (int)guest, "Host left the match.");
            }

            sentLeaveNotice = true;
        }
        else if (mode == MatchMode.LanGuest && IsConnectedClient)
        {
            SendReasonMessage(LanMessages.MatchLeave, (int)HostPeerId, "Guest left the match.");
            sentLeaveNotice = true;
        }

        if (!sentLeaveNotice)
        {
            ShutdownSession(silent: true);
            onComplete?.Invoke();
            return;
        }

        ShutdownAfterFlush(onComplete);
    }

    /// <summary>
    /// Gives ENet a brief flush window so a just-sent notice reaches the peer, then shuts down
    /// networking and invokes <paramref name="onComplete"/>.
    /// </summary>
    private void ShutdownAfterFlush(Action? onComplete)
    {
        if (!IsInsideTree())
        {
            ShutdownSession(silent: true);
            onComplete?.Invoke();
            return;
        }

        isLeaving = true;
        leaveFlushFrames = 0;
        leaveFlushTimer = 0f;
        pendingLeaveComplete = onComplete;
    }

    /// <summary>
    /// Triggers the same Interrupted transition used by live disconnects/timeouts
    /// so tests can verify Host/Guest interruption handling without sockets.
    /// </summary>
    public void SimulateConnectionInterruptedForTesting(string reason)
    {
        if (mode == MatchMode.Solo)
        {
            return;
        }

        InterruptConnection(reason, allowFromAnyLanPhase: true);
    }

    public void ShutdownSession(bool silent = false)
    {
        ShutdownTransportOnly();

        mode = MatchMode.Solo;
        ForgetRoster();
        matchEnded = false;
        isLeaving = false;
        leaveFlushFrames = 0;
        leaveFlushTimer = 0f;
        pendingLeaveComplete = null;
        connectElapsed = 0f;

        if (!silent)
        {
            lastError = string.Empty;
            SetPhase(LanSessionPhase.Idle, string.Empty);
        }
        else
        {
            phase = LanSessionPhase.Idle;
            statusMessage = string.Empty;
        }
    }

    public void NotifyLocalArenaLoaded()
    {
        if (!IsLanMatch)
        {
            return;
        }

        if (mode == MatchMode.LanHost)
        {
            hostArenaLoaded = true;
            TryBeginArenaPlay();
        }
        else if (mode == MatchMode.LanGuest)
        {
            if (IsConnectedClient)
            {
                SendEmptyMessage(LanMessages.ArenaReady, (int)HostPeerId);
            }
        }
    }

    /// <summary>On the Host, sends <paramref name="messageName"/> to every connected Guest.</summary>
    public void SendMessageToGuest(string messageName, LanPacketWriter? payloadWriter)
    {
        if (mode != MatchMode.LanHost || !HasGuest || !IsListening)
        {
            return;
        }

        byte[]? payload = payloadWriter?.ToArray();
        foreach (long guest in guests.Keys)
        {
            SendNamedPacket((int)guest, messageName, payload);
        }
    }

    /// <summary>On the Host, sends <paramref name="messageName"/> to the one Guest on <paramref name="guestPeerId"/>.</summary>
    public void SendMessageToGuest(ulong guestPeerId, string messageName, LanPacketWriter? payloadWriter)
    {
        if (mode != MatchMode.LanHost || !guests.ContainsKey((long)guestPeerId) || !IsListening)
        {
            return;
        }

        SendNamedPacket((int)guestPeerId, messageName, payloadWriter?.ToArray());
    }

    public void SendMessageToHost(string messageName, LanPacketWriter? payloadWriter)
    {
        if (mode != MatchMode.LanGuest || !IsConnectedClient)
        {
            return;
        }

        SendNamedPacket((int)HostPeerId, messageName, payloadWriter?.ToArray());
    }
}

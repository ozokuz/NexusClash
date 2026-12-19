using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Pause;
using NexusClash.World.MapGeneration;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Match setup over the orbiting title arena, authored in match_setup.tscn: the player list, Map
/// seed and Map preview on the left (one row per Seat, "(you)" marking the viewer) and the Match
/// settings, each a dropdown, slider or toggle (Format and Seats included), on the right. The Host edits the Match settings;
/// each change except the Map seed is saved so the next Match setup opens with the same choices
/// and a fresh seed. The preview shows the Map the settings and seed generate unless Hidden map is
/// on; Start waits until the current seed and settings are checked, and when they can't generate a
/// valid Map, the reason shows and Start stays disabled; so does Start for Seats that can't play.
/// With a Bot in every Seat the Host spectates. Map presets
/// and Match presets sit above their settings (MatchSetupPanel.Presets.cs). Giving a Seat to a Guest starts hosting at once: the Orange row shows the Guest as waiting,
/// the Host's LAN address shows with a copy button, and every change is sent to the
/// Guest (ADR 0007). The Guest sees the same panel read-only, updated live with a brief highlight on
/// each changed row, and has no Start. Start loads the match with these settings (in LAN, for both
/// players once a Guest is connected); Cancel closes the panel and ends any LAN session.
/// </summary>
public sealed partial class MatchSetupPanel : Panel
{
    [Signal]
    public delegate void ClosedEventHandler();

    [Export] private Label cyanSeatLabel = null!;
    [Export] private Label orangeSeatLabel = null!;
    [Export] private Control opponentStatus = null!;
    [Export] private Label opponentStatusText = null!;
    [Export] private Control hostAddressRow = null!;
    [Export] private Label hostAddress = null!;
    [Export] private UiButton copyAddressButton = null!;
    [Export] private Label lanStatus = null!;
    [Export] private MatchDropdownRow formatRow = null!;
    [Export] private MatchDropdownRow cyanSeatRow = null!;
    [Export] private MatchDropdownRow orangeSeatRow = null!;
    [Export] private MatchDropdownRow startingResourcesRow = null!;
    [Export] private MatchDropdownRow depositYieldRow = null!;
    [Export] private MatchToggleRow hiddenMapRow = null!;
    [Export] private MapSettingsControls mapControls = null!;
    [Export] private MapSeedField seedField = null!;
    [Export] private MapPreviewView preview = null!;
    [Export] private Label mapStatus = null!;
    [Export] private UiButton startButton = null!;
    [Export] private UiButton cancelButton = null!;
    [Export] private ConfirmDialog confirmDialog = null!;
    [Export] private LanRosterView lanRoster = null!;

    /// <summary>An action that would drop the connected player, awaiting confirmation.</summary>
    private enum PendingLeave
    {
        None,
        HostCancel,
        GuestLeave,
    }

    private LanSession? boundSession;
    private PendingLeave pendingLeave = PendingLeave.None;
    private bool configured;
    private string seedError = string.Empty;

    public bool IsOpen => Visible;
    /// <summary>True when this panel shows the Host's Match setup to the Guest, read-only.</summary>
    public bool IsGuestView { get; private set; }
    /// <summary>
    /// True while Match setup runs over LAN: the Host is hosting, because a Seat waits for a Guest or
    /// Guests are connected to play or watch, or this is a Guest's view of the Host's Match setup.
    /// </summary>
    public bool IsLan => IsGuestView || (boundSession != null && boundSession.IsLanHost);
    public MatchSettings Settings { get; private set; } = MatchSettings.Default;
    /// <summary>The port the Host listens on once a Guest is given a Seat.</summary>
    public ushort LanPort { get; set; } = LanSession.DefaultPort;
    public string LastCopiedHostAddress { get; private set; } = string.Empty;
    /// <summary>Who holds the Cyan Seat, as the player list shows it.</summary>
    public Label CyanSeatLabel => cyanSeatLabel;
    /// <summary>Who holds the Orange Seat, as the player list shows it.</summary>
    public Label OrangeSeatLabel => orangeSeatLabel;
    /// <summary>The Guest's status chip in a LAN match: "WAITING" until the Guest joins, then "CONNECTED".</summary>
    public Control OpponentStatusChip => opponentStatus;
    public Label OpponentStatusLabel => opponentStatusText;
    public Label HostAddressLabel => hostAddress;
    public UiButton CopyAddressButton => copyAddressButton;
    /// <summary>The connected Guests, each with the Seat it holds or Spectate.</summary>
    public LanRosterView GuestList => lanRoster;
    public Label LanStatusLabel => lanStatus;
    public MatchDropdownRow FormatRow => formatRow;
    public MatchDropdownRow StartingResourcesRow => startingResourcesRow;
    public MatchDropdownRow DepositYieldRow => depositYieldRow;
    public MatchToggleRow HiddenMapRow => hiddenMapRow;
    public MapSettingsControls MapControls => mapControls;
    public MapSeedField SeedField => seedField;
    public MapPreviewView Preview => preview;
    /// <summary>Why Start is unavailable: Seats that can't play, a bad seed or settings with no valid Map.</summary>
    public Label MapStatusLabel => mapStatus;
    /// <summary>
    /// True when the current Map seed and Map settings are checked and give a valid Map, so the match
    /// may start. While the preview still generates (including under Hidden map) it is false.
    /// </summary>
    public bool HasValidMap => seedError.Length == 0 && !preview.IsGenerating && preview.Map != null;
    public UiButton StartButton => startButton;
    public UiButton CancelButton => cancelButton;
    /// <summary>The confirmation shown before an action that would drop the connected player or delete a preset.</summary>
    public ConfirmDialog Confirm => confirmDialog;
    /// <summary>True while the confirmation or the preset name dialog is open.</summary>
    public bool IsConfirmOpen => confirmDialog.Visible || nameDialog.Visible;

    public override void _Ready()
    {
        mapControls.Changed += map => Choose(Settings with { Map = map }, click: false);
        seedField.Edited += OnSeedEdited;
        seedField.RerollRequested += RerollSeed;
        preview.Updated += RefreshMapStatus;
        lanRoster.SeatChosen += OnGuestSeatChosen;
        ConnectPresetControls();
    }

    public override void _ExitTree()
    {
        UnbindSession();
    }

    /// <summary>Opens Match setup as Host with the last saved Match settings; a Seat saved for a Guest starts hosting.</summary>
    public void Open() => Open(GameSettings.From(this)?.MatchSettings ?? MatchSettings.Default);

    /// <summary>
    /// Opens Match setup as Host with <paramref name="settings"/> selected (Back to Match setup);
    /// a Guest's Seat starts hosting, and a session still hosting after a LAN match keeps hosting.
    /// </summary>
    public void Open(MatchSettings settings)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        IsGuestView = false;
        // Every visit to Match setup gets a new Map seed (debug options may pin it).
        Settings = Presets.WithPresetNames(MapDebugOverrides.Apply(settings.WithFreshMapSeed()));
        LastCopiedHostAddress = string.Empty;
        SetLanStatus(string.Empty, isError: false);
        SetControlsReadOnly(false);

        startButton.Visible = true;
        cancelButton.Text = "Cancel";
        BindSession(LanSession.From(this));
        if (Settings.Seats.HasGuest || IsLan)
        {
            StartHosting();
        }

        ShowPanel(startButton);
    }

    /// <summary>Opens the Host's Match setup on the Guest: read-only, following the Host's settings live.</summary>
    public void OpenAsGuest()
    {
        IsGuestView = true;
        var session = LanSession.From(this);
        Settings = session?.HostMatchSettings ?? MatchSettings.Default;
        SetLanStatus(string.Empty, isError: false);
        SetControlsReadOnly(true);

        startButton.Visible = false;
        cancelButton.Text = "Leave";
        BindSession(session);
        ShowPanel(cancelButton);
    }

    /// <summary>
    /// Loads the match with the current Match settings: over LAN for every connected Guest, seated
    /// or spectating; Solo when no Guest is connected and no Seat waits for one.
    /// </summary>
    public void StartMatch()
    {
        if (IsGuestView)
        {
            return;
        }

        // Never start a match whose Map hasn't been checked for exactly these settings and seed.
        if (!HasValidMap || Settings.Seats.Problem.Length > 0)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        var session = LanSession.From(this);
        if (HostHasGuest || Settings.Seats.HasGuest)
        {
            if (session != null && session.CanBeginMatch)
            {
                session.UpdateMatchSettings(Settings);
                session.BeginMatch();
            }
            return;
        }

        session?.ShutdownSession(silent: true);
        SceneRoutes.LoadMatchScene(Settings);
    }

    /// <summary>Returns to the title menu, ending any LAN session this panel was part of.</summary>
    public void Cancel()
    {
        if (!Visible)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (HostHasGuest)
        {
            AskToConfirm(PendingLeave.HostCancel);
            return;
        }

        if (IsGuestView && boundSession != null && boundSession.IsConnectedClient)
        {
            AskToConfirm(PendingLeave.GuestLeave);
            return;
        }

        Close(endSession: true);
    }

    public void CopyHostAddress()
    {
        if (string.IsNullOrEmpty(hostAddress.Text))
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        LastCopiedHostAddress = hostAddress.Text;
        DisplayServer.ClipboardSet(hostAddress.Text);
        copyAddressButton.Text = "Copied!";
    }

    private void ShowPanel(Control focus)
    {
        if (!configured)
        {
            var rules = MapGenerationRules.FromConfig(MatchConfig.FromRules(MatchConfig.LoadDefaultRules()));
            preview.SetRules(rules);
            mapControls.ApplyLimits(rules);
            mapRules = rules;
            ApplyTooltips();
            configured = true;
        }

        seedError = string.Empty;
        seedField.Display(Settings.MapSeed);
        preview.ViewingSide = (IsGuestView ? boundSession?.LocalSeat : Settings.Seats.HostSide) ?? SideId.Cyan;
        RefreshRows();
        RefreshPlayers();
        Visible = true;
        if (focus.IsInsideTree())
        {
            focus.GrabFocus();
        }
    }

    private void Close(bool endSession)
    {
        LanSession? session = boundSession;
        UnbindSession();
        DismissConfirm();
        Visible = false;
        if (endSession && session != null && session.IsLanHost)
        {
            session.CloseMatch(MatchClosedReason.HostClosed);
        }
        else if (endSession && session != null && session.IsLanGuest)
        {
            session.LeaveAsGuest();
        }

        EmitSignal(SignalName.Closed);
    }

    private void StartHosting()
    {
        var session = LanSession.From(this);
        if (session == null)
        {
            return;
        }

        session.UpdateMatchSettings(Settings);
        copyAddressButton.Text = "Copy Address";
        // Back to Match setup after a LAN match: the session is still hosting, perhaps with the Guest.
        if (session.IsLanHost && session.IsListening)
        {
            SetLanStatus(string.Empty, isError: false);
            return;
        }

        if (session.StartHost(LanPort))
        {
            SetLanStatus(string.Empty, isError: false);
            return;
        }

        Settings = Settings with { Seats = WithoutGuest(Settings.Seats) };
        GameSettings.From(this)?.SetMatchSettings(Settings);
        SetLanStatus(session.LastError, isError: true);
    }

    private bool HostHasGuest => !IsGuestView && boundSession != null && boundSession.IsHostWithGuest;

    private void AskToConfirm(PendingLeave leave)
    {
        pendingLeave = leave;
        switch (leave)
        {
            case PendingLeave.HostCancel:
                confirmDialog.OpenSendingGuestToTitle("Close the match?", "Close match");
                break;
            case PendingLeave.GuestLeave:
                confirmDialog.OpenLeavingAsGuest("Leave Match setup?", "Leave");
                break;
        }
    }

    /// <summary>Closes the confirmation or preset name dialog without doing anything.</summary>
    public void DismissConfirm()
    {
        pendingLeave = PendingLeave.None;
        confirmDialog.Visible = false;
        DismissPresetDialogs();
    }

    /// <summary>Closes the confirmation and carries out the confirmed action.</summary>
    public void ConfirmPending()
    {
        if (ConfirmPresetDelete())
        {
            return;
        }

        PendingLeave leave = pendingLeave;
        DismissConfirm();
        if (leave is PendingLeave.HostCancel or PendingLeave.GuestLeave)
        {
            Close(endSession: true);
        }
    }

    private void OnStartingResourcesChosen(int level) => Choose(Settings with { StartingResources = (StartingResourcesLevel)level });
    private void OnDepositYieldChosen(int level) => Choose(Settings with { DepositYield = (DepositYieldLevel)level });
    private void OnHiddenMapChosen(bool on) => Choose(Settings with { HiddenMap = on });

    private void OnSeedEdited()
    {
        if (IsGuestView)
        {
            return;
        }

        if (!seedField.TryGetSeed(out int seed, out seedError))
        {
            RefreshMapStatus();
            return;
        }

        Choose(Settings with { MapSeed = seed }, click: false);
    }

    private void RerollSeed()
    {
        if (IsGuestView)
        {
            return;
        }

        seedError = string.Empty;
        Choose(Settings.WithFreshMapSeed());
    }

    private void Choose(MatchSettings settings, bool click = true)
    {
        if (IsGuestView)
        {
            return;
        }

        if (click)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        }

        settings = Presets.WithPresetNames(settings);
        Settings = settings;
        GameSettings.From(this)?.SetMatchSettings(settings);
        var session = LanSession.From(this);
        if (session != null && session.IsLanHost)
        {
            session.UpdateMatchSettings(settings);
        }

        RefreshRows();
    }

    private void RefreshRows()
    {
        RefreshSeatRows();
        startingResourcesRow.Select((int)Settings.StartingResources);
        depositYieldRow.Select((int)Settings.DepositYield);
        hiddenMapRow.Display(Settings.HiddenMap);
        mapControls.Display(Settings.Map);
        // Leave what the Host is typing alone unless it names a different seed (a re-roll).
        if (seedError.Length == 0 && (!seedField.TryGetSeed(out int typed, out _) || typed != Settings.MapSeed))
        {
            seedField.Display(Settings.MapSeed);
        }

        preview.Request(Settings.Map, Settings.MapSeed, Settings.HiddenMap, Settings.Format);
        RefreshPresetRows();
        RefreshMapStatus();
    }

    private void SetControlsReadOnly(bool readOnly)
    {
        foreach (MatchDropdownRow row in new[] { formatRow, cyanSeatRow, orangeSeatRow, limeSeatRow, magentaSeatRow, startingResourcesRow, depositYieldRow })
        {
            row.SetReadOnly(readOnly);
            row.ClearHighlight();
        }

        hiddenMapRow.SetReadOnly(readOnly);
        hiddenMapRow.ClearHighlight();
        mapControls.SetReadOnly(readOnly);
        mapControls.ClearHighlights();
        seedField.SetReadOnly(readOnly);
        seedField.ClearHighlight();
        SetPresetControlsReadOnly(readOnly);
    }

    /// <summary>Shows why the Seats or Map can't be played, if they can't, and enables Start only when they can.</summary>
    private void RefreshMapStatus()
    {
        string seatProblem = Settings.Seats.Problem;
        string reason = seatProblem.Length > 0 ? seatProblem
            : seedError.Length > 0 ? seedError
            : preview.IsGenerating ? string.Empty : preview.FailureReason;
        UiKit.SetStatusText(mapStatus, reason, isError: true);
        mapStatus.Visible = reason.Length > 0;
        RefreshStartButton();
    }

    private void RefreshStartButton()
    {
        LanSession? session = boundSession;
        bool lan = HostHasGuest || Settings.Seats.HasGuest;
        // Every Seat must be filled: a Guest's only once the Guest is connected.
        startButton.Interactable = HasValidMap && Settings.Seats.Problem.Length == 0
            && (!lan || (session != null && session.CanBeginMatch));
    }

    private void RefreshPlayers()
    {
        LanSession? session = boundSession;
        RefreshSeatLabels();
        bool orangeIsGuests = Settings.Seats[SideId.Orange] == SeatOccupant.Guest;
        bool orangeHeld = session != null && session.GuestNumberIn(SideId.Orange) != null;
        if (session != null && session.IsLanMatch)
        {
            lanRoster.Display(session.Roster, Settings.Seats.Count, session.LocalGuestNumber, hostView: !IsGuestView);
        }
        else
        {
            lanRoster.Visible = false;
        }

        if (IsGuestView)
        {
            if (orangeIsGuests)
            {
                ShowOpponentStatus(orangeHeld);
            }
            else
            {
                opponentStatus.Visible = false;
            }

            hostAddressRow.Visible = false;
            return;
        }

        bool hosting = IsLan;
        if (orangeIsGuests)
        {
            ShowOpponentStatus(hosting && orangeHeld);
        }
        else
        {
            opponentStatus.Visible = false;
        }

        // The address shows while hosting, so more Guests can join to play or watch.
        hostAddressRow.Visible = hosting;
        if (hosting)
        {
            UiKit.SetText(hostAddress, session!.HostAddressDisplay);
        }

        RefreshStartButton();
    }

    private void ShowOpponentStatus(bool connected)
    {
        UiKit.SetText(opponentStatusText, connected ? "CONNECTED" : "WAITING");
        opponentStatusText.ThemeTypeVariation = (connected ? UiTextStyle.StatusChipProducing : UiTextStyle.StatusChipWaiting).Variation;
        opponentStatus.ThemeTypeVariation = connected ? UiStyles.StatusChipProducing : UiStyles.StatusChipWaiting;
        opponentStatus.Visible = true;
    }

    private void SetLanStatus(string text, bool isError)
    {
        UiKit.SetStatusText(lanStatus, text, isError);
        lanStatus.Visible = !string.IsNullOrEmpty(text);
    }

    private void ApplyTooltips()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        ApplySeatTooltips();
        startingResourcesRow.SetDescriptions(level => MatchSettingsDescriptions.StartingResources(rules, (StartingResourcesLevel)level));
        depositYieldRow.SetDescriptions(level => MatchSettingsDescriptions.DepositYield(rules, (DepositYieldLevel)level));
        hiddenMapRow.SetDescription(MatchSettingsDescriptions.HiddenMap);
        mapControls.ApplyDescriptions();
    }
}

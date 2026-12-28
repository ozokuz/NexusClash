using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Pause;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Match setup over the orbiting title arena, authored in match_setup.tscn: the player list, Map
/// seed and Map preview on the left (one row per Seat, "(you)" marking the viewer) and the Match
/// settings, each a dropdown, slider or toggle (Match mode, Environment, Format, Seats and their Factions included), on the right. The Host edits the Match settings;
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

    [Export] private Control _center = null!;
    [Export] private Control _card = null!;
    [Export] private Label _cyanSeatLabel = null!;
    [Export] private Label _orangeSeatLabel = null!;
    [Export] private Control _opponentStatus = null!;
    [Export] private Label _opponentStatusText = null!;
    [Export] private Control _hostAddressRow = null!;
    [Export] private Label _hostAddress = null!;
    [Export] private UiButton _copyAddressButton = null!;
    [Export] private Label _lanStatus = null!;
    [Export] private MatchDropdownRow _formatRow = null!;
    [Export] private MatchDropdownRow _cyanSeatRow = null!;
    [Export] private MatchDropdownRow _orangeSeatRow = null!;
    [Export] private MatchDropdownRow _startingResourcesRow = null!;
    [Export] private MatchDropdownRow _depositYieldRow = null!;
    [Export] private MatchDropdownRow _gladesRow = null!;
    [Export] private MatchDropdownRow _gladeDangersRow = null!;
    [Export] private EconomyRowsView _economyRows = null!;
    [Export] private MatchToggleRow _hiddenMapRow = null!;
    [Export] private MapSettingsControls _mapControls = null!;
    [Export] private MapSeedField _seedField = null!;
    [Export] private MapPreviewView _preview = null!;
    [Export] private Label _mapStatus = null!;
    [Export] private UiButton _startButton = null!;
    [Export] private UiButton _cancelButton = null!;
    [Export] private ConfirmDialog _confirmDialog = null!;
    [Export] private LanRosterView _lanRoster = null!;

    /// <summary>An action that would drop the connected player, awaiting confirmation.</summary>
    private enum PendingLeave
    {
        None,
        HostCancel,
        GuestLeave,
    }

    private LanSession? _boundSession;
    private PendingLeave _pendingLeave = PendingLeave.None;
    private bool _configured;
    private string _seedError = string.Empty;

    public bool IsOpen => Visible;
    /// <summary>True when this panel shows the Host's Match setup to the Guest, read-only.</summary>
    public bool IsGuestView { get; private set; }
    /// <summary>
    /// True while Match setup runs over LAN: the Host is hosting, because a Seat waits for a Guest or
    /// Guests are connected to play or watch, or this is a Guest's view of the Host's Match setup.
    /// </summary>
    public bool IsLan => IsGuestView || (_boundSession != null && _boundSession.IsLanHost);
    public MatchSettings Settings { get; private set; } = MatchSettings.Default;
    /// <summary>The port the Host listens on once a Guest is given a Seat.</summary>
    public ushort LanPort { get; set; } = LanSession.DefaultPort;
    public string LastCopiedHostAddress { get; private set; } = string.Empty;
    /// <summary>Who holds the Cyan Seat, as the player list shows it.</summary>
    public Label CyanSeatLabel => _cyanSeatLabel;
    /// <summary>Who holds the Orange Seat, as the player list shows it.</summary>
    public Label OrangeSeatLabel => _orangeSeatLabel;
    /// <summary>The Guest's status chip in a LAN match: "WAITING" until the Guest joins, then "CONNECTED".</summary>
    public Control OpponentStatusChip => _opponentStatus;
    public Label OpponentStatusLabel => _opponentStatusText;
    public Label HostAddressLabel => _hostAddress;
    public UiButton CopyAddressButton => _copyAddressButton;
    /// <summary>The connected Guests, each with the Seat it holds or Spectate.</summary>
    public LanRosterView GuestList => _lanRoster;
    public Label LanStatusLabel => _lanStatus;
    public MatchDropdownRow FormatRow => _formatRow;
    public MatchDropdownRow StartingResourcesRow => _startingResourcesRow;
    public MatchDropdownRow DepositYieldRow => _depositYieldRow;
    public MatchDropdownRow GladesRow => _gladesRow;
    public MatchDropdownRow GladeDangersRow => _gladeDangersRow;
    public EconomyRowsView EconomyRows => _economyRows;
    public MatchToggleRow HiddenMapRow => _hiddenMapRow;
    public MapSettingsControls MapControls => _mapControls;
    public MapSeedField SeedField => _seedField;
    public MapPreviewView Preview => _preview;
    /// <summary>Why Start is unavailable: Seats that can't play, a bad seed or settings with no valid Map.</summary>
    public Label MapStatusLabel => _mapStatus;
    /// <summary>
    /// True when the current Map seed and Map settings are checked and give a valid Map, so the match
    /// may start. While the preview still generates (including under Hidden map) it is false.
    /// </summary>
    public bool HasValidMap => _seedError.Length == 0 && !_preview.IsGenerating && _preview.Map != null;
    public UiButton StartButton => _startButton;
    public UiButton CancelButton => _cancelButton;
    /// <summary>The confirmation shown before an action that would drop the connected player or delete a preset.</summary>
    public ConfirmDialog Confirm => _confirmDialog;
    /// <summary>True while the confirmation, the preset name dialog, the Faction picker or the Map events are open.</summary>
    public bool IsConfirmOpen => _confirmDialog.Visible || _nameDialog.Visible || _factionPicker.IsOpen || _mapEventsDialog.IsOpen;

    public override void _Ready()
    {
        _gladesRow.SetDescriptions(index => MatchSettingsDescriptions.Glades(MatchSettingsDescriptions.GladeAmounts[index]));
        _gladeDangersRow.SetDescriptions(index => MatchSettingsDescriptions.GladeDangers((GladeDangers)index));
        _economyRows.SettingsChosen += economy => Choose(Settings with { Economy = economy });
        _mapControls.Changed += map => Choose(Settings with { Map = map }, click: false);
        _seedField.Edited += OnSeedEdited;
        _seedField.RerollRequested += RerollSeed;
        _preview.Updated += RefreshMapStatus;
        _lanRoster.SeatChosen += OnGuestSeatChosen;
        ConnectPresetControls();
        ConnectMapEvents();
    }

    /// <summary>
    /// Shrinks the card when the screen is too small for it, as at a large UI scale, so every row and
    /// button stays in reach. The picker and dialogs over it keep the full UI scale.
    /// </summary>
    private void FitCard()
    {
        Vector2 room = Size / _card.Size;
        _center.Scale = Vector2.One * Mathf.Min(1f, Mathf.Min(room.X, room.Y));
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
        MatchSettings offered = Presets.ApplyMode(settings, MatchSettings.OfferedOrShortCombat(settings.Mode.Value));
        Settings = Presets.WithPresetNames(MapDebugOverrides.Apply(offered.WithFreshMapSeed()));
        LastCopiedHostAddress = string.Empty;
        SetLanStatus(string.Empty, isError: false);
        SetControlsReadOnly(false);

        _startButton.Visible = true;
        _cancelButton.Text = "Cancel";
        BindSession(LanSession.From(this));
        if (Settings.Seats.HasGuest || IsLan)
        {
            StartHosting();
        }

        ShowPanel(_startButton);
    }

    /// <summary>Opens the Host's Match setup on the Guest: read-only, following the Host's settings live.</summary>
    public void OpenAsGuest()
    {
        IsGuestView = true;
        var session = LanSession.From(this);
        Settings = session?.HostMatchSettings ?? MatchSettings.Default;
        SetLanStatus(string.Empty, isError: false);
        SetControlsReadOnly(true);

        _startButton.Visible = false;
        _cancelButton.Text = "Leave";
        BindSession(session);
        ShowPanel(_cancelButton);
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

        if (IsGuestView && _boundSession != null && _boundSession.IsConnectedClient)
        {
            AskToConfirm(PendingLeave.GuestLeave);
            return;
        }

        Close(endSession: true);
    }

    public void CopyHostAddress()
    {
        if (string.IsNullOrEmpty(_hostAddress.Text))
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        LastCopiedHostAddress = _hostAddress.Text;
        DisplayServer.ClipboardSet(_hostAddress.Text);
        _copyAddressButton.Text = "Copied!";
    }

    private void ShowPanel(Control focus)
    {
        if (!_configured)
        {
            ApplyTooltips();
            _configured = true;
        }

        ShowModeChoices();
        ShowEnvironmentChoices();
        ShowFactionChoices();
        _seedError = string.Empty;
        _seedField.Display(Settings.MapSeed);
        _preview.ViewingSide = (IsGuestView ? _boundSession?.LocalSeat : Settings.Seats.HostSide) ?? SideId.Cyan;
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
        LanSession? session = _boundSession;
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
        _copyAddressButton.Text = "Copy";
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

    private bool HostHasGuest => !IsGuestView && _boundSession != null && _boundSession.IsHostWithGuest;

    private void AskToConfirm(PendingLeave leave)
    {
        _pendingLeave = leave;
        switch (leave)
        {
            case PendingLeave.HostCancel:
                _confirmDialog.OpenSendingGuestToTitle("Close the match?", "Close match");
                break;
            case PendingLeave.GuestLeave:
                _confirmDialog.OpenLeavingAsGuest("Leave Match setup?", "Leave");
                break;
        }
    }

    /// <summary>Closes the confirmation, preset name dialog or Faction picker without doing anything.</summary>
    public void DismissConfirm()
    {
        _pendingLeave = PendingLeave.None;
        _confirmDialog.Visible = false;
        DismissPresetDialogs();
        CloseFactionPicker();
        CloseMapEvents();
    }

    /// <summary>Closes the confirmation and carries out the confirmed action.</summary>
    public void ConfirmPending()
    {
        if (ConfirmPresetDelete())
        {
            return;
        }

        PendingLeave leave = _pendingLeave;
        DismissConfirm();
        if (leave is PendingLeave.HostCancel or PendingLeave.GuestLeave)
        {
            Close(endSession: true);
        }
    }

    private void OnGladesChosen(int index) => Choose(Settings with { Glades = MatchSettingsDescriptions.GladeAmounts[index] });
    private void OnGladeDangersChosen(int index) => Choose(Settings with { GladeDangers = (GladeDangers)index });

    private void OnStartingResourcesChosen(int level) => Choose(Settings with { StartingResources = (StartingResourcesLevel)level });
    private void OnDepositYieldChosen(int level) => Choose(Settings with { DepositYield = (DepositYieldLevel)level });
    private void OnHiddenMapChosen(bool on) => Choose(Settings with { HiddenMap = on });

    private void OnSeedEdited()
    {
        if (IsGuestView)
        {
            return;
        }

        if (!_seedField.TryGetSeed(out int seed, out _seedError))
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

        _seedError = string.Empty;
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
        RefreshModeRow();
        RefreshEnvironmentRow();
        RefreshSeatRows();
        RefreshStartingResourcesTooltip();
        _startingResourcesRow.Select((int)Settings.StartingResources);
        _depositYieldRow.Select((int)Settings.DepositYield);
        MatchModeDefinition? mode = MatchConfig.FindMode(Settings.Mode);
        _startingResourcesRow.Visible = mode is not { HidesStartingResources: true };
        _economyRows.Refresh(mode, Settings.Economy);
        RefreshMapEvents(mode);
        _gladesRow.Visible = mode?.Glades != null;
        _gladesRow.Select(MatchSettingsDescriptions.GladeAmounts.IndexOf(Settings.Glades));
        _gladeDangersRow.Visible = _gladesRow.Visible && Settings.Glades != GladeAmount.Off;
        _gladeDangersRow.Select((int)Settings.GladeDangers);
        _hiddenMapRow.Display(Settings.HiddenMap);
        _mapControls.Display(Settings.Map);
        // Leave what the Host is typing alone unless it names a different seed (a re-roll).
        if (_seedError.Length == 0 && (!_seedField.TryGetSeed(out int typed, out _) || typed != Settings.MapSeed))
        {
            _seedField.Display(Settings.MapSeed);
        }

        _preview.Request(Settings.Map, Settings.MapSeed, Settings.HiddenMap, Settings.Format);
        RefreshPresetRows();
        RefreshMapStatus();
    }

    private void SetControlsReadOnly(bool readOnly)
    {
        foreach (MatchDropdownRow row in new[] { _modeRow, _environmentRow, _formatRow, _cyanSeatRow, _orangeSeatRow, _limeSeatRow, _magentaSeatRow,
            _startingResourcesRow, _depositYieldRow, _gladesRow, _gladeDangersRow })
        {
            row.SetReadOnly(readOnly);
            row.ClearHighlight();
        }

        foreach (SideId side in SideIds.All)
        {
            FactionField(side).SetReadOnly(readOnly);
            FactionField(side).ClearHighlight();
        }

        _economyRows.SetReadOnly(readOnly);
        _hiddenMapRow.SetReadOnly(readOnly);
        _hiddenMapRow.ClearHighlight();
        _mapControls.SetReadOnly(readOnly);
        _mapControls.ClearHighlights();
        _seedField.SetReadOnly(readOnly);
        _seedField.ClearHighlight();
        SetPresetControlsReadOnly(readOnly);
        _mapEventsDialog.SetReadOnly(readOnly);
    }

    /// <summary>Shows why the Seats or Map can't be played, if they can't, and enables Start only when they can.</summary>
    private void RefreshMapStatus()
    {
        string seatProblem = Settings.Seats.Problem;
        string reason = seatProblem.Length > 0 ? seatProblem
            : _seedError.Length > 0 ? _seedError
            : _preview.IsGenerating ? string.Empty : _preview.FailureReason;
        string note = reason.Length == 0 && _fill != null && _preview.Map?.Fill is { } made ? MapSettingsDescriptions.FillShortfall(_fill, made) : string.Empty;
        UiKit.SetStatusText(_mapStatus, reason.Length > 0 ? reason : note, isError: reason.Length > 0);
        _mapStatus.Visible = _mapStatus.Text.Length > 0;
        RefreshStartButton();
    }

    private void RefreshStartButton()
    {
        LanSession? session = _boundSession;
        bool lan = HostHasGuest || Settings.Seats.HasGuest;
        // Every Seat must be filled: a Guest's only once the Guest is connected.
        _startButton.Interactable = HasValidMap && Settings.Seats.Problem.Length == 0
            && (!lan || (session != null && session.CanBeginMatch));
    }

    private void RefreshPlayers()
    {
        LanSession? session = _boundSession;
        RefreshSeatLabels();
        bool orangeIsGuests = Settings.Seats[SideId.Orange] == SeatOccupant.Guest;
        bool orangeHeld = session != null && session.GuestNumberIn(SideId.Orange) != null;
        if (session != null && session.IsLanMatch)
        {
            _lanRoster.Display(session.Roster, Settings.Seats.Count, session.LocalGuestNumber, hostView: !IsGuestView);
        }
        else
        {
            _lanRoster.Visible = false;
        }

        if (IsGuestView)
        {
            if (orangeIsGuests)
            {
                ShowOpponentStatus(orangeHeld);
            }
            else
            {
                _opponentStatus.Visible = false;
            }

            _hostAddressRow.Visible = false;
            return;
        }

        bool hosting = IsLan;
        if (orangeIsGuests)
        {
            ShowOpponentStatus(hosting && orangeHeld);
        }
        else
        {
            _opponentStatus.Visible = false;
        }

        // The address shows while hosting, so more Guests can join to play or watch.
        _hostAddressRow.Visible = hosting;
        if (hosting)
        {
            UiKit.SetText(_hostAddress, session!.HostAddressDisplay);
        }

        RefreshStartButton();
    }

    private void ShowOpponentStatus(bool connected)
    {
        UiKit.SetText(_opponentStatusText, connected ? "CONNECTED" : "WAITING");
        _opponentStatusText.ThemeTypeVariation = (connected ? UiTextStyle.StatusChipProducing : UiTextStyle.StatusChipWaiting).Variation;
        _opponentStatus.ThemeTypeVariation = connected ? UiStyles.StatusChipProducing : UiStyles.StatusChipWaiting;
        _opponentStatus.Visible = true;
    }

    private void SetLanStatus(string text, bool isError)
    {
        UiKit.SetStatusText(_lanStatus, text, isError);
        _lanStatus.Visible = !string.IsNullOrEmpty(text);
    }

    private void ApplyTooltips()
    {
        ApplySeatTooltips();
        _hiddenMapRow.SetDescription(MatchSettingsDescriptions.HiddenMap);
    }
}

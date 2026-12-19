using Godot;
using NexusClash.App;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The Join Match address dialog over the title arena, authored in join_match.tscn. It connects the
/// LanSession as Guest to the entered Host address and follows the connection status. A failed
/// attempt keeps the dialog open with the error; once the Host's Match settings arrive the dialog
/// closes and raises <see cref="Joined"/> so the title menu can show the Host's Match setup.
/// </summary>
public sealed partial class JoinMatchDialog : Panel
{
    [Signal]
    public delegate void ConnectRequestedEventHandler();

    [Signal]
    public delegate void CancelRequestedEventHandler();

    [Signal]
    public delegate void JoinedEventHandler();

    [Export] private LineEdit addressInput = null!;
    [Export] private UiButton connectButton = null!;
    [Export] private Label status = null!;
    [Export] private UiButton cancelButton = null!;

    private LanSession? boundSession;

    public bool IsOpen => Visible;
    public LineEdit AddressInput => addressInput;
    public UiButton ConnectButton => connectButton;
    public UiButton CancelButton => cancelButton;
    public Label StatusLabel => status;

    public override void _ExitTree()
    {
        UnbindSession();
    }

    /// <summary>Opens the dialog, ready for the Host's address.</summary>
    public void Open()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Visible = true;
        connectButton.Interactable = true;
        BindSession(LanSession.From(this));
        SetStatus("Enter IPv4 address (e.g. 192.168.1.10:7777).", isError: false);
        if (addressInput.IsInsideTree())
        {
            addressInput.GrabFocus();
        }
    }

    /// <summary>Connects to the entered Host address and returns what was entered.</summary>
    public string Connect()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        string entered = addressInput.Text;
        var session = LanSession.From(this);
        if (session == null)
        {
            return entered;
        }

        BindSession(session);
        if (session.StartGuest(entered))
        {
            connectButton.Interactable = false;
            SetStatus(session.StatusMessage, isError: false);
        }
        else
        {
            connectButton.Interactable = true;
            SetStatus(session.LastError, isError: true);
        }

        return entered;
    }

    /// <summary>Abandons any connection attempt and closes the dialog.</summary>
    public void Cancel()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        UnbindSession();
        var session = LanSession.From(this);
        if (session != null && session.IsLanMatch)
        {
            session.CancelJoin();
        }

        Visible = false;
    }

    public void SetStatus(string? text, bool isError)
    {
        UiKit.SetStatusText(status, text, isError);
    }

    /// <summary>Handles Esc (cancel) and Enter (connect). True when the key was used.</summary>
    public bool HandleKey(InputEventKey key)
    {
        if (key.Keycode == Key.Escape)
        {
            EmitSignal(SignalName.CancelRequested);
            return true;
        }

        if ((key.Keycode == Key.Enter || key.Keycode == Key.KpEnter) && connectButton.Interactable)
        {
            EmitSignal(SignalName.ConnectRequested);
            return true;
        }

        return false;
    }

    public void OnConnectPressed() => EmitSignal(SignalName.ConnectRequested);

    public void OnCancelPressed() => EmitSignal(SignalName.CancelRequested);

    private void BindSession(LanSession? session)
    {
        if (boundSession == session)
        {
            return;
        }

        UnbindSession();
        boundSession = session;
        if (boundSession != null)
        {
            boundSession.StateChanged += HandleSessionStateChanged;
        }
    }

    private void UnbindSession()
    {
        if (boundSession != null)
        {
            boundSession.StateChanged -= HandleSessionStateChanged;
            boundSession = null;
        }
    }

    private void HandleSessionStateChanged(LanSessionPhase phase, string message)
    {
        if (!IsOpen)
        {
            return;
        }

        if (phase == LanSessionPhase.InMatchSetup)
        {
            UnbindSession();
            Visible = false;
            EmitSignal(SignalName.Joined);
            return;
        }

        bool hasError = phase == LanSessionPhase.Idle
            && boundSession != null
            && !string.IsNullOrEmpty(boundSession.LastError);

        if (hasError)
        {
            connectButton.Interactable = true;
        }

        SetStatus(message, isError: hasError || phase == LanSessionPhase.Interrupted);
    }
}

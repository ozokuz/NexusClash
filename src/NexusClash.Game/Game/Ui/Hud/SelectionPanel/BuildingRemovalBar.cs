using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The Info card's Deconstruct (or Cancel) and Demolish buttons for one of the player's own
/// buildings or Construction sites, authored in building_removal_bar.tscn. Under attack both grey
/// out with a countdown; Demolish needs a confirming second press. A refused Order is reported at the cursor.
/// </summary>
public sealed partial class BuildingRemovalBar : VBoxContainer
{
    /// <summary>How long a first Demolish press waits for its confirming second press.</summary>
    public const ulong DemolishConfirmMilliseconds = 3000;

    [Export] private Label _statusLabel = null!;
    [Export] private UiButton _deconstructButton = null!;
    [Export] private UiButton _demolishButton = null!;
    [Export] private Color _greyedOut = new(1f, 1f, 1f, 0.45f);

    private Building? _building;
    private MatchController? _match;
    private ulong _demolishArmedUntilMsec;

    /// <summary>Raised when an Order given here is refused, with the message and where the cursor is.</summary>
    public event Action<string, Vector2>? RefusedAtCursor;

    public bool IsShown => Visible;
    public UiButton DeconstructButton => _deconstructButton;
    public UiButton DemolishButton => _demolishButton;
    public string StatusText => _statusLabel.Visible ? _statusLabel.Text : string.Empty;
    public bool IsGreyedOut => _building != null && _building.IsUnderAttack && !_building.IsDeconstructing;

    /// <summary>
    /// Shows the buttons for <paramref name="target"/> when the local player controls it; hides them
    /// for anything else (no building, an enemy's, or a Spectator's view).
    /// </summary>
    public void Refresh(Building? target, bool controllable, MatchController? matchController)
    {
        if (target == null || !controllable || !GodotObject.IsInstanceValid(target) || !target.IsAlive)
        {
            Clear();
            return;
        }

        if (target != _building)
        {
            _demolishArmedUntilMsec = 0;
        }

        _building = target;
        _match = matchController;
        UiKit.SetActive(this, true);

        bool underAttack = target.IsUnderAttack;
        string countdown = underAttack ? $" ({Mathf.CeilToInt(target.UnderAttackSecondsRemaining)} s)" : string.Empty;
        if (target.IsDeconstructing)
        {
            _deconstructButton.Text = "Cancel Deconstruct";
            _deconstructButton.Modulate = Colors.White;
            string status = $"Deconstructing {Mathf.RoundToInt(target.DeconstructProgress * 100f)}%";
            UiKit.SetText(_statusLabel, underAttack ? $"{status}  •  paused under attack{countdown}" : status);
            UiKit.SetActive(_statusLabel, true);
        }
        else
        {
            _deconstructButton.Text = "Deconstruct" + countdown;
            _deconstructButton.Modulate = underAttack ? _greyedOut : Colors.White;
            UiKit.SetActive(_statusLabel, false);
        }

        bool demolishable = target.Type != BuildingType.HQ;
        UiKit.SetActive(_demolishButton, demolishable);
        if (demolishable)
        {
            _demolishButton.Text = underAttack ? "Demolish" + countdown : IsDemolishArmed ? "Confirm Demolish" : "Demolish";
            _demolishButton.Modulate = underAttack ? _greyedOut : Colors.White;
        }
    }

    /// <summary>Hides the buttons and forgets the building.</summary>
    public void Clear()
    {
        _building = null;
        _match = null;
        _demolishArmedUntilMsec = 0;
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the Deconstruct button: starts a Deconstruct, or cancels the running one.</summary>
    public void OnDeconstructPressed()
    {
        if (_building == null)
        {
            return;
        }

        Give(_building.IsDeconstructing ? BuildingRemovalAction.CancelDeconstruct : BuildingRemovalAction.Deconstruct);
    }

    /// <summary>Connected to the Demolish button: the first press asks to confirm, the second Demolishes.</summary>
    public void OnDemolishPressed()
    {
        if (_building == null)
        {
            return;
        }

        if (!IsDemolishArmed && BuildingRemovalService.CanDemolish(_building, out _, allowNetworkProxy: true))
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _demolishArmedUntilMsec = Time.GetTicksMsec() + DemolishConfirmMilliseconds;
            Refresh(_building, true, _match);
            return;
        }

        _demolishArmedUntilMsec = 0;
        Give(BuildingRemovalAction.Demolish);
    }

    private bool IsDemolishArmed => _demolishArmedUntilMsec > Time.GetTicksMsec();

    private void Give(BuildingRemovalAction action)
    {
        Building target = _building!;
        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return;
        }

        if (lan != null && lan.IsLanGuest)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _match?.LanSync?.SendBuildingRemovalToHost(target, action);
            return;
        }

        if (!BuildingRemovalService.TryApply(action, target, _match, out string reason))
        {
            RefusedAtCursor?.Invoke(reason, GetViewport().GetMousePosition());
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Refresh(target, true, _match);
    }
}

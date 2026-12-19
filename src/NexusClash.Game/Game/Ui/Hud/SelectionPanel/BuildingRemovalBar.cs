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

    [Export] private Label statusLabel = null!;
    [Export] private UiButton deconstructButton = null!;
    [Export] private UiButton demolishButton = null!;
    [Export] private Color greyedOut = new(1f, 1f, 1f, 0.45f);

    private Building? building;
    private MatchController? match;
    private ulong demolishArmedUntilMsec;

    /// <summary>Raised when an Order given here is refused, with the message and where the cursor is.</summary>
    public event Action<string, Vector2>? RefusedAtCursor;

    public bool IsShown => Visible;
    public UiButton DeconstructButton => deconstructButton;
    public UiButton DemolishButton => demolishButton;
    public string StatusText => statusLabel.Visible ? statusLabel.Text : string.Empty;
    public bool IsGreyedOut => building != null && building.IsUnderAttack && !building.IsDeconstructing;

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

        if (target != building)
        {
            demolishArmedUntilMsec = 0;
        }

        building = target;
        match = matchController;
        UiKit.SetActive(this, true);

        bool underAttack = target.IsUnderAttack;
        string countdown = underAttack ? $" ({Mathf.CeilToInt(target.UnderAttackSecondsRemaining)} s)" : string.Empty;
        if (target.IsDeconstructing)
        {
            deconstructButton.Text = "Cancel Deconstruct";
            deconstructButton.Modulate = Colors.White;
            string status = $"Deconstructing {Mathf.RoundToInt(target.DeconstructProgress * 100f)}%";
            UiKit.SetText(statusLabel, underAttack ? $"{status}  •  paused under attack{countdown}" : status);
            UiKit.SetActive(statusLabel, true);
        }
        else
        {
            deconstructButton.Text = "Deconstruct" + countdown;
            deconstructButton.Modulate = underAttack ? greyedOut : Colors.White;
            UiKit.SetActive(statusLabel, false);
        }

        bool demolishable = target.Type != BuildingType.HQ;
        UiKit.SetActive(demolishButton, demolishable);
        if (demolishable)
        {
            demolishButton.Text = underAttack ? "Demolish" + countdown : IsDemolishArmed ? "Confirm Demolish" : "Demolish";
            demolishButton.Modulate = underAttack ? greyedOut : Colors.White;
        }
    }

    /// <summary>Hides the buttons and forgets the building.</summary>
    public void Clear()
    {
        building = null;
        match = null;
        demolishArmedUntilMsec = 0;
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the Deconstruct button: starts a Deconstruct, or cancels the running one.</summary>
    public void OnDeconstructPressed()
    {
        if (building == null)
        {
            return;
        }

        Give(building.IsDeconstructing ? BuildingRemovalAction.CancelDeconstruct : BuildingRemovalAction.Deconstruct);
    }

    /// <summary>Connected to the Demolish button: the first press asks to confirm, the second Demolishes.</summary>
    public void OnDemolishPressed()
    {
        if (building == null)
        {
            return;
        }

        if (!IsDemolishArmed && BuildingRemovalService.CanDemolish(building, out _, allowNetworkProxy: true))
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            demolishArmedUntilMsec = Time.GetTicksMsec() + DemolishConfirmMilliseconds;
            Refresh(building, true, match);
            return;
        }

        demolishArmedUntilMsec = 0;
        Give(BuildingRemovalAction.Demolish);
    }

    private bool IsDemolishArmed => demolishArmedUntilMsec > Time.GetTicksMsec();

    private void Give(BuildingRemovalAction action)
    {
        Building target = building!;
        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return;
        }

        if (lan != null && lan.IsLanGuest)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            match?.LanSync?.SendBuildingRemovalToHost(target, action);
            return;
        }

        if (!BuildingRemovalService.TryApply(action, target, match, out string reason))
        {
            RefusedAtCursor?.Invoke(reason, GetViewport().GetMousePosition());
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Refresh(target, true, match);
    }
}

using System;
using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Robots;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The Auto-rearm button of the selection panel: shown while the local player's Combat robots are
/// selected, it shows their setting and asks for the toggle Order when clicked.
/// </summary>
public sealed partial class SelectionPanelView
{
    [Export] private UiButton _autoRearmButton = null!;

    /// <summary>Raised when the player clicks the Auto-rearm button.</summary>
    public event Action? AutoRearmToggleRequested;

    public UiButton AutoRearmButton => _autoRearmButton;

    /// <summary>Shows the button for the selected Combat robots of the local player, read-only Spectators excepted.</summary>
    private void RefreshAutoRearmButton(IReadOnlyList<Robot>? robots)
    {
        int on = 0;
        int off = 0;
        if (robots != null && _side != null)
        {
            foreach (Robot robot in robots)
            {
                if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || robot.Combat == null || robot.Side != _side.Side)
                {
                    continue;
                }

                if (robot.Combat.AutoRearm)
                {
                    on++;
                }
                else
                {
                    off++;
                }
            }
        }

        UiKit.SetActive(_autoRearmButton, on + off > 0);
        if (on + off == 0)
        {
            return;
        }

        _autoRearmButton.Text = off == 0 ? "Auto-rearm: On" : on == 0 ? "Auto-rearm: Off" : "Auto-rearm: Some";
    }

    /// <summary>Connected to the Auto-rearm button in selection_panel.tscn.</summary>
    public void OnAutoRearmClicked()
    {
        if (_side == null)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        AutoRearmToggleRequested?.Invoke();
        RefreshNow();
    }

    private static string AutoRearmNote(Robot robot) =>
        robot.Combat != null && robot.Combat.AutoRearm ? "Auto-rearm on" : "Auto-rearm off";
}

using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Mood;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.TopStrip;

/// <summary>The mood of the Side's people as one word on the Stockpile bar; nothing for a Side without one.</summary>
public sealed partial class StockpileBarView
{
    [Export] private PanelContainer _moodEntry = null!;
    [Export] private Label _mood = null!;

    /// <summary>Raised by a click on the word.</summary>
    public event Action? MoodPressed;

    /// <summary>"Proud", "Steady", "Grumbling"; empty for a Side without a mood.</summary>
    public string MoodWord => _moodEntry.Visible ? _mood.Text : string.Empty;

    private void RefreshMood()
    {
        MoodView? mood = _side != null && _match != null && GodotObject.IsInstanceValid(_match) ? _match.LastView?.SideOf(_side.Side)?.Mood : null;
        MoodDefinition? rules = mood != null ? _match!.Config.MoodOf(_side!.Side) : null;
        UiKit.SetActive(_moodEntry, rules != null);
        if (rules != null)
        {
            MoodPanel.SetStyle(_mood, MoodPanel.StyleOf(mood!.Step));
            UiKit.SetSteadyText(_mood, rules.Steps[(int)mood.Step].DisplayName);
        }
    }

    private void ReadMoodClick(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            MoodPressed?.Invoke();
        }
    }
}

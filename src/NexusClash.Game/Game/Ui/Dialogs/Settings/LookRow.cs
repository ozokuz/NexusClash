using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>The row that picks the look of the UI, authored in look_row.tscn: a sample of each look beside the others.</summary>
public sealed partial class LookRow : SettingsLine
{
    public const string ScenePath = "res://Game/Ui/Dialogs/Settings/look_row.tscn";

    [Export] private Label _label = null!;
    [Export] private Label _note = null!;
    [Export] private Container _looks = null!;
    [Export] private PackedScene _sampleScene = null!;

    private readonly List<LookSample> _samples = [];
    private LookRowDefinition _definition = null!;
    private Action<Action> _change = null!;

    public override string LabelText => _label.Text;
    public override Control Control => _samples.First(sample => sample.LookName == _definition.Look.Value);
    public override IReadOnlyList<Control> Stops => _samples;
    public IReadOnlyList<LookSample> Samples => _samples;

    /// <param name="change">Runs each change the player makes.</param>
    public void Bind(LookRowDefinition definition, Action<Action> change)
    {
        _definition = definition;
        _change = change;
        _label.Text = definition.Label;
        _note.Text = definition.Note;
        foreach (string look in definition.Look.Choices)
        {
            LookSample sample = _sampleScene.Instantiate<LookSample>();
            _looks.AddChild(sample);
            _samples.Add(sample);
            sample.Bind(look);
            sample.Pressed += () => Pick(look);
            sample.FocusEntered += OnFocusChanged;
            sample.FocusExited += OnFocusChanged;
        }

        Refresh();
    }

    public override void Refresh()
    {
        foreach (LookSample sample in _samples)
        {
            sample.ShowPicked(sample.LookName == _definition.Look.Value);
        }
    }

    private void Pick(string look)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _change(() => _definition.Look.Value = look);
    }

    private void OnFocusChanged() => ShowMark(_samples.Any(sample => sample.HasFocus(ignoreHiddenFocus: true)));
}

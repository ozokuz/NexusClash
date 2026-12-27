using System;
using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>
/// One row of the Settings screen, authored in setting_row.tscn: a label with a note, one of four controls, the value and a button back to the default.
/// Which control it shows follows from its <see cref="SettingRowDefinition"/>.
/// </summary>
public sealed partial class SettingRow : PanelContainer
{
    [Export] private Label _label = null!;
    [Export] private Label _note = null!;
    [Export] private HSlider _slider = null!;
    [Export] private OptionButton _choice = null!;
    [Export] private UiButton _switch = null!;
    [Export] private Panel _knob = null!;
    [Export] private UiButton _action = null!;
    [Export] private Control _valueSlot = null!;
    [Export] private Label _value = null!;
    [Export] private SideColourSwatches _colours = null!;
    [Export] private UiButton _reset = null!;

    private SettingRowDefinition _definition = null!;
    private Action<Action> _change = null!;
    private bool _isDragging;

    public GameSetting? Setting => _definition.Setting;
    public string LabelText => _label.Text;
    public string ValueText => _value.Text;
    public HSlider Slider => _slider;
    public OptionButton Choice => _choice;
    public UiButton Switch => _switch;
    public UiButton Action => _action;
    public UiButton ResetButton => _reset;

    /// <summary>What takes the keyboard here.</summary>
    public Control Control => _definition switch
    {
        SliderRow => _slider,
        ChoiceRow => _choice,
        SwitchRow => _switch,
        _ => _action
    };

    /// <summary>Whether the keyboard can stop here.</summary>
    public bool IsEnabled => Control.FocusMode != FocusModeEnum.None;

    /// <summary>Shows <paramref name="definition"/> from now on.</summary>
    /// <param name="change">Runs each change the player makes.</param>
    public void Bind(SettingRowDefinition definition, Action<Action> change)
    {
        _definition = definition;
        _change = change;
        _label.Text = definition.Label;
        _note.Text = definition.Note;
        _note.Visible = definition.Note.Length > 0;
        foreach (Control control in new Control[] { _slider, _choice, _switch, _action })
        {
            control.Visible = control == Control;
        }

        _colours.Visible = definition is ChoiceRow { ShowsSideColours: true };
        _value.Visible = !_colours.Visible;
        _valueSlot.Visible = definition is not (ChoiceRow { ShowsSideColours: false } or ActionRow);
        _choice.GetPopup().ThemeTypeVariation = UiStyles.SettingsDropdownPopup;
        if (definition is SliderRow slider)
        {
            // A slider that gets other bounds moves, which is no change by the player.
            _slider.SetBlockSignals(true);
            _slider.MinValue = Mathf.RoundToInt(slider.Number.Min * 100f);
            _slider.MaxValue = Mathf.RoundToInt(slider.Number.Max * 100f);
            _slider.Step = slider.Step;
            _slider.SetBlockSignals(false);
        }

        Refresh();
    }

    /// <summary>Shows what is set now.</summary>
    public void Refresh()
    {
        bool isEnabled = _definition.IsEnabled();
        Control.FocusMode = isEnabled ? FocusModeEnum.All : FocusModeEnum.None;
        switch (_definition)
        {
            case SliderRow slider:
                _slider.SetValueNoSignal(slider.Number.Percent);
                ShowPercent(slider.Number.Percent);
                break;
            case ChoiceRow choice:
                ShowOptions(choice.Options());
                _choice.Selected = choice.Picked();
                _choice.Disabled = !isEnabled;
                break;
            case SwitchRow row:
                _switch.ThemeTypeVariation = row.Switch.Value ? UiStyles.ToggleOnButton : UiStyles.ToggleButton;
                _knob.Position = new Vector2(row.Switch.Value ? 24f : 4f, 4f);
                UiKit.SetText(_value, row.Switch.Value ? "On" : "Off");
                break;
            case ActionRow action:
                _action.Text = action.Button;
                _action.Interactable = isEnabled;
                _action.Label.ThemeTypeVariation = (isEnabled ? UiTextStyle.ButtonSmall : UiTextStyle.ButtonSmallMuted).Variation;
                break;
        }

        // The keyboard goes back to the control when the button it was on goes away.
        bool canReset = Setting is { IsDefault: false };
        if (!canReset && _reset.HasFocus())
        {
            Control.GrabFocus();
        }

        UiKit.SetActive(_reset, canReset);
    }

    private void ShowPercent(double percent) => UiKit.SetText(_value, $"{percent:0}%");

    private void ShowOptions(IReadOnlyList<string> options)
    {
        while (_choice.ItemCount > options.Count)
        {
            _choice.RemoveItem(_choice.ItemCount - 1);
        }

        for (int i = 0; i < options.Count; i++)
        {
            if (i == _choice.ItemCount)
            {
                _choice.AddItem(options[i]);
            }
            else if (_choice.GetItemText(i) != options[i])
            {
                _choice.SetItemText(i, options[i]);
            }
        }
    }

    // Connected to the controls in setting_row.tscn.
    private void OnSliderDragStarted() => _isDragging = true;

    private void OnSliderMoved(double percent)
    {
        ShowPercent(percent);
        if (!_isDragging || _definition is SliderRow { WaitsForRelease: false })
        {
            Set(percent);
        }
    }

    private void OnSliderReleased(bool _)
    {
        _isDragging = false;
        Set(_slider.Value);
    }

    private void Set(double percent)
    {
        if (_definition is SliderRow row)
        {
            _change(() => row.Number.Value = (float)(percent / 100.0));
            if (!_isDragging)
            {
                PlaySample();
            }
        }
    }

    private void PlaySample()
    {
        if (_definition is SliderRow { Sample: AudioCue sample })
        {
            NexusClashAudio.PlayCue(this, sample);
        }
    }

    private void OnChoicePicked(long index)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (_definition is ChoiceRow choice)
        {
            _change(() => choice.Pick((int)index));
        }
    }

    private void OnSwitchPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (_definition is SwitchRow row)
        {
            _change(() => row.Switch.Value = !row.Switch.Value);
        }
    }

    private void OnActionPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        if (_definition is ActionRow action)
        {
            _change(action.Press);
        }
    }

    private void OnResetPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _change(() => Setting?.Reset());
    }

    /// <summary>Marks the row while the keyboard is on it.</summary>
    private void OnFocusChanged() =>
        ThemeTypeVariation = Control.HasFocus(ignoreHiddenFocus: true) || _reset.HasFocus(ignoreHiddenFocus: true) ? UiStyles.ListRowMarked : UiStyles.ListRow;
}

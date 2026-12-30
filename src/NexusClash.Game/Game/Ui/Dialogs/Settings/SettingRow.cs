using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>
/// One row of the Settings screen, authored in setting_row.tscn: a label with a note, one of four controls, the value and a button back to the default,
/// and before them one that folds its details open. Which control it shows follows from its <see cref="SettingRowDefinition"/>.
/// </summary>
public sealed partial class SettingRow : SettingsLine
{
    public const string ScenePath = "res://Game/Ui/Dialogs/Settings/setting_row.tscn";
    private const float IndentWidth = 18f;

    [Export] private Control _indent = null!;
    [Export] private UiButton _fold = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _label = null!;
    [Export] private Label _note = null!;
    [Export] private HSlider _slider = null!;
    [Export] private OptionButton _choice = null!;
    [Export] private UiButton _switch = null!;
    [Export] private Panel _knob = null!;
    [Export] private Label _switchText = null!;
    [Export] private UiButton _action = null!;
    [Export] private Control _valueSlot = null!;
    [Export] private Label _value = null!;
    [Export] private SideColourSwatches _colours = null!;
    [Export] private UiButton _reset = null!;

    private SettingRowDefinition _definition = null!;
    private Action<Action> _change = null!;
    private bool _isDragging;

    public GameSetting? Setting => _definition.Setting;

    /// <summary>Raised when the player folds the details open or shut; the page does it.</summary>
    public event Action? FoldPressed;

    public override string LabelText => _label.Text;
    public string ValueText => _definition is SwitchRow ? _switchText.Text : _value.Text;
    public HSlider Slider => _slider;
    public OptionButton Choice => _choice;
    public UiButton Switch => _switch;
    public UiButton Action => _action;
    public UiButton ResetButton => _reset;
    public UiButton FoldButton => _fold;

    public override Control Control => IsEnabled || !_fold.Visible ? Setter : _fold;

    public override IReadOnlyList<Control> Stops =>
        [.. ((IEnumerable<Control>)[_fold, .. IsEnabled ? [Setter] : (Control[])[], _reset]).Where(stop => stop.Visible)];

    /// <summary>What sets it.</summary>
    private Control Setter => _definition switch
    {
        SliderRow => _slider,
        ChoiceRow => _choice,
        SwitchRow => _switch,
        _ => _action
    };

    /// <summary>Whether the setting does anything now.</summary>
    public bool IsEnabled => Setter.FocusMode != FocusModeEnum.None;

    /// <summary>Shows <paramref name="definition"/> from now on.</summary>
    /// <param name="change">Runs each change the player makes.</param>
    /// <param name="depth">Under how many others it is folded.</param>
    public void Bind(SettingRowDefinition definition, Action<Action> change, int depth)
    {
        _definition = definition;
        _change = change;
        _label.Text = definition.Label;
        _note.Text = definition.Note;
        _note.Visible = definition.Note.Length > 0;
        foreach (Control control in new Control[] { _slider, _choice, _switch, _action })
        {
            control.Visible = control == Setter;
        }

        _switchText.Visible = definition is SwitchRow;

        _indent.Visible = depth > 0;
        _indent.CustomMinimumSize = new Vector2(depth * IndentWidth, 0f);
        _icon.Visible = definition.Icon != null;
        _icon.Texture = definition.Icon;
        _fold.Visible = definition.Details.Count > 0;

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
    public override void Refresh()
    {
        bool isEnabled = _definition.IsEnabled();
        if (!isEnabled && Setter.HasFocus())
        {
            // A button that did all it can loses the keyboard, which goes on from here.
            (_fold.Visible ? _fold : Setter.FindValidFocusNeighbor(Side.Bottom))?.GrabFocus();
        }

        Setter.FocusMode = isEnabled ? FocusModeEnum.All : FocusModeEnum.None;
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
                _knob.ThemeTypeVariation = row.Switch.Value ? UiStyles.ToggleKnobOn : UiStyles.ToggleKnob;
                _knob.Position = new Vector2(row.Switch.Value ? 24f : 4f, 4f);
                UiKit.SetText(_switchText, row.Switch.Value ? "On" : "Off");
                _switchText.ThemeTypeVariation = row.Switch.Value ? UiStyles.SettingsRowLabel : UiStyles.BodyMutedLabel;
                break;
            case ActionRow action:
                _action.Text = action.Button;
                _action.Interactable = isEnabled;
                _action.Label.ThemeTypeVariation = (isEnabled ? UiTextStyle.ButtonSmall : UiTextStyle.ButtonSmallMuted).Variation;
                break;
        }

        // The keyboard goes back to the control when the button it was on goes away.
        bool canReset = _definition is not ActionRow && !_definition.IsDefault();
        if (!canReset && _reset.HasFocus())
        {
            Control.GrabFocus();
        }

        UiKit.SetActive(_reset, canReset);
    }

    /// <summary>Says whether the details show.</summary>
    public void ShowFold(bool isOpen) => _fold.Text = isOpen ? "–" : "+";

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
        _change(_definition.Reset);
    }

    private void OnFoldPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        FoldPressed?.Invoke();
    }

    private void OnFocusChanged() => ShowMark(Stops.Any(stop => stop.HasFocus(ignoreHiddenFocus: true)));
}

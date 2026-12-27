using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Player;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>
/// One action with what does it, authored in binding_row.tscn: a button for each key, one to add another, one to take all away and one back to the default.
/// Whatever may take a key from another action goes through the <see cref="BindingPrompt"/>.
/// </summary>
public sealed partial class BindingRow : SettingsLine
{
    public const string ScenePath = "res://Game/Ui/Dialogs/Settings/binding_row.tscn";
    private const int MostKeys = 3;
    private const float KeyPadding = 24f;
    private static readonly StringName _delete = "ui_text_delete";
    private static readonly StringName _backspace = "ui_text_backspace";

    [Export] private Label _label = null!;
    [Export] private Label _changed = null!;
    [Export] private Container _keys = null!;
    [Export] private UiButton _add = null!;
    [Export] private UiButton _clear = null!;
    [Export] private UiButton _reset = null!;
    [Export] private PackedScene _keyScene = null!;

    private readonly List<UiButton> _keyButtons = [];
    private BindRow _definition = null!;
    private BindingPrompt _prompt = null!;

    public GameAction Action => _definition.Action;
    public override string LabelText => _label.Text;
    public UiButton AddButton => _add;
    public UiButton ClearButton => _clear;
    public UiButton ResetButton => _reset;

    /// <summary>The buttons of the keys that do it, in order.</summary>
    public IReadOnlyList<UiButton> KeyButtons => [.. _keyButtons.Take(Bindings.Count)];

    public override Control Control => Bindings.Count > 0 ? _keyButtons[0] : _add;

    public override IReadOnlyList<Control> Stops =>
        [.. ((IEnumerable<Control>)[.. _keyButtons, _add, _clear, _reset]).Where(button => button.Visible)];

    private IReadOnlyList<Binding> Bindings => _definition.Bindings.Of(Action);

    public void Bind(BindRow definition, BindingPrompt prompt)
    {
        _definition = definition;
        _prompt = prompt;
        _label.Text = definition.Label;
        foreach (UiButton button in new[] { _add, _clear, _reset })
        {
            Watch(button);
        }

        Refresh();
    }

    public override void Refresh()
    {
        IReadOnlyList<Binding> bindings = Bindings;
        while (_keyButtons.Count < bindings.Count)
        {
            AddKeyButton(_keyButtons.Count);
        }

        for (int i = 0; i < _keyButtons.Count; i++)
        {
            UiKit.SetActive(_keyButtons[i], i < bindings.Count);
            if (i < bindings.Count)
            {
                ShowText(_keyButtons[i], bindings[i].Label);
            }
        }

        ShowText(_add, bindings.Count == 0 ? "Set" : "+");
        UiKit.SetActive(_add, bindings.Count < MostKeys);
        UiKit.SetActive(_clear, bindings.Count > 0);
        bool isChanged = !_definition.IsDefault();
        UiKit.SetActive(_reset, isChanged);
        UiKit.SetActive(_changed, isChanged);
        UiKit.SetText(_changed, $"Changed. Was {string.Join(" or ", Action.Defaults.Select(binding => binding.Label))}");
    }

    /// <summary>Gives the keyboard to the key in <paramref name="place"/>, or where the row starts when it has none there.</summary>
    public void TakeFocus(int place) => (place >= 0 && place < Bindings.Count ? _keyButtons[place] : Control).GrabFocus();

    private static void ShowText(UiButton button, string text)
    {
        if (button.Text != text)
        {
            button.Text = text;
            button.CustomMinimumSize = new Vector2(Mathf.Max(button.CustomMinimumSize.Y + 8f, button.Label.GetMinimumSize().X + KeyPadding), button.CustomMinimumSize.Y);
        }
    }

    private void AddKeyButton(int place)
    {
        UiButton button = _keyScene.Instantiate<UiButton>();
        _keys.AddChild(button);
        _keys.MoveChild(button, place);
        _keyButtons.Add(button);
        Watch(button);
        button.Pressed += () => Ask(place);
        button.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } || input.IsActionPressed(_delete) || input.IsActionPressed(_backspace))
            {
                button.AcceptEvent();
                TakeAway(place);
            }
        };
    }

    private void Watch(UiButton button)
    {
        button.FocusEntered += OnFocusChanged;
        button.FocusExited += OnFocusChanged;
    }

    private void OnFocusChanged() => ShowMark(Stops.Any(stop => stop.HasFocus(ignoreHiddenFocus: true)));

    private void Ask(int place)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _prompt.Listen(this, place);
    }

    private void TakeAway(int place)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _definition.Bindings.Set(Action, [.. Bindings.Where((_, i) => i != place)]);
        TakeFocus(Mathf.Min(place, Bindings.Count - 1));
    }

    // Connected to the buttons in binding_row.tscn.
    private void OnAddPressed() => Ask(Bindings.Count);

    private void OnClearPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _definition.Bindings.Set(Action, []);
        TakeFocus(0);
    }

    private void OnResetPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _prompt.Propose(this, 0, Action.Defaults);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Player;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>
/// Changes what does an action, authored in binding_prompt.tscn over the rest of the Settings screen: waits for a key or button, and asks before another action loses it.
/// While it waits, everything pressed is its own, also what moves the focus; Escape only ends the waiting.
/// </summary>
public sealed partial class BindingPrompt : Panel
{
    [Export] private Label _heading = null!;
    [Export] private Label _detail = null!;
    [Export] private Label _reason = null!;
    [Export] private UiButton _takeButton = null!;
    [Export] private UiButton _cancelButton = null!;

    private BindingRow _row = null!;
    private int _place;
    private bool _isListening;
    private IReadOnlyList<Binding> _wanted = [];

    /// <summary>A modifier that is down and binds once it is let go, so that Alt+Tab to another window binds nothing.</summary>
    private Binding _heldModifier;

    /// <summary>What was taken last: until it is let go, it does nothing else, such as moving the focus.</summary>
    private Binding _swallowed;

    /// <summary>Raised when it opens, and with the row and the place of its key when it is done.</summary>
    public event Action? Opened;
    public event Action<BindingRow, int>? Closed;

    public bool IsOpen => Visible;
    public UiButton TakeButton => _takeButton;
    public UiButton CancelButton => _cancelButton;
    public string DetailText => _detail.Text;

    /// <summary>Why the last key was refused; empty when none was.</summary>
    public string ReasonText => _reason.Text;

    /// <summary>Waits for what is to do the action of <paramref name="row"/>, instead of its key in <paramref name="place"/>, or as one more past the last.</summary>
    public void Listen(BindingRow row, int place)
    {
        _heldModifier = default;
        _isListening = true;
        Show(row, place, row.LabelText, "Press a key or a mouse button.");
        // Else Space or Enter would press what it stands on.
        GetViewport().GuiReleaseFocus();
    }

    /// <summary>Has <paramref name="wanted"/> do the action of <paramref name="row"/>, after asking when others would lose any of it.</summary>
    public void Propose(BindingRow row, int place, IReadOnlyList<Binding> wanted)
    {
        ControlBindings bindings = ControlBindings.Current;
        (Binding Binding, GameAction Other)[] taken = [.. wanted.SelectMany(binding => bindings.Collisions(row.Action, binding).Select(other => (binding, other)))];
        if (taken.Length == 0)
        {
            bindings.Set(row.Action, wanted);
            Close(row, place);
            return;
        }

        _isListening = false;
        _wanted = wanted;
        string[] keys = [.. taken.Select(each => each.Binding.Label).Distinct()];
        Show(row, place, $"{string.Join(" and ", keys)} {(keys.Length == 1 ? "is" : "are")} in use",
            string.Join("\n", taken.GroupBy(each => each.Other).Select(each => LossOf(each.Key, [.. each.Select(one => one.Binding)]))) + $"\n\nGive {(keys.Length == 1 ? "it" : "them")} to “{row.LabelText}” instead?");
        _takeButton.GrabFocus();
    }

    public void Cancel()
    {
        if (Visible)
        {
            Close(_row, _place);
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not (InputEventKey or InputEventMouseButton))
        {
            return;
        }

        var binding = Binding.Of(@event);
        if (binding == _swallowed && !_swallowed.IsNone)
        {
            bool isStillDown = @event.IsPressed() && @event.IsEcho();
            if (!@event.IsPressed() || isStillDown)
            {
                _swallowed = isStillDown ? _swallowed : default;
                GetViewport().SetInputAsHandled();
                return;
            }

            _swallowed = default;
        }

        if (!Visible || ControlsOverlay.IsOpenIn(this))
        {
            return;
        }

        if (binding == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            if (@event.IsPressed() && !@event.IsEcho())
            {
                _swallowed = binding;
                Cancel();
            }
        }
        else if (_isListening && !(@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } click && _cancelButton.GetGlobalRect().HasPoint(click.Position)))
        {
            GetViewport().SetInputAsHandled();
            Hear(binding, @event.IsPressed(), @event.IsEcho());
        }
    }

    public override void _Notification(int what)
    {
        // Whoever lets go in another window is not heard here.
        if (what == NotificationApplicationFocusOut || what == NotificationWMWindowFocusOut)
        {
            _heldModifier = default;
            _swallowed = default;
        }
    }

    private void Hear(Binding binding, bool isPressed, bool isEcho)
    {
        if (isEcho)
        {
            return;
        }

        if (isPressed && binding.IsModifier)
        {
            _heldModifier = binding;
        }
        else if (isPressed || binding == _heldModifier)
        {
            _heldModifier = default;
            Take(binding, isStillDown: isPressed && !binding.IsWheel);
        }
    }

    private void Take(Binding binding, bool isStillDown)
    {
        string reason = WhyNot(_row.Action, binding);
        if (reason.Length > 0)
        {
            _reason.Text = reason;
            return;
        }

        _swallowed = isStillDown ? binding : default;
        IReadOnlyList<Binding> now = ControlBindings.Current.Of(_row.Action);
        Propose(_row, _place, [.. now.Take(_place), binding, .. now.Skip(_place + 1).Where(other => other != binding)]);
    }

    /// <summary>Why <paramref name="binding"/> can't do <paramref name="action"/> at all; empty when it can.</summary>
    private static string WhyNot(GameAction action, Binding binding) => ControlBindings.Current.Check(action, binding) switch
    {
        BindOutcome.CantBeHeld => "This has to be held down, and the wheel can't be.",
        BindOutcome.Fixed when binding.IsNone => "The game can't tell which key that is.",
        BindOutcome.Fixed when binding == MouseButton.Left => "The left mouse button always selects and confirms.",
        BindOutcome.Fixed when binding == MouseButton.Right => "The right mouse button always gives orders and cancels.",
        BindOutcome.Fixed => $"{binding.Label} is fixed where this works: the arrows and Enter move around there.",
        _ => string.Empty
    };

    private static string LossOf(GameAction other, Binding[] lost)
    {
        string keys = string.Join(" and ", lost.Select(binding => binding.Label));
        string rest = string.Join(" and ", ControlBindings.Current.Of(other).Except(lost).Select(binding => binding.Label));
        return $"{keys}: “{other.Name}” ({other.Section}), which would {(rest.Length == 0 ? "have no key left" : $"keep {rest}")}.";
    }

    private void Show(BindingRow row, int place, string heading, string detail)
    {
        _row = row;
        _place = place;
        _heading.Text = heading;
        _detail.Text = detail;
        _reason.Text = string.Empty;
        _reason.Visible = _isListening;
        _takeButton.Visible = !_isListening;
        _cancelButton.Text = _isListening ? "Cancel (Esc)" : "Cancel";
        _cancelButton.FocusMode = _isListening ? FocusModeEnum.None : FocusModeEnum.All;
        if (!Visible)
        {
            Visible = true;
            Opened?.Invoke();
        }
    }

    private void Close(BindingRow row, int place)
    {
        _isListening = false;
        Visible = false;
        Closed?.Invoke(row, place);
    }

    // Connected to the buttons in binding_prompt.tscn.
    private void OnTakePressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        ControlBindings.Current.Set(_row.Action, _wanted, takesFromOthers: true);
        Close(_row, _place);
    }

    private void OnCancelPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Cancel();
    }
}

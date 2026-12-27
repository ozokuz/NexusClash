using System;
using Godot;

namespace NexusClash.Player;

/// <summary>
/// One thing a player can press: a key by its place on the keyboard, as US QWERTY names it, or a mouse button, a turn of the wheel included.
/// </summary>
public readonly record struct Binding
{
    private const string MousePrefix = "Mouse";

    private Binding(Key key, MouseButton button) => (Key, Button) = (key, button);

    /// <summary>The key, or none for a mouse button.</summary>
    public Key Key { get; }

    /// <summary>The mouse button, or none for a key.</summary>
    public MouseButton Button { get; }

    public bool IsNone => this == default;

    public bool IsWheel => Button is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight;

    /// <summary>A key that is mostly held to change what another does, such as Shift.</summary>
    public bool IsModifier => Key is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta;

    public static implicit operator Binding(Key key) => new(key, MouseButton.None);

    public static implicit operator Binding(MouseButton button) => new(Key.None, button);

    /// <summary>What <paramref name="input"/> presses or lets go; none for anything but a key or a button. An event made in code may name only a key's letter: then that is its place.</summary>
    public static Binding Of(InputEvent input) => input switch
    {
        // Some players move Escape to another place, and it is no key to bind.
        InputEventKey { Keycode: Key.Escape } => Key.Escape,
        InputEventKey key => key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode,
        InputEventMouseButton click => click.ButtonIndex,
        _ => default,
    };

    /// <summary>
    /// Whether it is down: as <paramref name="input"/> tells for a modifier key or a mouse button, where there is one, and otherwise as the devices do.
    /// </summary>
    public bool IsDown(InputEvent? input = null)
    {
        if (IsNone || IsWheel)
        {
            return false;
        }

        if (Button != MouseButton.None)
        {
            return input is InputEventMouse mouse ? ((long)mouse.ButtonMask & (1L << ((int)Button - 1))) != 0 : Input.IsMouseButtonPressed(Button);
        }

        if (input is InputEventWithModifiers with)
        {
            switch (Key)
            {
                case Key.Shift:
                    return with.ShiftPressed;
                case Key.Ctrl:
                    return with.CtrlPressed;
                case Key.Alt:
                    return with.AltPressed;
                case Key.Meta:
                    return with.MetaPressed;
            }
        }

        // Input made in code may name only the letter, which counts where the layout has it in this place.
        return Input.IsPhysicalKeyPressed(Key) || (Input.IsKeyPressed(Key) && KeyboardLayout.LetterAt(Key) == Key);
    }

    /// <summary>What the player finds printed on it, such as "Q", "Space" or "MMB"; empty for none.</summary>
    public string Label => Button switch
    {
        MouseButton.None => KeyboardLayout.LabelOf(Key),
        MouseButton.Left => "LMB",
        MouseButton.Right => "RMB",
        MouseButton.Middle => "MMB",
        MouseButton.WheelUp => "Wheel up",
        MouseButton.WheelDown => "Wheel down",
        MouseButton.WheelLeft => "Wheel left",
        MouseButton.WheelRight => "Wheel right",
        MouseButton.Xbutton1 => "Mouse 4",
        MouseButton.Xbutton2 => "Mouse 5",
        _ => $"Mouse {(int)Button}",
    };

    /// <summary>As settings.cfg keeps it: "Q" or "MouseMiddle".</summary>
    public string ToText() => Button != MouseButton.None ? $"{MousePrefix}{Button}" : Key.ToString();

    /// <summary>Reads what <see cref="ToText"/> wrote; false for anything else.</summary>
    public static bool TryParse(string text, out Binding binding)
    {
        binding = text.StartsWith(MousePrefix, StringComparison.Ordinal) && Enum.TryParse(text[MousePrefix.Length..], out MouseButton button) ? button
            : Enum.TryParse(text, out Key key) ? key
            : default(Binding);
        return !binding.IsNone && binding.ToText() == text;
    }
}

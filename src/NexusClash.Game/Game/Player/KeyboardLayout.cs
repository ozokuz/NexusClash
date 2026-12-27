using Godot;

namespace NexusClash.Player;

/// <summary>What the player's keyboard layout has on a key named by its place. Without a display, such as in tests, that is US QWERTY.</summary>
public static class KeyboardLayout
{
    /// <summary>The letter that the key at <paramref name="place"/> types.</summary>
    public static Key LetterAt(Key place) => IsKnown(place) && DisplayServer.KeyboardGetKeycodeFromPhysical(place) is var letter and not Key.None ? letter : place;

    /// <summary>What is printed on the key at <paramref name="place"/>; empty for none.</summary>
    public static string LabelOf(Key place)
    {
        // Every layout has the digits on their row, some behind Shift.
        if (place is >= Key.Key0 and <= Key.Key9)
        {
            return ((int)(place - Key.Key0)).ToString();
        }

        Key printed = IsKnown(place) && DisplayServer.KeyboardGetLabelFromPhysical(place) is var label and not Key.None ? label : place;
        return printed switch
        {
            Key.None => string.Empty,
            Key.Escape => FixedInputs.Escape,
            Key.Space => "Space",
            < Key.Special => char.ConvertFromUtf32((int)printed).ToUpperInvariant(),
            _ => OS.GetKeycodeString(printed).Replace("Kp ", "Num "),
        };
    }

    /// <summary>
    /// Whether the display server can tell what the layout has there. Only letters and signs move about, and on Linux Godot 4.7 mistakes two
    /// places for others: the comma for that of the keypad, and the backtick for the key beside the left Shift.
    /// </summary>
    private static bool IsKnown(Key place) => place is > Key.Space and < Key.Special and not (Key.Comma or Key.Quoteleft) && DisplayServer.GetName() != "headless";
}

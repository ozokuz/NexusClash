using Godot;

namespace NexusClash.Player;

/// <summary>What key caps say for the inputs that no player can change. Everything else gets its label from <see cref="ControlBindings"/>.</summary>
public static class FixedInputs
{
    public const string Escape = "Esc";
    public const string Enter = "Enter";
    public const string Up = "Up";
    public const string Down = "Down";
    public const string Left = "Left";
    public const string Right = "Right";

    /// <summary>Goes to the next field of a form.</summary>
    public const string NextField = "Tab";

    public static readonly string LeftClick = ((Binding)MouseButton.Left).Label;
    public static readonly string RightClick = ((Binding)MouseButton.Right).Label;
}

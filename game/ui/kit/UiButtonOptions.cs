namespace NexusClash.Ui.Kit;

/// <summary>Options for <see cref="UiKit.Button"/>: which theme variation and the per-instance layout.</summary>
public sealed class UiButtonOptions
{
    public string Variation = UiStyles.Button;
    public float Height = 44f;
    public UiTextStyle TextStyle = UiTextStyle.Button;
    public string? Hotkey;
    public float Padding = 10f;
}

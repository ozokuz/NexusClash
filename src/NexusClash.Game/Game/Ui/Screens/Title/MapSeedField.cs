using System;
using System.Globalization;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The Map seed in Match setup, authored in match_setup.tscn: a text field holding the seed as a
/// whole number, a re-roll button and a copy button. The Host can type a seed someone shared; the
/// Guest sees it read-only and can still copy it.
/// </summary>
public sealed partial class MapSeedField : HBoxContainer
{
    [Export] private LineEdit seedEdit = null!;
    [Export] private UiButton rerollButton = null!;
    [Export] private UiButton copyButton = null!;

    private readonly RowHighlight highlight = new();

    /// <summary>Raised when the player types in the field.</summary>
    public event Action? Edited;

    /// <summary>Raised when the player asks for a new random seed.</summary>
    public event Action? RerollRequested;

    public LineEdit SeedEdit => seedEdit;
    public UiButton RerollButton => rerollButton;
    public UiButton CopyButton => copyButton;
    public bool IsReadOnly { get; private set; }
    public bool IsHighlighted => highlight.IsActive;
    public string LastCopiedSeed { get; private set; } = string.Empty;

    public override void _Process(double delta) => highlight.Process(this, delta);

    /// <summary>Shows <paramref name="seed"/> without raising <see cref="Edited"/>.</summary>
    public void Display(int seed)
    {
        string text = Format(seed);
        if (seedEdit.Text != text)
        {
            seedEdit.Text = text;
        }

        copyButton.Text = "Copy";
    }

    /// <summary>Reads the typed seed; false with a reason when the text is not a whole number.</summary>
    public bool TryGetSeed(out int seed, out string reason)
    {
        if (int.TryParse(seedEdit.Text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seed))
        {
            reason = string.Empty;
            return true;
        }

        reason = $"The Map seed must be a whole number between {int.MinValue} and {int.MaxValue}.";
        return false;
    }

    /// <summary>The Guest's view: the seed can't be typed or re-rolled, only copied.</summary>
    public void SetReadOnly(bool readOnly)
    {
        IsReadOnly = readOnly;
        seedEdit.Editable = !readOnly;
        rerollButton.Visible = !readOnly;
    }

    /// <summary>Briefly tints the field to draw attention to a change made elsewhere.</summary>
    public void Highlight() => highlight.Start(this);

    /// <summary>Ends any running <see cref="Highlight"/> at once.</summary>
    public void ClearHighlight() => highlight.Clear(this);

    public static string Format(int seed) => seed.ToString(CultureInfo.InvariantCulture);

    private void OnSeedTextChanged(string text)
    {
        if (IsReadOnly)
        {
            return;
        }

        copyButton.Text = "Copy";
        Edited?.Invoke();
    }

    private void OnRerollPressed()
    {
        if (IsReadOnly)
        {
            return;
        }

        RerollRequested?.Invoke();
    }

    private void OnCopyPressed()
    {
        string text = seedEdit.Text.Trim();
        if (text.Length == 0)
        {
            return;
        }

        LastCopiedSeed = text;
        DisplayServer.ClipboardSet(text);
        copyButton.Text = "Copied!";
    }
}

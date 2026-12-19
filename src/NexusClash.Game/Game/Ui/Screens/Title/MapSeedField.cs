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
    [Export] private LineEdit _seedEdit = null!;
    [Export] private UiButton _rerollButton = null!;
    [Export] private UiButton _copyButton = null!;

    private readonly RowHighlight _highlight = new();

    /// <summary>Raised when the player types in the field.</summary>
    public event Action? Edited;

    /// <summary>Raised when the player asks for a new random seed.</summary>
    public event Action? RerollRequested;

    public LineEdit SeedEdit => _seedEdit;
    public UiButton RerollButton => _rerollButton;
    public UiButton CopyButton => _copyButton;
    public bool IsReadOnly { get; private set; }
    public bool IsHighlighted => _highlight.IsActive;
    public string LastCopiedSeed { get; private set; } = string.Empty;

    public override void _Process(double delta) => _highlight.Process(this, delta);

    /// <summary>Shows <paramref name="seed"/> without raising <see cref="Edited"/>.</summary>
    public void Display(int seed)
    {
        string text = Format(seed);
        if (_seedEdit.Text != text)
        {
            _seedEdit.Text = text;
        }

        _copyButton.Text = "Copy";
    }

    /// <summary>Reads the typed seed; false with a reason when the text is not a whole number.</summary>
    public bool TryGetSeed(out int seed, out string reason)
    {
        if (int.TryParse(_seedEdit.Text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seed))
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
        _seedEdit.Editable = !readOnly;
        _rerollButton.Visible = !readOnly;
    }

    /// <summary>Briefly tints the field to draw attention to a change made elsewhere.</summary>
    public void Highlight() => _highlight.Start(this);

    /// <summary>Ends any running <see cref="Highlight"/> at once.</summary>
    public void ClearHighlight() => _highlight.Clear(this);

    public static string Format(int seed) => seed.ToString(CultureInfo.InvariantCulture);

    private void OnSeedTextChanged(string text)
    {
        if (IsReadOnly)
        {
            return;
        }

        _copyButton.Text = "Copy";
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
        string text = _seedEdit.Text.Trim();
        if (text.Length == 0)
        {
            return;
        }

        LastCopiedSeed = text;
        DisplayServer.ClipboardSet(text);
        _copyButton.Text = "Copied!";
    }
}

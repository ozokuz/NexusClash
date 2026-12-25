using System;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Reasons;

/// <summary>One step of a chain, authored in reason_row.tscn: its sentence, and a button that shows the place.</summary>
public sealed partial class ReasonRow : HBoxContainer
{
    [Export] private Label _text = null!;
    [Export] private UiButton _showButton = null!;

    private Vector3? _place;

    /// <summary>Raised with the place the player wants to see.</summary>
    public event Action<Vector3>? PlacePicked;

    public string Text => _text.Text;
    public UiButton ShowButton => _showButton;

    public void Set(string text, Vector3? place, bool isCause)
    {
        _place = place;
        UiKit.SetText(_text, text);
        _text.ThemeTypeVariation = isCause ? UiStyles.SmallBoldAmberLabel : UiStyles.SmallMutedLabel;
        UiKit.SetActive(_showButton, place != null);
        UiKit.SetActive(this, true);
    }

    /// <summary>Connected to the Show button.</summary>
    public void OnShowPressed()
    {
        if (_place is Vector3 place)
        {
            PlacePicked?.Invoke(place);
        }
    }
}

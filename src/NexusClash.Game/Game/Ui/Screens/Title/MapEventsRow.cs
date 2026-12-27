using System;
using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;
using NexusClash.Ui.MapEvents;

namespace NexusClash.Ui.Screens.Title;

/// <summary>The Map events in Match setup, authored in map_events_row.tscn: how often they come, on a button that opens the <see cref="MapEventsDialog"/>. A Guest can open it too, to read the deck.</summary>
public sealed partial class MapEventsRow : HBoxContainer
{
    [Export] private Button _button = null!;

    private readonly RowHighlight _highlight = new();

    /// <summary>Raised when the player wants to see or change them.</summary>
    public event Action? Opened;

    public Button Button => _button;
    public bool IsHighlighted => _highlight.IsActive;

    public override void _Ready() => UiKit.AddTooltip(_button, MatchSettingsDescriptions.MapEvents);

    public override void _Process(double delta) => _highlight.Process(this, delta);

    public void Display(MapEventSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        bool isChanged = settings.Pace != EventPace.Off && (settings.Prizes != EventPrizes.Normal || settings.IsCallOnly || settings.Peoples != PeoplesChoice.RenownWins || settings.LeftOutKinds != 0);
        _button.Text = $"{MapEventText.PaceName(settings.Pace)}{(isChanged ? ", changed" : string.Empty)}...";
    }

    /// <summary>Briefly tints the row to draw attention to a change made elsewhere.</summary>
    public void Highlight() => _highlight.Start(this);

    /// <summary>Ends any running <see cref="Highlight"/> at once.</summary>
    public void ClearHighlight() => _highlight.Clear(this);

    private void OnPressed() => Opened?.Invoke();
}

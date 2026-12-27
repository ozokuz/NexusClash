using System;
using System.Collections.Generic;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.MapEvents;

/// <summary>One Map event in a list of the deck, in Match setup and in the match, authored in deck_card_row.tscn: its name and the first three lines of its card.</summary>
public sealed partial class DeckCardRow : PanelContainer
{
    private const string ScenePath = "res://Game/Ui/MapEvents/deck_card_row.tscn";

    /// <summary>What is left of a row whose event is over.</summary>
    private static readonly Color _overTint = new(1f, 1f, 1f, 0.45f);

    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private Label _over = null!;
    [Export] private Label _task = null!;
    [Export] private Label _prize = null!;
    [Export] private Label _nobody = null!;

    public Label NameLabel => _name;

    /// <summary>True when it shows an event that was already played.</summary>
    public bool IsOver => _over.Visible;

    /// <summary>Puts a row for each of <paramref name="events"/> in <paramref name="list"/>, in place of what it held, with prizes of <paramref name="prizePerMille"/> thousandths. Those in <paramref name="isOver"/> are marked as played.</summary>
    public static void List(Container list, IEnumerable<MapEventDefinition> events, int prizePerMille, Func<MapEventDefinition, bool> isOver)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(isOver);
        foreach (Node old in list.GetChildren())
        {
            list.RemoveChild(old);
            old.QueueFree();
        }

        foreach (MapEventDefinition each in events)
        {
            DeckCardRow row = UiKit.InstantiateScene<DeckCardRow>(ScenePath);
            list.AddChild(row);
            row.Display(each, prizePerMille, isOver(each));
        }
    }

    private void Display(MapEventDefinition each, int prizePerMille, bool isOver)
    {
        _icon.Texture = each.Icon;
        _name.Text = each.DisplayName;
        _over.Visible = isOver;
        _task.Text = $"{each.FillAsPlayed(each.TaskText, prizePerMille)} {each.NeedsText}".TrimEnd();
        _prize.Text = MapEventText.PrizeOf(each, prizePerMille);
        _nobody.Text = MapEventText.IfNobody(each);
        Modulate = isOver ? _overTint : Colors.White;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>A board that is a list of <see cref="EventRow"/>s. Each kind of contest says what is in them.</summary>
public abstract partial class RowsBoard : ContestBoard
{
    [Export] private PackedScene _rowScene = null!;
    /// <summary>What the rows go in; null for the board itself.</summary>
    [Export] private Container? _list;

    private readonly List<EventRow> _rows = [];

    /// <summary>The rows shown.</summary>
    public IReadOnlyList<EventRow> Rows => [.. _rows.Where(row => row.Visible)];

    public override void Show(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        ArgumentNullException.ThrowIfNull(mapEvent);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(match);
        EventRowText[] rows = [.. RowsOf(mapEvent, rules, match, input)];
        for (int i = 0; i < Math.Max(rows.Length, _rows.Count); i++)
        {
            if (i == _rows.Count)
            {
                EventRow row = _rowScene.Instantiate<EventRow>();
                (_list ?? this).AddChild(row);
                _rows.Add(row);
            }

            UiKit.SetActive(_rows[i], i < rows.Length);
            if (i < rows.Length)
            {
                _rows[i].Show(rows[i]);
            }
        }
    }

    protected abstract IEnumerable<EventRowText> RowsOf(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input);

    /// <summary>A row that names <paramref name="good"/> with its icon.</summary>
    protected static EventRowText OfGood(MatchController match, DefinitionId good, string text = "", string value = "", bool isStrong = false, EventRowButton? button = null)
    {
        ArgumentNullException.ThrowIfNull(match);
        return new(match.Config.Goods.GetDisplayName(good), text, value, match.Config.GetGoodDefinition(good)?.Icon, IsStrong: isStrong, Button: button);
    }

    /// <summary>A row that names <paramref name="side"/> with its colour.</summary>
    protected static EventRowText OfSide(SideId side, string text = "", string value = "", bool isStrong = false, EventRowButton? button = null) =>
        new(SideNames.Of(side), text, value, Side: side, IsStrong: isStrong, Button: button);
}

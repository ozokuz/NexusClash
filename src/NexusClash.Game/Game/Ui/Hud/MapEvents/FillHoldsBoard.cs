using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The board of a <see cref="FillHolds"/>: one <see cref="HoldRow"/> for each hold.</summary>
public sealed partial class FillHoldsBoard : ContestBoard
{
    [Export] private PackedScene _rowScene = null!;

    private readonly List<HoldRow> _rows = [];

    public IReadOnlyList<HoldRow> Rows => _rows;

    public override void Show(MapEventView mapEvent, MapEventRecord rules, MatchController match, HumanPlayerInput? input)
    {
        ArgumentNullException.ThrowIfNull(mapEvent);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(match);
        ValueList<HoldView> holds = mapEvent.Contest is FillHoldsView shown ? shown.Holds : [];
        PayPerCrate? pay = rules.Rewards.OfType<PayPerCrate>().FirstOrDefault();
        for (int i = 0; i < Math.Max(holds.Count, _rows.Count); i++)
        {
            if (i == _rows.Count)
            {
                HoldRow row = _rowScene.Instantiate<HoldRow>();
                AddChild(row);
                _rows.Add(row);
            }

            UiKit.SetActive(_rows[i], i < holds.Count);
            if (i < holds.Count)
            {
                _rows[i].Show(holds[i], pay, match, input);
            }
        }
    }
}

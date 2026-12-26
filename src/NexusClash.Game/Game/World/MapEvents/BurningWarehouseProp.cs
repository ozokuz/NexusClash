using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>The warehouse that burns from the back: the crates that are left in each row in the colour of their Good, and flames over the rows the fire has. In the end only charred walls stand for a while.</summary>
public sealed partial class BurningWarehouseProp : MapEventProp
{
    [Export] private Node3D _house = null!;
    [Export] private Node3D _burnt = null!;
    [Export] private Node3D[] _rows = [];
    [Export] private Node3D[] _fires = [];
    [Export] private StandardMaterial3D _tint = null!;
    [Export] private float _staySeconds = 10f;

    private readonly List<DefinitionId> _tinted = [];
    private EmptyRowsView? _shown;

    public override void Show(MapEventView mapEvent, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (mapEvent.Contest is not EmptyRowsView view)
        {
            return;
        }

        _shown = view;
        int next = NextToBurn();
        for (int i = 0; i < Math.Min(_rows.Length, view.Rows.Count); i++)
        {
            Node3D[] crates = [.. _rows[i].GetChildren().OfType<Node3D>()];
            if (i == _tinted.Count)
            {
                _tinted.Add(view.Rows[i].Good);
                var tint = (StandardMaterial3D)_tint.Duplicate();
                tint.AlbedoColor = match.Config.GetGoodDefinition(view.Rows[i].Good)?.BarColor ?? Colors.White;
                foreach (MeshInstance3D goods in crates.Select(crate => crate.FindChild("Goods", recursive: true, owned: false)).OfType<MeshInstance3D>())
                {
                    goods.MaterialOverride = tint;
                }
            }

            for (int crate = 0; crate < crates.Length; crate++)
            {
                crates[crate].Visible = crate < view.Rows[i].Left;
            }

            _fires[i].Visible = view.Rows[i].IsBurnt || i == next;
        }
    }

    /// <summary>The finest that the fire has left: it burns next.</summary>
    public override EventWork? WorkAt(Vector3 point)
    {
        int row = _shown?.Rows.ToList().FindIndex(each => each.Left > 0) ?? -1;
        return row < 0 ? null : new FetchWork(row, _shown!.Rows[row].Good);
    }

    public override void Leave()
    {
        _shown = null;
        (_house.Visible, _burnt.Visible) = (false, true);
        foreach (Node3D row in _rows)
        {
            row.Visible = false;
        }

        Tween tween = CreateTween();
        tween.TweenInterval(_staySeconds);
        tween.TweenCallback(Callable.From(QueueFree));
    }

    private int NextToBurn() => _shown?.Rows.ToList().FindIndex(row => !row.IsBurnt) ?? -1;
}

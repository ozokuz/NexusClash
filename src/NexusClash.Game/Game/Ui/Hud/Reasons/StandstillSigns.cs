using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Reasons;

/// <summary>The signs over the buildings of the viewer's Team that stand still, behind the panels of the HUD: one for a building, at the same size however far away the camera is.</summary>
public sealed partial class StandstillSigns : Control
{
    [Export] private PackedScene _signScene = null!;

    /// <summary>How far above a building's ground its sign hangs, in metres.</summary>
    [Export] private float _height;

    private readonly List<StandstillSign> _signs = [];
    private MatchController? _match;
    private MatchView? _shown;
    private int _used;

    /// <summary>Raised with the building whose sign was clicked.</summary>
    public event Action<EntityId>? BuildingPicked;

    /// <summary>The signs there are now, also those off the screen, in entity-id order of their buildings.</summary>
    public IReadOnlyList<StandstillSign> Shown => [.. _signs.Take(_used)];

    public void Bind(MatchController? match) => (_match, _shown) = (match, null);

    public override void _Process(double delta)
    {
        Refresh();
        Camera3D? camera = _used > 0 ? GetViewport().GetCamera3D() : null;
        for (int i = 0; camera != null && i < _used; i++)
        {
            Vector3 at = _signs[i].Ground + (Vector3.Up * _height);
            bool isAhead = !camera.IsPositionBehind(at);
            UiKit.SetActive(_signs[i], isAhead);
            if (isAhead)
            {
                _signs[i].Position = (camera.UnprojectPosition(at) - (_signs[i].Size * 0.5f)).Round();
            }
        }
    }

    /// <summary>Takes up the match's newest view.</summary>
    public void Refresh()
    {
        MatchView? view = _match != null && IsInstanceValid(_match) ? _match.LastView : null;
        if (ReferenceEquals(view, _shown))
        {
            return;
        }

        _shown = view;
        _used = 0;
        MatchGoods goods = _match?.Config?.Goods ?? MatchGoods.Shipped;
        foreach (BuildingView building in view?.Buildings ?? [])
        {
            if (StandstillSign.IsFor(building))
            {
                SignAt(_used++).ShowFor(building, building.Position.ToGodot(), goods);
            }
        }

        for (int i = _used; i < _signs.Count; i++)
        {
            UiKit.SetActive(_signs[i], false);
        }
    }

    private StandstillSign SignAt(int index)
    {
        if (index == _signs.Count)
        {
            StandstillSign made = _signScene.Instantiate<StandstillSign>();
            made.Visible = false;
            made.Picked += id => BuildingPicked?.Invoke(id);
            AddChild(made);
            _signs.Add(made);
        }

        return _signs[index];
    }
}

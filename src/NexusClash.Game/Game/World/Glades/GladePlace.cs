using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Glades;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Glades;

namespace NexusClash.World.Glades;

/// <summary>One Glade on the Map, authored in glade_place.tscn: its Cover without the lanes in it, the white stones at its edge, its second sign above it, and what stands in its middle. Everything the viewer doesn't know is missing.</summary>
public sealed partial class GladePlace : Node3D
{
    [Export] private CoverField _cover = null!;
    [Export] private Node3D _stones = null!;
    [Export] private Label3D _label = null!;

    /// <summary>The stones for each danger, the least first.</summary>
    [Export] private PackedScene[] _stoneScenes = [];

    private ValueList<int> _shownGone = [];
    private Node3D? _sign;

    /// <summary>The Glade as it was drawn last.</summary>
    public GladeView? Shown { get; private set; }

    public CoverField Cover => _cover;

    public GladeProp? Prop { get; private set; }

    /// <summary>The sign above it, for who knows it.</summary>
    public Node3D? SignLook => _sign;

    public int StonesShown => _stones.GetChildCount();

    public string LabelText => _label.Visible ? _label.Text : string.Empty;

    public void Begin(GladeView glade, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(glade);
        ArgumentNullException.ThrowIfNull(match);
        Position = glade.Position.ToGodot();
        if (match.Config.FindGladeCover(glade.Cover)?.Look is PackedScene look)
        {
            _cover.Begin(look);
        }

        _cover.Show(glade.Screen(), glade.Gone);
        _shownGone = glade.Gone;
    }

    public void Show(GladeView glade, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(glade);
        ArgumentNullException.ThrowIfNull(match);
        Shown = glade;
        if (!glade.Gone.Equals(_shownGone))
        {
            _shownGone = glade.Gone;
            _cover.Show(glade.Screen(), glade.Gone);
        }

        if (glade.Danger is GladeDanger danger && StonesShown == 0)
        {
            PutStones(glade, danger);
        }

        if (_sign == null && glade.Sign is { } sign && match.Config.FindGladeSign(sign)?.Look is PackedScene rises)
        {
            _sign = rises.Instantiate<Node3D>();
            AddChild(_sign);
            (_sign as WayTurn)?.Show(glade);
        }

        if (_sign != null)
        {
            // It is a hint of what is inside, and one who sees that needs none.
            _sign.Visible = glade.Content == null;
        }

        ShowProp(glade, match);
        string text = GladeText.Label(glade, match.Config);
        _label.Visible = text.Length > 0;
        _label.Text = text;
    }

    private void ShowProp(GladeView glade, MatchController match)
    {
        if (glade.Content is not { HasCentre: true } content)
        {
            Prop?.QueueFree();
            Prop = null;
            return;
        }

        if (Prop == null && match.Config.FindGlade(content.Id)?.Prop is PackedScene scene)
        {
            Prop = scene.Instantiate<GladeProp>();
            AddChild(Prop);
        }

        Prop?.Show(glade, match);
    }

    /// <summary>On all four sides, a little outside the Cover.</summary>
    private void PutStones(GladeView glade, GladeDanger danger)
    {
        int number = Math.Clamp((int)danger, 1, _stoneScenes.Length);
        float away = (glade.Size.X * 0.5f) + 0.4f;
        IEnumerable<Vector3> sides = [Vector3.Back, Vector3.Right, Vector3.Forward, Vector3.Left];
        foreach (Vector3 side in sides)
        {
            Node3D stones = _stoneScenes[number - 1].Instantiate<Node3D>();
            _stones.AddChild(stones);
            stones.Position = side * away;
            stones.Rotation = new Vector3(0f, Mathf.Atan2(side.X, side.Z), 0f);
        }
    }
}

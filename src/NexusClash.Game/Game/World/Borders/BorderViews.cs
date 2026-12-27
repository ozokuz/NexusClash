using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Borders;

/// <summary>
/// The border of every Side on the ground in its colour, which everybody sees through any fog. All of them are strips of one MultiMesh, so they cost one draw call. A line that somebody
/// crossed lately is broader for whoever was warned.
/// </summary>
public sealed partial class BorderViews : MultiMeshInstance3D
{
    [Export] private MatchController? _matchController;

    /// <summary>How long a strip is and how far apart two begin, in metres.</summary>
    [Export] private float _stripLength = 1.4f;
    [Export] private float _stripEvery = 2f;
    [Export] private float _width = 0.22f;
    [Export] private float _crossedWidth = 0.5f;

    /// <summary>How high over the ground it lies.</summary>
    [Export] private float _lift = 0.12f;

    private readonly List<(Transform3D Place, Color Colour)> _strips = [];

    /// <summary>The borders drawn now.</summary>
    public ValueList<BorderView> Shown { get; private set; } = [];

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }

        SidePaletteResource.Default.ColoursChanged += Recolour;
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }

        SidePaletteResource.Default.ColoursChanged -= Recolour;
    }

    private void Recolour()
    {
        Shown = [];
        if (_matchController?.LastView is MatchView view)
        {
            Draw(view);
        }
    }

    private void Draw(MatchView view)
    {
        if (view.Borders.Equals(Shown))
        {
            return;
        }

        Shown = view.Borders;
        _strips.Clear();
        foreach (BorderView border in Shown)
        {
            Color colour = SidePaletteResource.Default.Of(border.Side).Colour;
            foreach (BorderStretch stretch in border.Stretches)
            {
                AddStretch(stretch.From.ToGodot(), stretch.To.ToGodot(), border.IsCrossed ? _crossedWidth : _width, colour);
            }
        }

        Multimesh.InstanceCount = _strips.Count;
        for (int i = 0; i < _strips.Count; i++)
        {
            Multimesh.SetInstanceTransform(i, _strips[i].Place);
            Multimesh.SetInstanceColor(i, _strips[i].Colour);
        }
    }

    private void AddStretch(Vector3 from, Vector3 to, float width, Color colour)
    {
        float length = from.DistanceTo(to);
        for (float at = 0f; at < length; at += _stripEvery)
        {
            if (GroundStrip.Between(from.MoveToward(to, at), from.MoveToward(to, Mathf.Min(length, at + _stripLength)), width, _lift, _matchController?.Map?.Terrain) is Transform3D strip)
            {
                _strips.Add((strip, colour));
            }
        }
    }
}

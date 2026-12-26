using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Links;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Links;

/// <summary>The open trench of a pipe, a piece for each metre of its course.</summary>
public sealed partial class TrenchVisual : Node3D
{
    [Export] private PackedScene _straight = null!;
    [Export] private PackedScene _turn = null!;
    [Export] private PackedScene _end = null!;

    private (System.Numerics.Vector3 From, System.Numerics.Vector3 To)? _laid;

    /// <summary>Lays the pieces from one end of <paramref name="link"/> to the other, and anew when more or less of a rival's trench is seen.</summary>
    public void Lay(LinkView link, MatchController match)
    {
        System.ArgumentNullException.ThrowIfNull(link);
        System.ArgumentNullException.ThrowIfNull(match);
        if (_laid == (link.From, link.To))
        {
            return;
        }

        _laid = (link.From, link.To);
        foreach (Node piece in GetChildren())
        {
            RemoveChild(piece);
            piece.QueueFree();
        }

        List<Vector3> places = CellsOf([.. PipeCourse.Corners(link.From, link.To).Select(corner => corner.ToGodot())]);
        for (int i = 1; i < places.Count - 1; i++)
        {
            Vector3 back = (places[i - 1] - places[i]).Normalized();
            Vector3 on = (places[i + 1] - places[i]).Normalized();
            bool isEnd = i == 1 || i == places.Count - 2;
            bool isTurn = Mathf.Abs(back.Dot(on)) < 0.5f;
            Node3D piece = (isTurn ? _turn : isEnd ? _end : _straight).Instantiate<Node3D>();
            AddChild(piece);
            piece.Position = match.OnGround(places[i]);
            // A turn opens to +X and +Z, an end and a straight piece to +Z.
            Vector3 open = isTurn ? (back.Rotated(Vector3.Up, Mathf.Pi / 2f).Dot(on) > 0.5f ? on : back) : i == 1 ? on : back;
            piece.Rotation = new Vector3(0f, Mathf.Atan2(open.X, open.Z) - (isTurn ? Mathf.Pi / 2f : 0f), 0f);
        }
    }

    /// <summary>The middles of the pieces along <paramref name="corners"/>, a metre apart, the corners among them.</summary>
    private static List<Vector3> CellsOf(Vector3[] corners)
    {
        List<Vector3> cells = [corners[0]];
        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 way = (corners[i] - corners[i - 1]) with { Y = 0f };
            int steps = Mathf.Max(1, Mathf.RoundToInt(way.Length()));
            for (int step = 1; step <= steps; step++)
            {
                cells.Add(corners[i - 1] + (way * step / steps));
            }
        }

        return cells;
    }
}

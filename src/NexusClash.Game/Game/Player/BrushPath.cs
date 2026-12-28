using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Orders;

namespace NexusClash.Player;

/// <summary>
/// Where the brush went since the button was pressed, as the few corners an Order can name. A straight way adds none, so a stroke across the whole Map is as small as a short one,
/// and what was painted once stays so.
/// </summary>
public sealed class BrushPath(Vector3 start)
{
    /// <summary>How far the brush may have been off the line it is taken for, in steps: a quarter of a metre, less than what a hand on a mouse is.</summary>
    private const float Slack = ClearStroke.StepsPerMetre / 4f;

    private readonly List<ClearStroke.Corner> _corners = [ClearStroke.Corner.At(start)];
    private readonly List<ClearStroke.Corner> _since = [];
    private ClearStroke.Corner _tip = ClearStroke.Corner.At(start);

    /// <summary>True once it has as many corners as an Order may name. It goes no further then.</summary>
    public bool IsFull => _corners.Count == ClearStroke.MostCorners;

    public void MoveTo(Vector3 place)
    {
        var next = ClearStroke.Corner.At(place);
        if (next == _tip || IsFull)
        {
            return;
        }

        if (_since.Exists(passed => !IsOn(passed, _corners[^1], next)))
        {
            _corners.Add(_tip);
            _since.Clear();
            if (IsFull)
            {
                return;
            }
        }

        _tip = next;
        _since.Add(next);
    }

    /// <summary>What a brush of <paramref name="radius"/> metres painted on this way.</summary>
    public ClearStroke With(float radius) =>
        new((int)System.MathF.Round(radius * ClearStroke.StepsPerMetre), [.. _tip == _corners[^1] ? _corners : _corners.Append(_tip)]);

    private static bool IsOn(ClearStroke.Corner passed, ClearStroke.Corner from, ClearStroke.Corner to)
    {
        Vector2 start = new(from.X, from.Z);
        Vector2 way = new Vector2(to.X, to.Z) - start;
        Vector2 at = new Vector2(passed.X, passed.Z) - start;
        float share = way == Vector2.Zero ? 0f : System.Math.Clamp(Vector2.Dot(at, way) / way.LengthSquared(), 0f, 1f);
        return (at - (way * share)).LengthSquared() <= Slack * Slack;
    }
}

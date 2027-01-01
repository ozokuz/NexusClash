using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>Where people were driven out of a Shelter into a Storm, which everybody sees for a while: a ring round the place, whether the viewer has ever been there or not. And where the next Storm is worse.</summary>
public sealed partial class MinimapView
{
    /// <summary>How long a ping shows, in seconds.</summary>
    public const float PingSeconds = 12f;

    private const float PingRadius = 11f;

    private const float PingArrow = 20f;

    private const float ComingHalf = 4f;

    private static readonly MapHalves[] _halves = [MapHalves.North, MapHalves.South, MapHalves.East, MapHalves.West];

    private Vector3 _pingAt;
    private Vector3? _pingHeading;
    private ulong _pingUntil;

    /// <summary>Where the ping is now; null for none.</summary>
    public Vector3? PingAt => Time.GetTicksMsec() < _pingUntil ? _pingAt : null;

    /// <summary>Rings <paramref name="at"/> for <see cref="PingSeconds"/>, with an arrow for something that goes <paramref name="heading"/>.</summary>
    public void Ping(Vector3 at, Vector3? heading = null)
    {
        (_pingAt, _pingHeading) = (at, heading);
        _pingUntil = Time.GetTicksMsec() + (ulong)(PingSeconds * 1000f);
        QueueRedraw();
    }

    /// <summary>A shade over each half of the Map in which the next Storm is stronger than elsewhere.</summary>
    private void DrawWorseHalves(Vector2 size, MatchView view)
    {
        foreach (MapHalves half in view.Weather is { WorseHalves: not MapHalves.None } weather ? _halves.Where(half => weather.WorseHalves.HasFlag(half)) : [])
        {
            Rect2 part = MinimapHalves.PartOf(half, UpHeadingDegrees);
            Vector2 from = NormToLocal(part.Position, size);
            DrawRect(new Rect2(from, NormToLocal(part.End, size) - from).Abs(), MapColor("worse_storm"));
        }
    }

    /// <summary>A square where each Deposit will come down that everybody was told of.</summary>
    private void DrawComing(Vector2 size, MatchView view)
    {
        foreach (ComingDepositView coming in view.ComingDeposits)
        {
            Vector2 place = NormToLocal(WorldToNormalizedMapPoint(coming.Place.ToGodot()), size);
            DrawRect(new Rect2(place - new Vector2(ComingHalf, ComingHalf), new Vector2(ComingHalf, ComingHalf) * 2f), MapColor("closed_hq"), filled: false, width: 2f);
        }
    }

    private void DrawPing(Vector2 size)
    {
        if (PingAt is Vector3 at)
        {
            Vector2 place = NormToLocal(WorldToNormalizedMapPoint(at), size);
            DrawArc(place, PingRadius, 0f, Mathf.Tau, 24, MapColor("closed_hq"), 3f, true);
            if (_pingHeading is Vector3 heading)
            {
                DrawHeading(place, (NormToLocal(WorldToNormalizedMapPoint(at + heading), size) - place).Normalized());
                return;
            }

            DrawLine(place - new Vector2(4f, 4f), place + new Vector2(4f, 4f), MapColor("closed_hq"), 2.5f, true);
            DrawLine(place - new Vector2(4f, -4f), place + new Vector2(4f, -4f), MapColor("closed_hq"), 2.5f, true);
        }
    }

    private void DrawHeading(Vector2 place, Vector2 way)
    {
        Vector2 tip = place + (way * PingArrow);
        Vector2 across = way.Orthogonal() * 5f;
        DrawLine(place, tip, MapColor("closed_hq"), 3f, true);
        DrawLine(tip, tip - (way * 7f) + across, MapColor("closed_hq"), 3f, true);
        DrawLine(tip, tip - (way * 7f) - across, MapColor("closed_hq"), 3f, true);
    }
}

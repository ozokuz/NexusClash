using Godot;
using NexusClash.App;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>Where people were driven out of a Shelter into a Storm, which everybody sees for a while: a ring round the place, whether the viewer has ever been there or not.</summary>
public sealed partial class MinimapView
{
    /// <summary>How long a ping shows, in seconds.</summary>
    public const float PingSeconds = 12f;

    private const float PingRadius = 11f;

    private Vector3 _pingAt;
    private ulong _pingUntil;

    /// <summary>Where the ping is now; null for none.</summary>
    public Vector3? PingAt => Time.GetTicksMsec() < _pingUntil ? _pingAt : null;

    /// <summary>Rings <paramref name="at"/> for <see cref="PingSeconds"/>.</summary>
    public void Ping(Vector3 at)
    {
        _pingAt = at;
        _pingUntil = Time.GetTicksMsec() + (ulong)(PingSeconds * 1000f);
        QueueRedraw();
    }

    private void DrawPing(Vector2 size)
    {
        if (PingAt is Vector3 at)
        {
            Vector2 place = NormToLocal(WorldToNormalizedMapPoint(at), size);
            DrawArc(place, PingRadius, 0f, Mathf.Tau, 24, MapColor("closed_hq"), 3f, true);
            DrawLine(place - new Vector2(4f, 4f), place + new Vector2(4f, 4f), MapColor("closed_hq"), 2.5f, true);
            DrawLine(place - new Vector2(4f, -4f), place + new Vector2(4f, -4f), MapColor("closed_hq"), 2.5f, true);
        }
    }
}

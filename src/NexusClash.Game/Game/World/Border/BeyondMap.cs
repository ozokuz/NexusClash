using Godot;

namespace NexusClash.World.Border;

/// <summary>How what lies beyond the edge of the Map fades, so that nobody takes it for ground to build on or for something to gather (beyond_map.gdshaderinc).</summary>
internal static class BeyondMap
{
    /// <summary>How far out nothing fades any more, in metres.</summary>
    private const float Reach = 11f;

    /// <summary>How far it has faded right behind the edge already, and within how many metres.</summary>
    private const float AtEdge = 0.12f;
    private const float EdgeWidth = 0.6f;

    /// <summary>How far something has faded that is <paramref name="distance"/> metres from the Map: 0 on the Map, 1 for all the way.</summary>
    public static float FadeAt(float distance) => Mathf.Max(Mathf.SmoothStep(0f, Reach, distance), Mathf.SmoothStep(0f, EdgeWidth, distance) * AtEdge);
}

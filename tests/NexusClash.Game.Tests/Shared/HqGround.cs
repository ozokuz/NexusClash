using Godot;
using NexusClash.Match;

namespace NexusClash.Tests.Shared;

/// <summary>Places beside the player's HQ that lie on the Map, whichever corner that is in.</summary>
internal static class HqGround
{
    /// <summary><paramref name="x"/> and <paramref name="z"/> metres from the middle of the HQ of <paramref name="match"/>, into the Map.</summary>
    public static Vector3 BesideHq(this MatchController match, float x, float z = 0f)
    {
        Vector3 hq = match.PlayerHq!.GlobalPosition;
        return hq + new Vector3(hq.X < 0f ? x : -x, 0f, hq.Z < 0f ? z : -z);
    }
}

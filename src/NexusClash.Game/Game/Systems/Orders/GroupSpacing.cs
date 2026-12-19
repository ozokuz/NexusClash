using Godot;
using NexusClash.Match;

namespace NexusClash.Systems.Orders;

/// <summary>How far apart the Robots of one group Order are sent, shared by every Order path.</summary>
public static class GroupSpacing
{
    /// <summary>The closest any two Robots of a group Order are sent to each other, in meters.</summary>
    public const float Minimum = 1.2f;

    /// <summary>The match's GroupDestinationSpacing, or the default rules' without a match.</summary>
    public static float Configured(MatchController? match) =>
        match?.Config != null ? match.Config.GroupDestinationSpacing : MatchConfigSnapshot.GetDefault().GroupDestinationSpacing;

    /// <summary>The spacing a group Order uses: <paramref name="requested"/> when positive, otherwise <see cref="Configured"/>, never under <see cref="Minimum"/>.</summary>
    public static float Resolve(float requested, MatchController? match) =>
        Mathf.Max(requested > 0f ? requested : Configured(match), Minimum);
}

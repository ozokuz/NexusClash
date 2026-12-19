using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>
/// The Start heading: the direction a side's camera faces when a match starts, from its own HQ
/// toward the centre of the Map's bounding rectangle (the world origin). Headings are compass
/// degrees in the camera's convention: 0° looks along +Z, 90° along +X.
/// </summary>
public static class StartHeading
{
    /// <summary>The heading used when there is no HQ to look from, or it stands on the Map centre.</summary>
    public const float Fallback = 45f;

    /// <summary>The heading of a Spectator, who controls no Side: the camera faces north (−Z) and the Minimap is not turned.</summary>
    public const float North = 180f;

    /// <summary>The Start heading for <paramref name="side"/> on <paramref name="map"/>.</summary>
    public static float For(GeneratedMap map, SideId side) => FromHq(map.GetHqPosition(side).ToGodot());

    /// <summary>
    /// The Start heading of <paramref name="match"/>'s local side, from its Map or else its HQ;
    /// <see cref="North"/> while spectating.
    /// </summary>
    public static float ForLocalSide(MatchController match)
    {
        if (match.IsSpectating)
        {
            return North;
        }

        if (match.Map != null)
        {
            return For(match.Map, match.LocalSide);
        }

        Building? hq = match.LocalHq;
        if (hq != null && GodotObject.IsInstanceValid(hq))
        {
            return FromHq(hq.IsInsideTree() ? hq.GlobalPosition : hq.Position);
        }

        return Fallback;
    }

    /// <summary>The heading that looks from <paramref name="hqPosition"/> toward the Map centre.</summary>
    public static float FromHq(Vector3 hqPosition)
    {
        float dx = -hqPosition.X;
        float dz = -hqPosition.Z;
        if (dx * dx + dz * dz < 0.0001f)
        {
            return Fallback;
        }

        return Mathf.PosMod(Mathf.RadToDeg(Mathf.Atan2(dx, dz)), 360f);
    }
}

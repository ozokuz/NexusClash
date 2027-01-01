using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Buildings;

/// <summary>Whether a building that stands only on a kind of ground in its world (<see cref="BuildingGroundRecord"/>) has it under itself. The match and a viewer ask alike, each with the Deposits it knows.</summary>
internal static class KeptGround
{
    /// <summary>The kind of cover that <paramref name="building"/> needs the ground to have in <paramref name="world"/>; null when it stands anywhere.</summary>
    public static DefinitionId? NeededBy(DefinitionId building, EnvironmentRecord world)
    {
        foreach (BuildingGroundRecord ground in world.Grounds)
        {
            if (ground.Building == building)
            {
                return ground.Kind;
            }
        }

        return null;
    }

    /// <summary>True when the middle of a building at <paramref name="position"/> lies within what one of <paramref name="deposits"/> covers with <paramref name="kind"/> all round itself.</summary>
    public static bool IsOn(DefinitionId kind, Vector3 position, IEnumerable<(ValueList<CoverRecord> Covers, Vector3 Position, Vector2 Footprint)> deposits)
    {
        foreach ((ValueList<CoverRecord> covers, Vector3 center, Vector2 footprint) in deposits)
        {
            foreach (CoverRecord cover in covers)
            {
                float besideX = SimMath.Max(0f, SimMath.Abs(position.X - center.X) - (footprint.X * 0.5f));
                float besideZ = SimMath.Max(0f, SimMath.Abs(position.Z - center.Z) - (footprint.Y * 0.5f));
                if (cover.Kind == kind && cover.Shape == CoverShape.Around && cover.Share >= CoverMap.Full && (besideX * besideX) + (besideZ * besideZ) <= cover.Reach * cover.Reach)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>How far from a building something may lie that gives it this ground, in metres.</summary>
    public static float ReachOf(DefinitionId kind, EnvironmentRecord world)
    {
        float most = 0f;
        foreach (FillRecord fill in world.Fills)
        {
            foreach (CoverRecord cover in fill.Covers)
            {
                most = cover.Kind == kind ? SimMath.Max(most, cover.Reach + fill.Footprint.X) : most;
            }
        }

        return most;
    }
}

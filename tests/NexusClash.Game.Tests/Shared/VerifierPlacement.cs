using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Construction;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Port of Unity's Editor/VerifierPlacement.cs.
/// Places a building for a test at a preferred spot, or the nearest valid spot around it.
/// </summary>
internal static class VerifierPlacement
{
    public static Building PlaceNear(
        MatchController match,
        SideId side,
        DefinitionId type,
        Vector3 preferred,
        string what,
        float maxRadius = 6f)
    {
        PlacementValidationResult first = default;
        for (float radius = 0f; radius <= maxRadius + 0.01f; radius += 1.5f)
        {
            int steps = radius <= 0f ? 1 : 12;
            for (int step = 0; step < steps; step++)
            {
                float angle = step * Mathf.Pi * 2f / steps;
                Vector3 pos = preferred + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (match.TryPlaceBuilding(side, type, pos, out Building? building, out PlacementValidationResult validation))
                {
                    return building;
                }

                if (radius <= 0f)
                {
                    first = validation;
                }
            }
        }

        throw new InvalidOperationException(
            $"[VerifierPlacement] Could not place {what} ({side} {type}) within {maxRadius} m of {preferred}: {first.Reason} ({first.Message}) at the preferred spot.");
    }
}

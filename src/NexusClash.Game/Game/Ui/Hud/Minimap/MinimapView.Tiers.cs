using Godot;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>Where an HQ is closed while it grows to its next Tier, which everybody sees: a ring round the place, whether the viewer has ever been there or not.</summary>
public sealed partial class MinimapView
{
    private const float ClosedHqRadius = 9f;

    private void DrawClosedHqs(Vector2 size, MatchView view)
    {
        foreach (SideView side in view.Sides)
        {
            if (side.Tier?.ClosedAt is System.Numerics.Vector3 at)
            {
                DrawArc(NormToLocal(WorldToNormalizedMapPoint(at.ToGodot()), size), ClosedHqRadius, 0f, Mathf.Tau, 24, MapColor("closed_hq"), 2.5f, true);
            }
        }
    }
}

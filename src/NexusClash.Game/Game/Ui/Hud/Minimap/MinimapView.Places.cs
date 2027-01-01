using Godot;
using NexusClash.Simulation.Views;
using NexusClash.World;
using NexusClash.World.Places;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>The special places the viewer has seen, each as a ring round its Deposits, as long as something of it stands.</summary>
public sealed partial class MinimapView
{
    private const float PlaceRadius = 6.5f;

    private void DrawSpecialPlaces(Vector2 size, MatchView view)
    {
        if (_match?.Config is not { } config || config.PlayedPlaces.Length == 0)
        {
            return;
        }

        foreach ((_, System.Numerics.Vector3 middle) in PlaceMarks.Of(view, config))
        {
            DrawArc(NormToLocal(WorldToNormalizedMapPoint(middle.ToGodot()), size), PlaceRadius, 0f, Mathf.Tau, 20, MapColor("special_place"), 1.5f, true);
        }
    }
}

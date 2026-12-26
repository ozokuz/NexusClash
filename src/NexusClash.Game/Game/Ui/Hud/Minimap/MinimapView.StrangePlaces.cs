using Godot;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>The strange places the viewer knows of, as small diamonds, until somebody has been there as far as they know.</summary>
public sealed partial class MinimapView
{
    private const float StrangePlaceRadius = 4f;

    private void DrawStrangePlaces(Vector2 size, MatchView view)
    {
        foreach (StrangePlaceView place in view.StrangePlaces)
        {
            if (!place.IsTaken)
            {
                Vector2 at = NormToLocal(WorldToNormalizedMapPoint(place.Position.ToGodot()), size);
                DrawColoredPolygon([at + (Vector2.Up * StrangePlaceRadius), at + (Vector2.Right * StrangePlaceRadius), at + (Vector2.Down * StrangePlaceRadius), at + (Vector2.Left * StrangePlaceRadius)], MapColor("strange_place"));
            }
        }
    }
}

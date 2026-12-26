using Godot;
using NexusClash.Data;
using NexusClash.Heroes.Visuals;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>Where the viewer's Hero smells that an enemy was brought the most Goods (<see cref="ScentMarkers"/>): a ring in the colour of the Good round the place.</summary>
public sealed partial class MinimapView
{
    private const float ScentRadius = 7.5f;

    private void DrawScents(Vector2 size, MatchView view)
    {
        foreach (ScentView scent in ScentMarkers.ScentsIn(view))
        {
            Vector2 at = NormToLocal(WorldToNormalizedMapPoint(scent.Position.ToGodot()), size);
            Color colour = GoodCatalog.GetMapColor(scent.Good);
            DrawArc(at, ScentRadius, 0f, Mathf.Tau, 24, colour, 2f, true);
            UiDot.Draw(this, at, 2f, colour);
        }
    }
}

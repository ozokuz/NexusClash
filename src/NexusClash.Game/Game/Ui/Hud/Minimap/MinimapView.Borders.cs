using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>The border of every Side in its colour, which everybody knows.</summary>
public sealed partial class MinimapView
{
    private void DrawBorders(Vector2 size, MatchView view)
    {
        foreach (BorderView border in view.Borders)
        {
            Color colour = SidePaletteResource.Default.Of(border.Side).Colour;
            foreach (BorderStretch stretch in border.Stretches)
            {
                DrawLine(NormToLocal(WorldToNormalizedMapPoint(stretch.From.ToGodot()), size), NormToLocal(WorldToNormalizedMapPoint(stretch.To.ToGodot()), size), colour, border.IsCrossed ? 3.5f : 2f, true);
            }
        }
    }
}

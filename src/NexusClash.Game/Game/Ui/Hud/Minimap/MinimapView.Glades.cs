using Godot;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>The Glades, which everybody knows from the start: a ring in the colour of their Cover, broken once a way in is known, with a dot for each white stone, and a bright ring round the one that is called.</summary>
public sealed partial class MinimapView
{
    private const float LeastGladeRadius = 4f;

    private static readonly Color _starColor = new(1f, 0.85f, 0.35f);

    private void DrawGlades(Vector2 size, MatchView view)
    {
        if (view.Glades is not GladesView glades || _match == null)
        {
            return;
        }

        foreach (GladeView glade in glades.All)
        {
            Vector2 place = NormToLocal(WorldToNormalizedMapPoint(glade.Position.ToGodot()), size);
            Vector2 edge = NormToLocal(WorldToNormalizedMapPoint(glade.Position.ToGodot() + new Vector3(glade.Size.X * 0.5f, 0f, 0f)), size);
            float radius = Mathf.Max(LeastGladeRadius, place.DistanceTo(edge));
            Color cover = _match.Config.FindGladeCover(glade.Cover)?.MapColor ?? Colors.DarkGreen;
            float to = glade.IsOpen ? Mathf.Tau * 0.85f : Mathf.Tau;
            DrawArc(place, radius, 0f, to, 20, cover.Lightened(0.35f), 2.5f, true);
            for (int i = 0; i < (int)(glade.Danger ?? 0); i++)
            {
                DrawCircle(place + new Vector2((i - (((int)glade.Danger! - 1) * 0.5f)) * 3f, 0f), 1.2f, Colors.White);
            }

            if (glade.Call != null && glade.Content is not { IsOver: true })
            {
                DrawArc(place, radius + 3f, 0f, Mathf.Tau, 24, MapColor("event"), 2f, true);
            }
        }

        foreach (GiantView giant in glades.Giants)
        {
            // Asleep it only looks there: the line is thin until it is up.
            Vector2 at = NormToLocal(WorldToNormalizedMapPoint(giant.Position.ToGodot()), size);
            Vector2 end = NormToLocal(WorldToNormalizedMapPoint(giant.End.ToGodot()), size);
            DrawDashedLine(at, end, _starColor, giant.Seconds == null ? 1f : 2.5f, 5f);
            DrawCircle(at, giant.Seconds == null ? 2.5f : 4.5f, _starColor);
        }

        foreach (StarView star in glades.Stars)
        {
            DrawCircle(NormToLocal(WorldToNormalizedMapPoint(star.Position.ToGodot()), size), 4f, _starColor);
        }
    }
}

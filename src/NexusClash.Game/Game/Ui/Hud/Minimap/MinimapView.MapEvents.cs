using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.World;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>The grounds of the Map events, which everybody sees whether they have ever been there or not: small squares, and a diamond on those of the event that is coming or open.</summary>
public sealed partial class MinimapView
{
    private const float EventMarkSize = 7f;
    private const int NumberSize = 12;

    private void DrawMapEvents(Vector2 size, MatchView view)
    {
        if (view.Events is not MapEventsView events)
        {
            return;
        }

        bool isRoute = events.Current != null && MatchConfig.FindMapEvent(events.Current.Event) is { IsRoute: true };
        if (isRoute)
        {
            DrawPolyline([.. events.Current!.Grounds.Select(ground => NormToLocal(WorldToNormalizedMapPoint(events.Grounds[ground].Position.ToGodot()), size))], new Color(MapColor("event"), 0.6f), 1.5f, true);
        }

        for (int i = 0; i < events.Grounds.Count; i++)
        {
            Vector2 place = NormToLocal(WorldToNormalizedMapPoint(events.Grounds[i].Position.ToGodot()), size);
            if (events.Current is not MapEventView current || !current.Grounds.Contains(i))
            {
                DrawRect(new Rect2(place - new Vector2(2.5f, 2.5f), new Vector2(5f, 5f)), MapColor("event_ground"), filled: false, width: 1f);
                continue;
            }

            Vector2[] diamond = [.. new[] { Vector2.Up, Vector2.Right, Vector2.Down, Vector2.Left }.Select(corner => place + (corner * EventMarkSize))];
            if (current.IsOpen)
            {
                DrawColoredPolygon(diamond, MapColor("event"));
            }

            DrawPolyline([.. diamond, diamond[0]], MapColor("event"), 2f, true);
            if (isRoute)
            {
                Font font = GetThemeDefaultFont();
                Vector2 at = place + new Vector2(place.X > size.X - (3f * EventMarkSize) ? -2f * EventMarkSize : EventMarkSize, EventMarkSize * 0.5f);
                string number = $"{current.NumberOf(i) + 1}";
                DrawStringOutline(font, at, number, HorizontalAlignment.Left, -1f, NumberSize, 4, UiTheme.Palette("outline"));
                DrawString(font, at, number, HorizontalAlignment.Left, -1f, NumberSize, MapColor("event"));
            }
        }
    }
}

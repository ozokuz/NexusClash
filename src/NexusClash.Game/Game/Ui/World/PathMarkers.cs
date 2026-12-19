using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;

namespace NexusClash.Ui.World;

/// <summary>
/// Path markers (local UI, never an Order): for the player's own selected Robots, the line of the
/// current Order's remaining navigation path, straight segments chaining the queued Orders, and a
/// marker per Order point colored by kind. Each order the player gives also leaves a short-lived
/// ping where it was issued, shown even once nothing is selected. Spectators see none.
/// </summary>
public sealed partial class PathMarkers : Node3D
{
    public const string ScenePath = "res://Game/Ui/World/path_markers.tscn";

    [Export] private HumanPlayerInput? playerInput;
    [Export] private MatchController? matchController;
    [Export] private MeshInstance3D lines = null!;
    [Export] private Color moveColor = new(0.36f, 0.85f, 0.45f);
    [Export] private Color attackMoveColor = new(0.95f, 0.6f, 0.2f);
    [Export] private Color attackColor = new(0.92f, 0.28f, 0.26f);
    [Export] private Color workColor = new(0.95f, 0.85f, 0.3f);
    [Export] private Color rearmColor = new(0.35f, 0.65f, 0.95f);
    [Export] private float queuedLineAlpha = 0.6f;
    [Export] private float heightOffset = 0.15f;
    [Export] private float markerSize = 0.35f;
    [Export] private float pingSize = 0.8f;
    [Export] private float pingSeconds = 0.8f;

    private readonly List<PathMarkerRoute> routes = new();
    private readonly List<(PathMarker Marker, float Remaining)> pings = new();
    private ImmediateMesh? mesh;

    /// <summary>What each selected Robot shows, as of the last <see cref="Refresh"/>.</summary>
    public IReadOnlyList<PathMarkerRoute> Routes => routes;

    /// <summary>The order pings still showing.</summary>
    public IReadOnlyList<PathMarker> Pings
    {
        get
        {
            List<PathMarker> showing = new(pings.Count);
            foreach ((PathMarker marker, float _) in pings)
            {
                showing.Add(marker);
            }

            return showing;
        }
    }

    /// <summary>Instantiates the authored path_markers.tscn.</summary>
    public static PathMarkers Instantiate() => ResourceCache.Load<PackedScene>(ScenePath).Instantiate<PathMarkers>();

    /// <summary>Follows <paramref name="input"/>'s selection and order pings in <paramref name="match"/>.</summary>
    public void Bind(HumanPlayerInput input, MatchController match)
    {
        Unbind();
        playerInput = input;
        matchController = match;
        if (IsInsideTree())
        {
            playerInput.OrderPinged += OnOrderPinged;
        }
    }

    public override void _EnterTree()
    {
        if (playerInput != null)
        {
            playerInput.OrderPinged += OnOrderPinged;
        }
    }

    public override void _ExitTree() => Unbind();

    public override void _Ready()
    {
        mesh = new ImmediateMesh();
        lines.Mesh = mesh;
    }

    public override void _Process(double delta)
    {
        AdvancePings((float)delta);
        Refresh();
        Draw();
    }

    /// <summary>Rebuilds <see cref="Routes"/> from the player's current selection.</summary>
    public void Refresh()
    {
        routes.Clear();
        if (playerInput == null || matchController == null || matchController.IsSpectating)
        {
            return;
        }

        SideId side = matchController.LocalSide;
        foreach (Robot robot in playerInput.Selection.SelectedRobots)
        {
            if (!GodotObject.IsInstanceValid(robot) || !robot.IsAlive || robot.Side != side)
            {
                continue;
            }

            var route = PathMarkerRoute.For(robot);
            if (!route.IsEmpty)
            {
                routes.Add(route);
            }
        }
    }

    /// <summary>Ages the order pings by <paramref name="seconds"/>, dropping those that ran out.</summary>
    public void AdvancePings(float seconds)
    {
        for (int i = pings.Count - 1; i >= 0; i--)
        {
            float remaining = pings[i].Remaining - seconds;
            if (remaining <= 0f)
            {
                pings.RemoveAt(i);
            }
            else
            {
                pings[i] = (pings[i].Marker, remaining);
            }
        }
    }

    public Color ColorOf(PathMarkerKind kind) => kind switch
    {
        PathMarkerKind.AttackMove => attackMoveColor,
        PathMarkerKind.Attack => attackColor,
        PathMarkerKind.Work => workColor,
        PathMarkerKind.Rearm => rearmColor,
        _ => moveColor,
    };

    private void OnOrderPinged(MatchOrderKind kind, Vector3 point)
    {
        if (matchController != null && matchController.IsSpectating)
        {
            return;
        }

        pings.Add((new PathMarker(point, PathMarkerKinds.ForOrder(kind)), pingSeconds));
    }

    private void Unbind()
    {
        if (playerInput != null)
        {
            playerInput.OrderPinged -= OnOrderPinged;
        }
    }

    private void Draw()
    {
        if (mesh == null)
        {
            return;
        }

        mesh.ClearSurfaces();
        if (routes.Count == 0 && pings.Count == 0)
        {
            return;
        }

        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        foreach (PathMarkerRoute route in routes)
        {
            Color lineColor = route.Markers.Count > 0 ? ColorOf(route.Markers[0].Kind) : moveColor;
            AddPolyline(route.CurrentPath, lineColor);
            AddPolyline(route.QueuedChain, new Color(moveColor, queuedLineAlpha));
            foreach (PathMarker marker in route.Markers)
            {
                AddDiamond(marker.Position, markerSize, ColorOf(marker.Kind));
            }
        }

        foreach ((PathMarker marker, float remaining) in pings)
        {
            float age = pingSeconds > 0f ? 1f - (remaining / pingSeconds) : 1f;
            Color color = ColorOf(marker.Kind);
            AddDiamond(marker.Position, pingSize * (0.5f + age), new Color(color, 1f - age));
        }

        mesh.SurfaceEnd();
    }

    private void AddPolyline(IReadOnlyList<Vector3> points, Color color)
    {
        for (int i = 1; i < points.Count; i++)
        {
            AddSegment(points[i - 1], points[i], color);
        }
    }

    private void AddDiamond(Vector3 center, float size, Color color)
    {
        Vector3 north = center + new Vector3(0f, 0f, -size);
        Vector3 east = center + new Vector3(size, 0f, 0f);
        Vector3 south = center + new Vector3(0f, 0f, size);
        Vector3 west = center + new Vector3(-size, 0f, 0f);
        AddSegment(north, east, color);
        AddSegment(east, south, color);
        AddSegment(south, west, color);
        AddSegment(west, north, color);
    }

    private void AddSegment(Vector3 from, Vector3 to, Color color)
    {
        Vector3 lift = new(0f, heightOffset, 0f);
        mesh!.SurfaceSetColor(color);
        mesh.SurfaceAddVertex(from + lift);
        mesh.SurfaceSetColor(color);
        mesh.SurfaceAddVertex(to + lift);
    }
}

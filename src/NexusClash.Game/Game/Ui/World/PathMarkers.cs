using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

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

    [Export] private HumanPlayerInput? _playerInput;
    [Export] private MatchController? _matchController;
    [Export] private MeshInstance3D _lines = null!;
    [Export] private Color _moveColor = new(0.36f, 0.85f, 0.45f);
    [Export] private Color _attackMoveColor = new(0.95f, 0.6f, 0.2f);
    [Export] private Color _attackColor = new(0.92f, 0.28f, 0.26f);
    [Export] private Color _workColor = new(0.95f, 0.85f, 0.3f);
    [Export] private Color _rearmColor = new(0.35f, 0.65f, 0.95f);
    [Export] private float _queuedLineAlpha = 0.6f;
    [Export] private float _heightOffset = 0.15f;
    [Export] private float _markerSize = 0.35f;
    [Export] private float _pingSize = 0.8f;
    [Export] private float _pingSeconds = 0.8f;

    private readonly List<PathMarkerRoute> _routes = new();
    private readonly List<(PathMarker Marker, float Remaining)> _pings = new();
    private ImmediateMesh? _mesh;

    /// <summary>What each selected Robot shows, as of the last <see cref="Refresh"/>.</summary>
    public IReadOnlyList<PathMarkerRoute> Routes => _routes;

    /// <summary>The order pings still showing.</summary>
    public IReadOnlyList<PathMarker> Pings
    {
        get
        {
            List<PathMarker> showing = new(_pings.Count);
            foreach ((PathMarker marker, float _) in _pings)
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
        _playerInput = input;
        _matchController = match;
        if (IsInsideTree())
        {
            _playerInput.OrderPinged += OnOrderPinged;
        }
    }

    public override void _EnterTree()
    {
        if (_playerInput != null)
        {
            _playerInput.OrderPinged += OnOrderPinged;
        }
    }

    public override void _ExitTree() => Unbind();

    public override void _Ready()
    {
        _mesh = new ImmediateMesh();
        _lines.Mesh = _mesh;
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
        _routes.Clear();
        if (_playerInput == null || _matchController == null || _matchController.IsSpectating)
        {
            return;
        }

        SideId side = _matchController.LocalSide;
        MatchView? view = _matchController.LastView;
        foreach (Robot robot in _playerInput.Selection.SelectedRobots)
        {
            if (!GodotObject.IsInstanceValid(robot) || !robot.IsAlive || robot.Side != side)
            {
                continue;
            }

            // The match view holds routes for the viewer's own Robots only; a LAN Guest has no view
            // yet (#24) and draws what the Host replicated.
            PathMarkerRoute route;
            if (view == null || robot.IsNetworkProxy)
            {
                route = PathMarkerRoute.For(robot);
            }
            else if (view.TryGetRobot(new EntityId(robot.NetId), out RobotView robotView) && robotView.Detail?.Route is RouteView orders)
            {
                route = PathMarkerRoute.FromView(robot, orders);
            }
            else
            {
                continue;
            }

            if (!route.IsEmpty)
            {
                _routes.Add(route);
            }
        }
    }

    /// <summary>Ages the order pings by <paramref name="seconds"/>, dropping those that ran out.</summary>
    public void AdvancePings(float seconds)
    {
        for (int i = _pings.Count - 1; i >= 0; i--)
        {
            float remaining = _pings[i].Remaining - seconds;
            if (remaining <= 0f)
            {
                _pings.RemoveAt(i);
            }
            else
            {
                _pings[i] = (_pings[i].Marker, remaining);
            }
        }
    }

    public Color ColorOf(PathMarkerKind kind) => kind switch
    {
        PathMarkerKind.AttackMove => _attackMoveColor,
        PathMarkerKind.Attack => _attackColor,
        PathMarkerKind.Work => _workColor,
        PathMarkerKind.Rearm => _rearmColor,
        _ => _moveColor,
    };

    private void OnOrderPinged(MatchOrderKind kind, Vector3 point)
    {
        if (_matchController != null && _matchController.IsSpectating)
        {
            return;
        }

        _pings.Add((new PathMarker(point, PathMarkerKinds.ForOrder(kind)), _pingSeconds));
    }

    private void Unbind()
    {
        if (_playerInput != null)
        {
            _playerInput.OrderPinged -= OnOrderPinged;
        }
    }

    private void Draw()
    {
        if (_mesh == null)
        {
            return;
        }

        _mesh.ClearSurfaces();
        if (_routes.Count == 0 && _pings.Count == 0)
        {
            return;
        }

        _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        foreach (PathMarkerRoute route in _routes)
        {
            Color lineColor = route.Markers.Count > 0 ? ColorOf(route.Markers[0].Kind) : _moveColor;
            AddPolyline(route.CurrentPath, lineColor);
            AddPolyline(route.QueuedChain, new Color(_moveColor, _queuedLineAlpha));
            foreach (PathMarker marker in route.Markers)
            {
                AddDiamond(marker.Position, _markerSize, ColorOf(marker.Kind));
            }
        }

        foreach ((PathMarker marker, float remaining) in _pings)
        {
            float age = _pingSeconds > 0f ? 1f - (remaining / _pingSeconds) : 1f;
            Color color = ColorOf(marker.Kind);
            AddDiamond(marker.Position, _pingSize * (0.5f + age), new Color(color, 1f - age));
        }

        _mesh.SurfaceEnd();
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
        Vector3 lift = new(0f, _heightOffset, 0f);
        _mesh!.SurfaceSetColor(color);
        _mesh.SurfaceAddVertex(from + lift);
        _mesh.SurfaceSetColor(color);
        _mesh.SurfaceAddVertex(to + lift);
    }
}

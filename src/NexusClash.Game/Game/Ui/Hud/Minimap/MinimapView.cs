using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.FogOfWar;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>
/// The Minimap, authored in minimap.tscn and turned in quarter turns to match the local side's
/// <see cref="StartHeading"/> for the whole match: live
/// terrain visibility texture, entity/deposit markers, camera outline, and click-to-center
/// navigation. It shows a square around the generated Map, so a Rectangle or Hourglass keeps its
/// proportions, and cells outside the Map outline are drawn in the "outside" colour. Its colours
/// come from the Minimap type of the UI theme.
/// </summary>
public sealed partial class MinimapView : Control
{
    public const float PanelSize = 184f;
    public const float ScreenMargin = 14f;

    /// <summary>The theme type holding the minimap's terrain and marker colours.</summary>
    public const string ThemeType = "Minimap";

    [Export] private TextureRect _terrainImage = null!;

    private readonly Vector2[] _cameraCorners = new Vector2[4];
    private Image? _terrainCpuImage;
    private ImageTexture? _terrainTexture;
    private byte[]? _terrainBytes;
    private int[]? _pixelFogCells;
    private bool[]? _pixelObstacles;
    private float[]? _pixelLift;
    private bool[] _pixelWater = [];
    private bool[]? _pixelCliffs;
    private VisibilityState[]? _lastPixelVisibility;
    private VisibilityState[]? _lastVisibility;
    private int _fogGridWidth;
    private int _fogGridHeight;
    private MatchController? _match;
    private Vector2 _fogMin;
    private Vector2 _fogSize;
    // The square world area the Minimap shows: the Map bounds, letterboxed on the shorter side.
    private Vector2 _arenaMin;
    private Vector2 _arenaSize;
    private Camera3D? _gameplayCamera;
    private RtsCameraController? _cameraController;
    /// <summary>What <see cref="_pixelObstacles"/> was read from: another once a rock is blown up.</summary>
    private MapTerrain? _drawnTerrain;
    private int _terrainUpHeading = -1;
    private int _lastFogVisualVersion = -1;

    /// <summary>The compass heading (0, 90, 180 or 270) at the top of the Minimap, from the local side's Start heading.</summary>
    public int UpHeadingDegrees => MinimapTerrainShading.UpHeadingFor(_match != null ? StartHeading.ForLocalSide(_match) : StartHeading.Fallback);
    public ImageTexture? TerrainTexture => _terrainTexture;

    /// <summary>The CPU copy of the terrain texture, as last drawn. For verifiers.</summary>
    public Image? TerrainImage => _terrainCpuImage;

    public override void _Process(double delta)
    {
        RefreshNow();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } order)
        {
            HandleOrderClick(order);
            return;
        }

        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            if (MatchFlowController.IsOverlayActiveIn(this) || _cameraController == null || _terrainTexture == null)
            {
                return;
            }

            Vector2 size = Size;
            if (size.X <= 0f || size.Y <= 0f)
            {
                return;
            }

            float u = Mathf.Clamp(mb.Position.X / size.X, 0f, 1f);
            float v = Mathf.Clamp(1f - mb.Position.Y / size.Y, 0f, 1f);
            _cameraController.CenterOn(NormalizedMapPointToWorld(new Vector2(u, v)));
            AcceptEvent();
        }
    }

    public void RefreshNow(MatchController? overrideMatch = null)
    {
        if (overrideMatch != null)
        {
            _match = overrideMatch;
        }
        else if (_match == null)
        {
            _match = MatchController.FindFor(this);
        }

        if (_match == null || _match.FogOfWar == null || !_match.FogOfWar.IsInitialized)
        {
            return;
        }

        if (_gameplayCamera == null || !GodotObject.IsInstanceValid(_gameplayCamera))
        {
            _gameplayCamera = GetViewport()?.GetCamera3D();
            _cameraController = _gameplayCamera as RtsCameraController;
        }

        FogOfWarSystem fog = _match.FogOfWar;
        Vector2 mapSize = _match.MapSize;
        int upHeading = UpHeadingDegrees;

        if (_terrainTexture == null || _fogGridWidth != fog.GridWidth || _fogGridHeight != fog.GridHeight
            || _fogSize != mapSize || _terrainUpHeading != upHeading || !ReferenceEquals(_drawnTerrain, _match.Map?.Terrain))
        {
            InitializeTerrain(fog, mapSize, upHeading);
        }

        UpdateTerrain(fog);
        QueueRedraw();
    }

    public Vector2 WorldToNormalizedMapPoint(Vector3 worldPosition)
    {
        return MinimapTerrainShading.WorldToNormalized(worldPosition, _arenaMin, _arenaSize, _terrainUpHeading);
    }

    public Vector3 NormalizedMapPointToWorld(Vector2 normalizedPoint)
    {
        return MinimapTerrainShading.NormalizedToWorld(normalizedPoint, _arenaMin, _arenaSize, _terrainUpHeading);
    }

    public bool TryGetCameraOutlineNormalized(Vector2[] normalizedCorners)
    {
        if (normalizedCorners == null || normalizedCorners.Length < 4 || _gameplayCamera == null
            || !GodotObject.IsInstanceValid(_gameplayCamera) || _arenaSize.X <= 0f || _arenaSize.Y <= 0f)
        {
            return false;
        }

        Viewport vp = _gameplayCamera.GetViewport();
        if (vp == null)
        {
            return false;
        }

        Vector2 vpSize = vp.GetVisibleRect().Size;
        Vector2[] screenCorners =
        {
            new(0f, vpSize.Y),
            new(vpSize.X, vpSize.Y),
            new(vpSize.X, 0f),
            new(0f, 0f)
        };

        for (int i = 0; i < 4; i++)
        {
            Vector3 origin = _gameplayCamera.ProjectRayOrigin(screenCorners[i]);
            Vector3 dir = _gameplayCamera.ProjectRayNormal(screenCorners[i]);
            Plane floor = new(Vector3.Up, _cameraController?.FocusPoint.Y ?? 0f);
            Vector3? hit = floor.IntersectsRay(origin, dir);
            if (!hit.HasValue)
            {
                return false;
            }

            normalizedCorners[i] = WorldToNormalizedMapPoint(hit.Value);
        }

        return true;
    }

    public VisibilityState GetTerrainVisibilityAt(Vector3 worldPosition)
    {
        if (_lastVisibility == null || _fogGridWidth <= 0 || _fogGridHeight <= 0 || _arenaSize.X <= 0f || _arenaSize.Y <= 0f)
        {
            return VisibilityState.Unexplored;
        }

        int cx = Mathf.FloorToInt((worldPosition.X - _fogMin.X) / _fogSize.X * _fogGridWidth);
        int cz = Mathf.FloorToInt((worldPosition.Z - _fogMin.Y) / _fogSize.Y * _fogGridHeight);
        if (cx < 0 || cx >= _fogGridWidth || cz < 0 || cz >= _fogGridHeight)
        {
            return VisibilityState.Unexplored;
        }

        return _lastVisibility[cz * _fogGridWidth + cx];
    }

    /// <summary>
    /// Whether the minimap draws <paramref name="entity"/>: for a Spectator watching one fog view, as
    /// <see cref="DrawView"/> filters its match view; otherwise by the node's fog visibility.
    /// </summary>
    public bool IsEntityVisibleOnMinimap(SideEntity entity)
    {
        if (_match?.LastView is MatchView view && _match.FogOfWar is { IsFullMapRevealEnabled: false } && WatchesOneFogView(view))
        {
            return view.Contains(entity.Id) && DrawsFromView(view, entity.Id);
        }

        return CanDraw(entity);
    }

    public bool IsDepositVisibleOnMinimap(Deposit deposit) => CanDrawDeposit(deposit);

    public bool IsDepositDimmedOnMinimap(Deposit deposit)
    {
        if (!CanDrawDeposit(deposit))
        {
            return false;
        }

        bool fullReveal = _match != null && _match.FogOfWar != null && _match.FogOfWar.IsFullMapRevealEnabled;
        return !fullReveal && deposit.PlayerVisibility == VisibilityState.Explored;
    }

    private void InitializeTerrain(FogOfWarSystem fog, Vector2 mapSize, int upHeading)
    {
        _fogSize = mapSize;
        _fogMin = -mapSize * 0.5f;
        (_arenaMin, _arenaSize) = MinimapTerrainShading.SquareArea(mapSize);
        _terrainUpHeading = upHeading;
        _lastFogVisualVersion = -1;

        _fogGridWidth = fog.GridWidth;
        _fogGridHeight = fog.GridHeight;
        _lastVisibility = new VisibilityState[_fogGridWidth * _fogGridHeight];

        // One pixel per fog cell along the longer side. Pixel X follows u and pixel Y follows 1 - v.
        int texSide = Mathf.Max(1, Mathf.Max(_fogGridWidth, _fogGridHeight));
        int pixelCount = texSide * texSide;
        _terrainBytes = new byte[pixelCount * 4];
        _pixelFogCells = new int[pixelCount];
        _pixelObstacles = new bool[pixelCount];
        _pixelLift = new float[pixelCount];
        _pixelWater = new bool[pixelCount];
        _pixelCliffs = new bool[pixelCount];
        _lastPixelVisibility = new VisibilityState[pixelCount];
        _pixelRoads = new bool[pixelCount];
        _drawnRoads = null;
        _pixelWoods = new Color[pixelCount];
        _drawnWoods = default;

        MapTerrain? terrain = _match?.Map?.Terrain;
        _drawnTerrain = terrain;
        Color unexplored = MapColor("unexplored");
        Color outside = MapColor("outside");
        for (int py = 0; py < texSide; py++)
        {
            for (int px = 0; px < texSide; px++)
            {
                int pixel = py * texSide + px;
                Vector3 world = MinimapTerrainShading.PixelToWorld(px, py, texSide, _arenaMin, _arenaSize, upHeading);
                int cell = FogCellAt(world);
                bool inside = cell >= 0 && (terrain == null || terrain.TryWorldToCell(world.ToNumerics(), out int tx, out int tz) && terrain.IsInside(tx, tz));
                _pixelFogCells[pixel] = inside ? cell : -1;
                _pixelObstacles[pixel] = inside && terrain != null && !terrain.IsWalkableAt(world.ToNumerics());
                if (inside && terrain != null)
                {
                    // Ramps shade smoothly between their levels; Cliff tops are drawn dark.
                    _pixelWater[pixel] = terrain.TryWorldToCell(world.ToNumerics(), out int wx, out int wz) && terrain.IsWater(terrain.Index(wx, wz));
                    _pixelLift[pixel] = MinimapTerrainShading.Lift(terrain, world);
                    _pixelCliffs[pixel] = MinimapTerrainShading.IsCliffTop(terrain, world);
                }

                _lastPixelVisibility[pixel] = VisibilityState.Unexplored;
                WritePixel(pixel, inside ? unexplored : outside);
            }
        }

        _terrainCpuImage = Image.CreateFromData(texSide, texSide, false, Image.Format.Rgba8, _terrainBytes);
        _terrainTexture = ImageTexture.CreateFromImage(_terrainCpuImage);
        _terrainImage.Texture = _terrainTexture;
        _terrainImage.Modulate = Colors.White;
    }

    private int FogCellAt(Vector3 world)
    {
        if (_fogSize.X <= 0f || _fogSize.Y <= 0f)
        {
            return -1;
        }

        int cx = Mathf.FloorToInt((world.X - _fogMin.X) / _fogSize.X * _fogGridWidth);
        int cz = Mathf.FloorToInt((world.Z - _fogMin.Y) / _fogSize.Y * _fogGridHeight);
        return cx < 0 || cx >= _fogGridWidth || cz < 0 || cz >= _fogGridHeight ? -1 : cz * _fogGridWidth + cx;
    }

    private void UpdateTerrain(FogOfWarSystem fog)
    {
        if (_terrainCpuImage == null || _terrainTexture == null || _terrainBytes == null
            || _pixelFogCells == null || _pixelObstacles == null || _pixelLift == null || _pixelCliffs == null
            || _lastPixelVisibility == null || _lastVisibility == null)
        {
            return;
        }

        int currentFogVersion = fog.VisualVersion;
        if (!(LookAtRoads() | LookAtWoods()) && currentFogVersion == _lastFogVisualVersion)
        {
            return;
        }

        _lastFogVisualVersion = currentFogVersion;

        for (int i = 0; i < _lastVisibility.Length; i++)
        {
            _lastVisibility[i] = fog.GetRenderedPlayerCell(i);
        }

        Color unexplored = MapColor("unexplored");
        Color exploredGround = MapColor("explored_ground");
        Color exploredObstacle = MapColor("explored_obstacle");
        Color visibleGround = MapColor("visible_ground");
        Color water = _match?.Config.PlayedEnvironment.Water?.MapColour ?? visibleGround;
        Color visibleObstacle = MapColor("visible_obstacle");
        bool changed = false;
        for (int pixel = 0; pixel < _pixelFogCells.Length; pixel++)
        {
            int cell = _pixelFogCells[pixel];
            if (cell < 0)
            {
                continue;
            }

            VisibilityState visibility = _lastVisibility[cell];
            if (visibility == _lastPixelVisibility[pixel])
            {
                continue;
            }

            changed = true;
            _lastPixelVisibility[pixel] = visibility;
            bool obstacle = _pixelObstacles[pixel];
            Color col = visibility switch
            {
                VisibilityState.Visible => obstacle ? visibleObstacle : visibleGround,
                VisibilityState.Explored => obstacle ? exploredObstacle : exploredGround,
                _ => unexplored
            };
            if (visibility != VisibilityState.Unexplored)
            {
                col = _pixelWater[pixel] ? water.Darkened(visibility == VisibilityState.Visible ? 0f : 0.35f) : col;
                col = WoodOver(MinimapTerrainShading.Shade(col, _pixelLift[pixel], _pixelCliffs[pixel]), pixel, visibility);
            }

            WritePixel(pixel, _pixelRoads[pixel] ? RoadOver(col, visibility) : col);
        }

        if (changed)
        {
            int side = _terrainCpuImage.GetWidth();
            _terrainCpuImage.SetData(side, side, false, Image.Format.Rgba8, _terrainBytes);
            _terrainTexture.Update(_terrainCpuImage);
        }
    }

    private void WritePixel(int index, Color c)
    {
        if (_terrainBytes == null)
        {
            return;
        }

        int o = index * 4;
        _terrainBytes[o] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.R * 255f), 0, 255);
        _terrainBytes[o + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.G * 255f), 0, 255);
        _terrainBytes[o + 2] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.B * 255f), 0, 255);
        _terrainBytes[o + 3] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.A * 255f), 0, 255);
    }

    public override void _Draw()
    {
        if (_match == null || _terrainTexture == null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X <= 0f || size.Y <= 0f)
        {
            return;
        }

        if (TryGetCameraOutlineNormalized(_cameraCorners))
        {
            Color outline = MapColor("camera_outline");
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = NormToLocal(_cameraCorners[i], size);
                Vector2 b = NormToLocal(_cameraCorners[(i + 1) % 4], size);
                DrawLine(a, b, outline, 1.5f, true);
            }
        }

        bool fullReveal = _match.FogOfWar!.IsFullMapRevealEnabled;
        if (_match.LastView is MatchView view && !fullReveal)
        {
            DrawView(size, view);
            return;
        }

        // A LAN Guest has no match view yet (#24), and the debug full reveal shows every node.
        foreach (Deposit deposit in _match.Deposits)
        {
            if (!CanDrawDeposit(deposit) || IsDepositInAreaOnMinimap(deposit))
            {
                continue;
            }

            Vector2 pt = NormToLocal(WorldToNormalizedMapPoint(deposit.GlobalPosition), size);
            Color tint = GoodCatalog.GetMapColor(deposit.Good);
            if (!fullReveal && deposit.PlayerVisibility == VisibilityState.Explored)
            {
                tint.A = 160f / 255f;
            }

            UiDot.Draw(this, pt, 2.6f, tint);
        }

        // What is neutral and the other Teams first, so the local Team draws on top.
        SideId localSide = _match.LocalSide;
        DrawSide(size, SideId.Neutral, MapColor("neutral"));
        foreach (SideId side in _match.EnemiesOf(localSide))
        {
            DrawSide(size, side, MarkerColor(this, isFriend: false));
        }

        foreach (SideId side in _match.AlliesOf(localSide))
        {
            DrawSide(size, side, MarkerColor(this, isFriend: true));
        }
    }

    /// <summary>
    /// Draws the markers from the local viewer's match view: what it sees or remembers, the local Team
    /// on top. A Spectator watching one fog view sees only what that view's fog shows.
    /// </summary>
    private void DrawView(Vector2 size, MatchView view)
    {
        DrawWorseHalves(size, view);
        DrawBorders(size, view);
        DrawScents(size, view);
        DrawClosedHqs(size, view);
        DrawMapEvents(size, view);
        DrawGlades(size, view);
        DrawStrangePlaces(size, view);
        DrawSpecialPlaces(size, view);
        DrawComing(size, view);
        DrawPing(size);
        bool watchesOneFogView = WatchesOneFogView(view);
        foreach (DepositView deposit in view.Deposits)
        {
            if (deposit.IsDepleted || IsInArea(deposit.Id, deposit.Position.ToGodot()))
            {
                continue;
            }

            // Watching one fog view, a Deposit shows as that view's fog shows it.
            Deposit? node = null;
            if (watchesOneFogView && (!_match!.TryGetDeposit(deposit.Id, out node) || !CanDrawDeposit(node)))
            {
                continue;
            }

            Color tint = GoodCatalog.GetMapColor(deposit.Good);
            if (node != null ? node.PlayerVisibility == VisibilityState.Explored : !deposit.IsVisible)
            {
                tint.A = 160f / 255f;
            }

            UiDot.Draw(this, NormToLocal(WorldToNormalizedMapPoint(deposit.Position.ToGodot()), size), 2.6f, tint);
        }

        SideId localSide = _match!.LocalSide;
        Color enemy = MarkerColor(this, isFriend: false);
        Color player = MarkerColor(this, isFriend: true);
        Color neutral = MapColor("neutral");
        Color ColourOf(SideId side) => side == SideId.Neutral ? neutral : _match.AreAllies(side, localSide) ? player : enemy;
        for (int pass = 0; pass < 2; pass++)
        {
            bool allies = pass == 1;
            foreach (BuildingView building in view.Buildings)
            {
                if (_match.AreAllies(building.Side, localSide) == allies && DrawsFromView(view, building.Id))
                {
                    Vector2 pt = NormToLocal(WorldToNormalizedMapPoint(building.Position.ToGodot()), size);
                    DrawRect(new Rect2(pt - new Vector2(3.5f, 3.5f), new Vector2(7f, 7f)), ColourOf(building.Side), true);
                }
            }

            foreach (UnitView unit in view.Units)
            {
                if (_match.AreAllies(unit.Side, localSide) == allies && DrawsFromView(view, unit.Id))
                {
                    UiDot.Draw(this, NormToLocal(WorldToNormalizedMapPoint(unit.Position.ToGodot()), size), 2.4f, ColourOf(unit.Side));
                }
            }
        }
    }

    private void DrawSide(Vector2 size, SideId side, Color tint)
    {
        if (_match == null)
        {
            return;
        }

        foreach (Building building in _match.GetBuildings(side))
        {
            if (!CanDraw(building))
            {
                continue;
            }

            Vector3 pos = building.IsInsideTree() ? building.GlobalPosition : building.Position;
            Vector2 pt = NormToLocal(WorldToNormalizedMapPoint(pos), size);
            DrawRect(new Rect2(pt - new Vector2(3.5f, 3.5f), new Vector2(7f, 7f)), tint, true);
        }

        foreach (Unit unit in _match.GetUnits(side))
        {
            if (!CanDraw(unit))
            {
                continue;
            }

            Vector3 pos = unit.IsInsideTree() ? unit.GlobalPosition : unit.Position;
            Vector2 pt = NormToLocal(WorldToNormalizedMapPoint(pos), size);
            UiDot.Draw(this, pt, 2.4f, tint);
        }
    }

    /// <summary>
    /// True when a Spectator watches one Side's or Team's fog: <paramref name="view"/> then shows every
    /// Team's entities, but the minimap, like the fog overlay, shows only what the watched Sides see.
    /// </summary>
    private bool WatchesOneFogView(MatchView view) =>
        view.Viewer.Side == null && _match?.FogOfWar?.SpectatorView is { IsFullReveal: false };

    /// <summary>
    /// Whether the minimap draws Unit or building <paramref name="id"/> that <paramref name="view"/>
    /// holds: always, unless a Spectator watches one fog view, which shows it only when its node is
    /// shown, as the fog overlay decides.
    /// </summary>
    private bool DrawsFromView(MatchView view, EntityId id) =>
        !WatchesOneFogView(view) || (_match!.TryGetEntity(id, out SideEntity? node) && CanDraw(node));

    /// <summary>The colour on a map of the player's Team, or of the others, as <paramref name="control"/>'s theme has it for the Side colours the player chose.</summary>
    public static Color MarkerColor(Control control, bool isFriend)
    {
        string name = isFriend ? "player" : "enemy";
        return control.GetThemeColor(SidePaletteResource.Default.Colours == SideColours.ColourBlind ? $"{name}_colour_blind" : name, ThemeType);
    }

    private Color MapColor(string name) => GetThemeColor(name, ThemeType);

    private static Vector2 NormToLocal(Vector2 norm, Vector2 size)
    {
        return new Vector2(norm.X * size.X, (1f - norm.Y) * size.Y);
    }

    private static bool CanDrawDeposit(Deposit deposit) => deposit.IsRenderedForPlayer;

    private static bool CanDraw(SideEntity entity)
    {
        return entity != null && GodotObject.IsInstanceValid(entity) && entity.IsAlive && entity.IsVisibleToPlayer;
    }
}

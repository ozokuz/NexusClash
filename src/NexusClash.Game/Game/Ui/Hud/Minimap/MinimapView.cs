using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Entities;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Screens;
using NexusClash.World.MapGeneration;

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

    [Export] private TextureRect terrainImage = null!;

    private readonly Vector2[] cameraCorners = new Vector2[4];
    private Image? terrainCpuImage;
    private ImageTexture? terrainTexture;
    private byte[]? terrainBytes;
    private int[]? pixelFogCells;
    private bool[]? pixelObstacles;
    private float[]? pixelLift;
    private bool[]? pixelCliffs;
    private VisibilityState[]? lastPixelVisibility;
    private VisibilityState[]? lastVisibility;
    private int fogGridWidth;
    private int fogGridHeight;
    private MatchController? match;
    private Vector2 fogMin;
    private Vector2 fogSize;
    // The square world area the Minimap shows: the Map bounds, letterboxed on the shorter side.
    private Vector2 arenaMin;
    private Vector2 arenaSize;
    private Camera3D? gameplayCamera;
    private RtsCameraController? cameraController;
    private int terrainUpHeading = -1;
    private int lastFogVisualVersion = -1;

    /// <summary>The compass heading (0, 90, 180 or 270) at the top of the Minimap, from the local side's Start heading.</summary>
    public int UpHeadingDegrees => MinimapTerrainShading.UpHeadingFor(match != null ? StartHeading.ForLocalSide(match) : StartHeading.Fallback);
    public ImageTexture? TerrainTexture => terrainTexture;

    /// <summary>The CPU copy of the terrain texture, as last drawn. For verifiers.</summary>
    public Image? TerrainImage => terrainCpuImage;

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
            if (MatchFlowController.IsOverlayActiveIn(this) || cameraController == null || terrainTexture == null)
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
            cameraController.CenterOn(NormalizedMapPointToWorld(new Vector2(u, v)));
            AcceptEvent();
        }
    }

    public void RefreshNow(MatchController? overrideMatch = null)
    {
        if (overrideMatch != null)
        {
            match = overrideMatch;
        }
        else if (match == null)
        {
            match = MatchController.FindFor(this);
        }

        if (match == null || match.FogOfWar == null || !match.FogOfWar.IsInitialized)
        {
            return;
        }

        if (gameplayCamera == null || !GodotObject.IsInstanceValid(gameplayCamera))
        {
            gameplayCamera = GetViewport()?.GetCamera3D();
            cameraController = gameplayCamera as RtsCameraController;
        }

        FogOfWarSystem fog = match.FogOfWar;
        Vector2 mapSize = match.MapSize;
        int upHeading = UpHeadingDegrees;

        if (terrainTexture == null || fogGridWidth != fog.GridWidth || fogGridHeight != fog.GridHeight
            || fogSize != mapSize || terrainUpHeading != upHeading)
        {
            InitializeTerrain(fog, mapSize, upHeading);
        }

        UpdateTerrain(fog);
        QueueRedraw();
    }

    public Vector2 WorldToNormalizedMapPoint(Vector3 worldPosition)
    {
        return MinimapTerrainShading.WorldToNormalized(worldPosition, arenaMin, arenaSize, terrainUpHeading);
    }

    public Vector3 NormalizedMapPointToWorld(Vector2 normalizedPoint)
    {
        return MinimapTerrainShading.NormalizedToWorld(normalizedPoint, arenaMin, arenaSize, terrainUpHeading);
    }

    public bool TryGetCameraOutlineNormalized(Vector2[] normalizedCorners)
    {
        if (normalizedCorners == null || normalizedCorners.Length < 4 || gameplayCamera == null
            || !GodotObject.IsInstanceValid(gameplayCamera) || arenaSize.X <= 0f || arenaSize.Y <= 0f)
        {
            return false;
        }

        Viewport vp = gameplayCamera.GetViewport();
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
            Vector3 origin = gameplayCamera.ProjectRayOrigin(screenCorners[i]);
            Vector3 dir = gameplayCamera.ProjectRayNormal(screenCorners[i]);
            Plane floor = new(Vector3.Up, cameraController?.FocusPoint.Y ?? 0f);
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
        if (lastVisibility == null || fogGridWidth <= 0 || fogGridHeight <= 0 || arenaSize.X <= 0f || arenaSize.Y <= 0f)
        {
            return VisibilityState.Unexplored;
        }

        int cx = Mathf.FloorToInt((worldPosition.X - fogMin.X) / fogSize.X * fogGridWidth);
        int cz = Mathf.FloorToInt((worldPosition.Z - fogMin.Y) / fogSize.Y * fogGridHeight);
        if (cx < 0 || cx >= fogGridWidth || cz < 0 || cz >= fogGridHeight)
        {
            return VisibilityState.Unexplored;
        }

        return lastVisibility[cz * fogGridWidth + cx];
    }

    public bool IsEntityVisibleOnMinimap(SideEntity entity) => CanDraw(entity);
    public bool IsDepositVisibleOnMinimap(Deposit deposit) => CanDrawDeposit(deposit);

    public bool IsDepositDimmedOnMinimap(Deposit deposit)
    {
        if (!CanDrawDeposit(deposit))
        {
            return false;
        }

        bool fullReveal = match != null && match.FogOfWar != null && match.FogOfWar.IsFullMapRevealEnabled;
        return !fullReveal && deposit.PlayerVisibility == VisibilityState.Explored;
    }

    private void InitializeTerrain(FogOfWarSystem fog, Vector2 mapSize, int upHeading)
    {
        fogSize = mapSize;
        fogMin = -mapSize * 0.5f;
        (arenaMin, arenaSize) = MinimapTerrainShading.SquareArea(mapSize);
        terrainUpHeading = upHeading;
        lastFogVisualVersion = -1;

        fogGridWidth = fog.GridWidth;
        fogGridHeight = fog.GridHeight;
        lastVisibility = new VisibilityState[fogGridWidth * fogGridHeight];

        // One pixel per fog cell along the longer side. Pixel X follows u and pixel Y follows 1 - v.
        int texSide = Mathf.Max(1, Mathf.Max(fogGridWidth, fogGridHeight));
        int pixelCount = texSide * texSide;
        terrainBytes = new byte[pixelCount * 4];
        pixelFogCells = new int[pixelCount];
        pixelObstacles = new bool[pixelCount];
        pixelLift = new float[pixelCount];
        pixelCliffs = new bool[pixelCount];
        lastPixelVisibility = new VisibilityState[pixelCount];

        MapTerrain? terrain = match?.Map?.Terrain;
        Color unexplored = MapColor("unexplored");
        Color outside = MapColor("outside");
        for (int py = 0; py < texSide; py++)
        {
            for (int px = 0; px < texSide; px++)
            {
                int pixel = py * texSide + px;
                Vector3 world = MinimapTerrainShading.PixelToWorld(px, py, texSide, arenaMin, arenaSize, upHeading);
                int cell = FogCellAt(world);
                bool inside = cell >= 0 && (terrain == null || terrain.TryWorldToCell(world, out int tx, out int tz) && terrain.IsInside(tx, tz));
                pixelFogCells[pixel] = inside ? cell : -1;
                pixelObstacles[pixel] = inside && terrain != null && !terrain.IsWalkableAt(world);
                if (inside && terrain != null)
                {
                    // Ramps shade smoothly between their levels; Cliff tops are drawn dark.
                    pixelLift[pixel] = MinimapTerrainShading.Lift(terrain, world);
                    pixelCliffs[pixel] = MinimapTerrainShading.IsCliffTop(terrain, world);
                }

                lastPixelVisibility[pixel] = VisibilityState.Unexplored;
                WritePixel(pixel, inside ? unexplored : outside);
            }
        }

        terrainCpuImage = Image.CreateFromData(texSide, texSide, false, Image.Format.Rgba8, terrainBytes);
        terrainTexture = ImageTexture.CreateFromImage(terrainCpuImage);
        terrainImage.Texture = terrainTexture;
        terrainImage.Modulate = Colors.White;
    }

    private int FogCellAt(Vector3 world)
    {
        if (fogSize.X <= 0f || fogSize.Y <= 0f)
        {
            return -1;
        }

        int cx = Mathf.FloorToInt((world.X - fogMin.X) / fogSize.X * fogGridWidth);
        int cz = Mathf.FloorToInt((world.Z - fogMin.Y) / fogSize.Y * fogGridHeight);
        return cx < 0 || cx >= fogGridWidth || cz < 0 || cz >= fogGridHeight ? -1 : cz * fogGridWidth + cx;
    }

    private void UpdateTerrain(FogOfWarSystem fog)
    {
        if (terrainCpuImage == null || terrainTexture == null || terrainBytes == null
            || pixelFogCells == null || pixelObstacles == null || pixelLift == null || pixelCliffs == null
            || lastPixelVisibility == null || lastVisibility == null)
        {
            return;
        }

        int currentFogVersion = fog.VisualVersion;
        if (currentFogVersion == lastFogVisualVersion)
        {
            return;
        }

        lastFogVisualVersion = currentFogVersion;

        for (int i = 0; i < lastVisibility.Length; i++)
        {
            lastVisibility[i] = fog.GetRenderedPlayerCell(i);
        }

        Color unexplored = MapColor("unexplored");
        Color exploredGround = MapColor("explored_ground");
        Color exploredObstacle = MapColor("explored_obstacle");
        Color visibleGround = MapColor("visible_ground");
        Color visibleObstacle = MapColor("visible_obstacle");
        bool changed = false;
        for (int pixel = 0; pixel < pixelFogCells.Length; pixel++)
        {
            int cell = pixelFogCells[pixel];
            if (cell < 0)
            {
                continue;
            }

            VisibilityState visibility = lastVisibility[cell];
            if (visibility == lastPixelVisibility[pixel])
            {
                continue;
            }

            changed = true;
            lastPixelVisibility[pixel] = visibility;
            bool obstacle = pixelObstacles[pixel];
            Color col = visibility switch
            {
                VisibilityState.Visible => obstacle ? visibleObstacle : visibleGround,
                VisibilityState.Explored => obstacle ? exploredObstacle : exploredGround,
                _ => unexplored
            };
            if (visibility != VisibilityState.Unexplored)
            {
                col = MinimapTerrainShading.Shade(col, pixelLift[pixel], pixelCliffs[pixel]);
            }

            WritePixel(pixel, col);
        }

        if (changed)
        {
            int side = terrainCpuImage.GetWidth();
            terrainCpuImage.SetData(side, side, false, Image.Format.Rgba8, terrainBytes);
            terrainTexture.Update(terrainCpuImage);
        }
    }

    private void WritePixel(int index, Color c)
    {
        if (terrainBytes == null)
        {
            return;
        }

        int o = index * 4;
        terrainBytes[o] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.R * 255f), 0, 255);
        terrainBytes[o + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.G * 255f), 0, 255);
        terrainBytes[o + 2] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.B * 255f), 0, 255);
        terrainBytes[o + 3] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.A * 255f), 0, 255);
    }

    public override void _Draw()
    {
        if (match == null || terrainTexture == null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X <= 0f || size.Y <= 0f)
        {
            return;
        }

        if (TryGetCameraOutlineNormalized(cameraCorners))
        {
            Color outline = MapColor("camera_outline");
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = NormToLocal(cameraCorners[i], size);
                Vector2 b = NormToLocal(cameraCorners[(i + 1) % 4], size);
                DrawLine(a, b, outline, 1.5f, true);
            }
        }

        bool fullReveal = match.FogOfWar!.IsFullMapRevealEnabled;
        foreach (Deposit deposit in match.Deposits)
        {
            if (!CanDrawDeposit(deposit))
            {
                continue;
            }

            Vector3 pos = deposit.IsInsideTree() ? deposit.GlobalPosition : deposit.Position;
            Vector2 pt = NormToLocal(WorldToNormalizedMapPoint(pos), size);
            Color tint = deposit.ResourceType switch
            {
                RawResourceType.Wood => MapColor("wood"),
                RawResourceType.Ore => MapColor("ore"),
                _ => MapColor("crystal")
            };
            if (!fullReveal && deposit.PlayerVisibility == VisibilityState.Explored)
            {
                tint.A = 160f / 255f;
            }

            DrawCircle(pt, 2.6f, tint);
        }

        // The other Teams first, so the local Team draws on top.
        SideId localSide = match.LocalSide;
        foreach (SideId side in match.EnemiesOf(localSide))
        {
            DrawSide(size, side, MapColor("enemy"));
        }

        foreach (SideId side in match.AlliesOf(localSide))
        {
            DrawSide(size, side, MapColor("player"));
        }
    }

    private void DrawSide(Vector2 size, SideId side, Color tint)
    {
        if (match == null)
        {
            return;
        }

        foreach (Building building in match.GetBuildings(side))
        {
            if (!CanDraw(building))
            {
                continue;
            }

            Vector3 pos = building.IsInsideTree() ? building.GlobalPosition : building.Position;
            Vector2 pt = NormToLocal(WorldToNormalizedMapPoint(pos), size);
            DrawRect(new Rect2(pt - new Vector2(3.5f, 3.5f), new Vector2(7f, 7f)), tint, true);
        }

        foreach (Robot robot in match.GetRobots(side))
        {
            if (!CanDraw(robot))
            {
                continue;
            }

            Vector3 pos = robot.IsInsideTree() ? robot.GlobalPosition : robot.Position;
            Vector2 pt = NormToLocal(WorldToNormalizedMapPoint(pos), size);
            DrawCircle(pt, 2.4f, tint);
        }
    }

    private Color MapColor(string name) => GetThemeColor(name, ThemeType);

    private static Vector2 NormToLocal(Vector2 norm, Vector2 size)
    {
        return new Vector2(norm.X * size.X, (1f - norm.Y) * size.Y);
    }

    private static bool CanDrawDeposit(Deposit deposit)
    {
        return deposit != null && GodotObject.IsInstanceValid(deposit) && deposit.IsRenderedForPlayer;
    }

    private static bool CanDraw(SideEntity entity)
    {
        return entity != null && GodotObject.IsInstanceValid(entity) && entity.IsAlive && entity.IsVisibleToPlayer;
    }
}

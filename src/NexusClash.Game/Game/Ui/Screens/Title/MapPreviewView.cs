using System;
using System.Threading.Tasks;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.World.MapGeneration;
using NexusClash.World;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Match setup's Map preview, authored in match_setup.tscn: the Map the current Map settings and
/// Map seed generate, drawn like the Minimap with everything revealed — the outline, Elevation
/// levels, Cliffs, Ramps, Obstacles, frozen ponds, what covers it, both HQs and every Cluster's Deposits. Generation can take a
/// moment on a large Map, so it runs off the main thread; only the latest request is shown, and
/// <see cref="Updated"/> fires when its result arrives. Under Hidden map the Map is still generated,
/// so a failure is still reported, but nothing of it is drawn.
/// </summary>
public sealed partial class MapPreviewView : Control
{
    /// <summary>How strongly the colour of a fill lies over the ground, as on the Minimap.</summary>
    private const float FillStrength = 0.8f;

    [Export] private Label _overlayLabel = null!;

    private readonly record struct PreviewRequest(MapGenerationRules Rules, MapSettings Map, int Seed, SideId ViewingSide);

    private sealed record Rendered(PreviewRequest Request, MapGenerationResult Result, byte[]? Pixels, int TextureSide, int UpHeading);

    private MapGenerationRules? _rules;
    private PreviewRequest? _latest;
    private Task<Rendered>? _task;
    private Rendered? _shown;
    private ImageTexture? _texture;
    private Image? _image;
    private bool _hidden;

    /// <summary>Raised on the main thread when the latest request's Map (or failure) is ready.</summary>
    public event Action? Updated;

    /// <summary>The Map for the latest request, or null while it generates or when it failed.</summary>
    public GeneratedMap? Map => IsGenerating ? null : _shown?.Result.Map;

    /// <summary>Why the latest request has no Map; empty while generating or on success.</summary>
    public string FailureReason => IsGenerating || _shown == null ? string.Empty : MapFailureText.For(_shown.Result);

    /// <summary>True until the latest request's result has arrived.</summary>
    public bool IsGenerating => _latest != null && (_shown == null || _shown.Request != _latest.Value);

    /// <summary>True under Hidden map: the preview draws nothing of the Map.</summary>
    public bool IsMapHidden => _hidden;

    /// <summary>True when the Map itself is on screen.</summary>
    public bool IsShowingMap => !_hidden && Map != null && _texture != null;

    /// <summary>The side looking at the preview; it is turned like that side's Minimap, to match its Start heading.</summary>
    public SideId ViewingSide { get; set; } = SideId.Cyan;

    /// <summary>The compass heading at the top of the shown Map, as on the viewing side's Minimap.</summary>
    public int UpHeadingDegrees => _shown?.UpHeading ?? MinimapTerrainShading.UpHeadingFor(StartHeading.Fallback);

    /// <summary>The drawn terrain, one pixel per Map cell along the longer side; null under Hidden map.</summary>
    public Image? TerrainImage => IsShowingMap ? _image : null;

    /// <summary>Generates later requests by <paramref name="generationRules"/>, those of the Environment.</summary>
    public void SetRules(MapGenerationRules generationRules)
    {
        ArgumentNullException.ThrowIfNull(generationRules);
        _rules = generationRules;
    }

    /// <summary>
    /// Generates the Map for <paramref name="map"/> and <paramref name="seed"/>, with one HQ per Side
    /// of the match (<paramref name="format"/>), unless it is already shown or on its way.
    /// </summary>
    public void Request(MapSettings map, int seed, bool hideMap, MatchFormat format = MatchFormat.OneVsOne)
    {
        ArgumentNullException.ThrowIfNull(map);
        _hidden = hideMap;
        // Match setup sets the rules when it opens; a preview used alone draws with the shipped rules.
        _rules ??= MapGenerationRules.FromConfig(MatchConfig.LoadDefault());
        PreviewRequest request = new(_rules with { Format = format }, map, seed, ViewingSide);
        if (_latest == request)
        {
            RefreshOverlay();
            QueueRedraw();
            return;
        }

        _latest = request;
        if (_task == null)
        {
            StartNext();
        }

        RefreshOverlay();
        QueueRedraw();
    }

    /// <summary>Blocks until the latest request's Map (or failure) is ready and shown.</summary>
    public void WaitForMap()
    {
        while (_task != null)
        {
            _task.Wait();
            Collect();
        }
    }

    public override void _EnterTree() => SidePaletteResource.Default.ColoursChanged += QueueRedraw;

    public override void _ExitTree() => SidePaletteResource.Default.ColoursChanged -= QueueRedraw;

    public override void _Process(double delta)
    {
        if (_task != null && _task.IsCompleted)
        {
            Collect();
        }
    }

    public override void _Draw()
    {
        if (!IsShowingMap || _shown?.Result.Map is not GeneratedMap map)
        {
            return;
        }

        Rect2 area = DrawArea();
        DrawTextureRect(_texture!, area, false);
        (Vector2 areaMin, Vector2 areaSize) = MinimapTerrainShading.SquareArea(map.Size.ToGodot());
        float scale = area.Size.X / 96f;
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            Color tint = GoodCatalog.GetMapColor(cluster.Good);
            foreach (System.Numerics.Vector3 deposit in cluster.Deposits)
            {
                DrawCircle(ToLocal(deposit.ToGodot(), area, areaMin, areaSize), Mathf.Max(1.6f, 1.2f * scale), tint);
            }
        }

        foreach (System.Numerics.Vector3 extraHq in map.ExtraHqs)
        {
            DrawHq(extraHq.ToGodot(), MinimapView.MarkerColor(this, isFriend: false), area, areaMin, areaSize, scale);
        }

        DrawHq(map.GetHqPosition(SideId.Orange).ToGodot(), MinimapView.MarkerColor(this, isFriend: false), area, areaMin, areaSize, scale);
        DrawHq(map.GetHqPosition(SideId.Cyan).ToGodot(), MinimapView.MarkerColor(this, isFriend: true), area, areaMin, areaSize, scale);
    }

    private void DrawHq(Vector3 world, Color tint, Rect2 area, Vector2 areaMin, Vector2 areaSize, float scale)
    {
        float half = Mathf.Max(3.5f, 2.5f * scale);
        Vector2 at = ToLocal(world, area, areaMin, areaSize);
        DrawRect(new Rect2(at - new Vector2(half, half), new Vector2(half, half) * 2f), tint, true);
        DrawRect(new Rect2(at - new Vector2(half, half), new Vector2(half, half) * 2f), Colors.White, false, 1f);
    }

    private Vector2 ToLocal(Vector3 world, Rect2 area, Vector2 areaMin, Vector2 areaSize)
    {
        Vector2 normalized = MinimapTerrainShading.WorldToNormalized(world, areaMin, areaSize, _shown!.UpHeading);
        return area.Position + new Vector2(normalized.X * area.Size.X, (1f - normalized.Y) * area.Size.Y);
    }

    /// <summary>The largest centred square inside this control.</summary>
    private Rect2 DrawArea()
    {
        float side = Mathf.Min(Size.X, Size.Y);
        return new Rect2((Size - new Vector2(side, side)) * 0.5f, new Vector2(side, side));
    }

    private void StartNext()
    {
        if (_latest is not PreviewRequest request)
        {
            return;
        }

        var terrainColors = TerrainColors.From(this, request.Rules);
        _task = Task.Run(() => Render(request, terrainColors));
    }

    private void Collect()
    {
        if (_task == null)
        {
            return;
        }

        Rendered rendered = _task.Result;
        _task = null;
        if (rendered.Request == _latest)
        {
            Apply(rendered);
        }
        else
        {
            StartNext();
        }
    }

    private void Apply(Rendered rendered)
    {
        _shown = rendered;
        if (rendered.Pixels != null)
        {
            _image = Image.CreateFromData(rendered.TextureSide, rendered.TextureSide, false, Image.Format.Rgba8, rendered.Pixels);
            _texture = ImageTexture.CreateFromImage(_image);
        }
        else
        {
            _image = null;
            _texture = null;
        }

        RefreshOverlay();
        QueueRedraw();
        Updated?.Invoke();
    }

    private void RefreshOverlay()
    {
        string text = _hidden ? "Hidden map"
            : IsGenerating ? "Generating Map…"
            : Map == null ? "No Map"
            : string.Empty;
        _overlayLabel.Text = text;
        _overlayLabel.Visible = text.Length > 0;
    }

    private Color MapColor(string name) => GetThemeColor(name, MinimapView.ThemeType);

    private static Rendered Render(PreviewRequest request, TerrainColors colors)
    {
        MapGenerationResult result = LastMap.Generate(request.Map, request.Seed, request.Rules);
        if (!result.Succeeded)
        {
            return new Rendered(request, result, null, 0, MinimapTerrainShading.UpHeadingFor(StartHeading.Fallback));
        }

        MapTerrain terrain = result.Map.Terrain;
        int upHeading = MinimapTerrainShading.UpHeadingFor(StartHeading.For(result.Map, request.ViewingSide));
        (Vector2 areaMin, Vector2 areaSize) = MinimapTerrainShading.SquareArea(terrain.Size.ToGodot());
        int side = Math.Max(1, Math.Max(terrain.CellsX, terrain.CellsZ));
        byte[] pixels = new byte[side * side * 4];
        for (int py = 0; py < side; py++)
        {
            for (int px = 0; px < side; px++)
            {
                Vector3 world = MinimapTerrainShading.PixelToWorld(px, py, side, areaMin, areaSize, upHeading);
                Color color = colors.Outside;
                if (terrain.TryWorldToCell(world.ToNumerics(), out int x, out int z) && terrain.IsInside(x, z))
                {
                    Color ground = terrain.IsWalkableAt(world.ToNumerics()) ? colors.Ground : colors.Obstacle;
                    color = MinimapTerrainShading.Shade(ground, MinimapTerrainShading.Lift(terrain, world), MinimapTerrainShading.IsCliffTop(terrain, world));
                    color = terrain.IsWater(terrain.Index(x, z)) ? colors.Water : color;
                    if (result.Map.Fill?.Covers(terrain.Index(x, z)) == true)
                    {
                        color = color.Lerp(colors.Fill, FillStrength);
                    }
                }

                WritePixel(pixels, py * side + px, color);
            }
        }

        return new Rendered(request, result, pixels, side, upHeading);
    }

    private static void WritePixel(byte[] pixels, int index, Color c)
    {
        int o = index * 4;
        pixels[o] = (byte)Math.Clamp((int)Math.Round(c.R * 255f), 0, 255);
        pixels[o + 1] = (byte)Math.Clamp((int)Math.Round(c.G * 255f), 0, 255);
        pixels[o + 2] = (byte)Math.Clamp((int)Math.Round(c.B * 255f), 0, 255);
        pixels[o + 3] = (byte)Math.Clamp((int)Math.Round(c.A * 255f), 0, 255);
    }

    /// <summary>The Minimap theme colours a terrain render needs, read on the main thread.</summary>
    private readonly record struct TerrainColors(Color Outside, Color Ground, Color Obstacle, Color Fill, Color Water)
    {
        public static TerrainColors From(Control control, MapGenerationRules rules) => new(
            control.GetThemeColor("outside", MinimapView.ThemeType),
            control.GetThemeColor("visible_ground", MinimapView.ThemeType),
            control.GetThemeColor("visible_obstacle", MinimapView.ThemeType),
            rules.Fill != null ? MatchConfig.MapColourOf(rules.Fill) : Colors.White,
            rules.Water != null ? MatchConfig.MapColourOf(rules.Water) : Colors.White);
    }
}

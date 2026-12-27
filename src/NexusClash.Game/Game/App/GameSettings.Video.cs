using System;
using System.Collections.Generic;
using Godot;

namespace NexusClash.App;

/// <summary>What the player set about the window and how it is drawn.</summary>
public sealed partial class GameSettings
{
    /// <summary>What a file from before there was a choice of window mode says instead.</summary>
    private const string OldFullscreenKey = "fullscreen";

    /// <summary>The sizes a window can have. The first is the smallest the UI is made for.</summary>
    private static readonly Vector2I[] _resolutions =
    [
        new(1280, 720), new(1280, 800), new(1366, 768), new(1440, 900), new(1600, 900), new(1680, 1050), new(1920, 1080), new(1920, 1200),
        new(2560, 1080), new(2560, 1440), new(2560, 1600), new(3440, 1440), new(3840, 2160)
    ];

    private readonly ChoiceSetting<GameWindowMode> _windowMode = new("window_mode", GameWindowMode.Borderless, Enum.GetValues<GameWindowMode>());
    private readonly ChoiceSetting<Vector2I> _resolution = new("resolution", _resolutions[0], _resolutions);
    private readonly ChoiceSetting<int> _fpsLimit = new("fps_limit", 0, [0, 30, 60, 75, 90, 120, 144, 165, 240]);
    private readonly SwitchSetting _vsync = new("vsync", true);
    private readonly ChoiceSetting<QualityPreset> _quality = new("quality", QualityPreset.Medium, Enum.GetValues<QualityPreset>());
    private readonly ChoiceSetting<ShadowQuality> _shadows = new("shadows", ShadowQuality.FromQuality, Enum.GetValues<ShadowQuality>());
    private readonly ChoiceSetting<AntiAliasing> _antiAliasing = new("anti_aliasing", App.AntiAliasing.Off, Enum.GetValues<App.AntiAliasing>());
    private readonly NumberSetting _renderScale = new("render_scale", 1f, 0.5f, 1.5f);

    private (GameWindowMode Mode, Vector2I Size)? _appliedWindow;
    private (GameWindowMode Mode, Vector2I Resolution)? _windowBeforeTrial;
    private bool _hasSetVsync;

    /// <summary>What the quality or the shadows ask of a scene's lights and surroundings changed.</summary>
    public event Action? GraphicsChanged;

    public ChoiceSetting<GameWindowMode> WindowMode => Loaded(_windowMode);

    /// <summary>How large the game's window is; fullscreen takes the whole screen whatever this says.</summary>
    public ChoiceSetting<Vector2I> Resolution => Loaded(_resolution);

    /// <summary>The most frames a second; 0 for no limit.</summary>
    public ChoiceSetting<int> FpsLimit => Loaded(_fpsLimit);

    public SwitchSetting Vsync => Loaded(_vsync);
    public ChoiceSetting<QualityPreset> Quality => Loaded(_quality);
    public ChoiceSetting<ShadowQuality> Shadows => Loaded(_shadows);
    public ChoiceSetting<AntiAliasing> AntiAliasing => Loaded(_antiAliasing);

    /// <summary>How many pixels the world is drawn with, of those the window has. The UI always has them all.</summary>
    public NumberSetting RenderScale => Loaded(_renderScale);

    /// <summary>The shadows drawn: the player's own choice, or what the quality brings.</summary>
    public ShadowQuality ShownShadows => ShadowsOf(Shadows.Value);

    /// <summary>Whether a trial changed the window.</summary>
    public bool IsWindowTried => _windowBeforeTrial is (GameWindowMode, Vector2I) before && WindowOf(before.Mode, before.Resolution) != WindowOf(_windowMode.Value, _resolution.Value);

    private static bool HasWindow => DisplayServer.GetName() != "headless" && !Engine.IsEditorHint();

    /// <summary>
    /// Applies changes from here on without writing them down, until <see cref="EndTrial"/>. A window the player can't see is then gone after a restart, too.
    /// </summary>
    public void BeginTrial() => _windowBeforeTrial ??= (WindowMode.Value, Resolution.Value);

    /// <summary>Writes down what changed since <see cref="BeginTrial"/>, after putting the window back as it was unless <paramref name="keepsWindow"/>.</summary>
    public void EndTrial(bool keepsWindow)
    {
        if (_windowBeforeTrial is not (GameWindowMode, Vector2I) before)
        {
            return;
        }

        if (!keepsWindow)
        {
            _windowMode.Value = before.Mode;
            _resolution.Value = before.Resolution;
        }

        _windowBeforeTrial = null;
        Save();
    }

    /// <summary>The sizes that fit on the screen the window is on.</summary>
    public static IReadOnlyList<Vector2I> ResolutionsOnScreen()
    {
        Vector2I screen = HasWindow ? DisplayServer.ScreenGetSize(DisplayServer.WindowGetCurrentScreen()) : _resolutions[^1];
        return Array.FindAll(_resolutions, size => (size.X <= screen.X && size.Y <= screen.Y) || size == _resolutions[0]);
    }

    /// <summary>What <paramref name="choice"/> comes down to with the quality set now.</summary>
    public ShadowQuality ShadowsOf(ShadowQuality choice) => choice != ShadowQuality.FromQuality ? choice : Quality.Value switch
    {
        QualityPreset.Low => ShadowQuality.Low,
        QualityPreset.High => ShadowQuality.High,
        _ => ShadowQuality.Medium
    };

    private void AddVideo()
    {
        Add(_windowMode, ApplyWindow);
        Add(_resolution, ApplyWindow);
        Add(_fpsLimit, ApplyFpsLimit);
        Add(_vsync, ApplyVsync);
        Add(_quality, ApplyGraphics);
        Add(_shadows, ApplyGraphics);
        Add(_antiAliasing, ApplyDrawing);
        Add(_renderScale, ApplyDrawing);
    }

    private void ReadOldFullscreen(ConfigFile file)
    {
        if (!file.HasSectionKey(SectionName, _windowMode.Key) && file.GetValue(SectionName, OldFullscreenKey, true) is { VariantType: Variant.Type.Bool } old)
        {
            _windowMode.Take(old.AsBool() ? GameWindowMode.Borderless : GameWindowMode.Windowed);
        }
    }

    private static (GameWindowMode Mode, Vector2I Size) WindowOf(GameWindowMode mode, Vector2I resolution) =>
        (mode, mode == GameWindowMode.Windowed ? resolution : Vector2I.Zero);

    /// <summary>Changes the window only when something else is wanted than last time, so that what the player did to it by other means stays when a scene opens.</summary>
    private void ApplyWindow()
    {
        (GameWindowMode Mode, Vector2I Size) wanted = WindowOf(_windowMode.Value, _resolution.Value);
        if (!HasWindow || wanted == _appliedWindow)
        {
            return;
        }

        _appliedWindow = wanted;
        DisplayServer.WindowMode mode = wanted.Mode switch
        {
            GameWindowMode.Windowed => DisplayServer.WindowMode.Windowed,
            GameWindowMode.Exclusive => DisplayServer.WindowMode.ExclusiveFullscreen,
            _ => DisplayServer.WindowMode.Fullscreen
        };
        if (DisplayServer.WindowGetMode() != mode)
        {
            DisplayServer.WindowSetMode(mode);
        }

        if (wanted.Mode == GameWindowMode.Windowed && DisplayServer.WindowGetSize() != wanted.Size)
        {
            Rect2I room = DisplayServer.ScreenGetUsableRect(DisplayServer.WindowGetCurrentScreen());
            var size = new Vector2I(Mathf.Min(wanted.Size.X, room.Size.X), Mathf.Min(wanted.Size.Y, room.Size.Y));
            DisplayServer.WindowSetSize(size);
            DisplayServer.WindowSetPosition(room.Position + ((room.Size - size) / 2));
        }
    }

    private void ApplyFpsLimit() => Engine.MaxFps = _fpsLimit.Value;

    /// <summary>Leaves Vsync alone until the player changed it, as Godot can be started without.</summary>
    private void ApplyVsync()
    {
        if (HasWindow && (_hasSetVsync || !_vsync.IsDefault))
        {
            _hasSetVsync = true;
            DisplayServer.WindowSetVsyncMode(_vsync.Value ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        }
    }

    private void ApplyGraphics() => GraphicsChanged?.Invoke();

    private void ApplyDrawing()
    {
        if (Root is not Window root)
        {
            return;
        }

        root.Msaa3D = _antiAliasing.Value switch
        {
            App.AntiAliasing.Msaa2 => Viewport.Msaa.Msaa2X,
            App.AntiAliasing.Msaa4 => Viewport.Msaa.Msaa4X,
            App.AntiAliasing.Msaa8 => Viewport.Msaa.Msaa8X,
            _ => Viewport.Msaa.Disabled
        };
        root.ScreenSpaceAA = _antiAliasing.Value == App.AntiAliasing.Fxaa ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        root.Scaling3DMode = _renderScale.Value < 1f ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        root.Scaling3DScale = _renderScale.Value;
    }
}

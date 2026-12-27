using System;
using Godot;
using NexusClash.Match;

namespace NexusClash.App;

/// <summary>
/// App-lifetime autoload storing player settings (master volume, UI scale, quality, fullscreen) the Host's last Match settings and their presets, the hints already shown and the player's key bindings,
/// persisted via Godot ConfigFile at user://settings.cfg.
/// </summary>
public sealed partial class GameSettings : Node
{
    public const string AutoloadName = "GameSettings";
    private const string DefaultSettingsPath = "user://settings.cfg";
    private const string SectionName = "settings";
    private const string MatchSettingsSectionName = "match_settings";

    public const string MasterVolumeKey = "master_volume";
    public const string UiScaleKey = "ui_scale";
    public const string QualityKey = "quality";
    public const string FullscreenKey = "fullscreen";

    public const float DefaultMasterVolume = 0.8f;
    public const float DefaultUiScale = 1.0f;
    public const float MinUiScale = 0.75f;
    public const float MaxUiScale = 1.5f;
    public const QualityPreset DefaultQuality = QualityPreset.Medium;
    public const bool DefaultFullscreen = true;

    private string _settingsPath = DefaultSettingsPath;
    private bool _loaded;
    private float _masterVolume = DefaultMasterVolume;
    private float _uiScale = DefaultUiScale;
    private QualityPreset _quality = DefaultQuality;
    private bool _fullscreen = DefaultFullscreen;
    private MatchSettings _matchSettings = MatchSettings.Default;
    private PresetLibrary _presets = PresetLibrary.BuiltIn;

    public event Action? Changed;
    public event Action<QualityPreset>? QualityChanged;

    public string SettingsPath => _settingsPath;

    public float MasterVolume
    {
        get { EnsureLoaded(); return _masterVolume; }
    }

    public float UiScale
    {
        get { EnsureLoaded(); return _uiScale; }
    }

    public QualityPreset Quality
    {
        get { EnsureLoaded(); return _quality; }
    }

    public bool Fullscreen
    {
        get { EnsureLoaded(); return _fullscreen; }
    }

    /// <summary>The Host's last Match settings, restored when Match setup opens.</summary>
    public MatchSettings MatchSettings
    {
        get { EnsureLoaded(); return _matchSettings; }
    }

    /// <summary>The built-in presets and the Host's own Map presets and Match presets, kept on this machine.</summary>
    public PresetLibrary Presets
    {
        get { EnsureLoaded(); return _presets; }
    }

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <summary>Resolves the app-lifetime GameSettings autoload from the active SceneTree.</summary>
    public static GameSettings? From(Node? context)
    {
        return AutoloadLookup.Find<GameSettings>(context);
    }

    /// <summary>
    /// Keeps the settings in the file at <paramref name="path"/> instead of the player's own (tool
    /// scenes and tests keep theirs apart); null or blank goes back to the player's. The file is read
    /// again on next use.
    /// </summary>
    public void UseSettingsPath(string? path)
    {
        _settingsPath = string.IsNullOrWhiteSpace(path) ? DefaultSettingsPath : path;
        _loaded = false;
    }

    public void Reload()
    {
        ConfigFile cfg = new();
        Error err = cfg.Load(_settingsPath);
        if (err == Error.Ok)
        {
            _masterVolume = Mathf.Clamp((float)cfg.GetValue(SectionName, MasterVolumeKey, DefaultMasterVolume), 0f, 1f);
            _uiScale = Mathf.Clamp((float)cfg.GetValue(SectionName, UiScaleKey, DefaultUiScale), MinUiScale, MaxUiScale);
            int savedQuality = (int)cfg.GetValue(SectionName, QualityKey, (int)DefaultQuality);
            _quality = Enum.IsDefined(typeof(QualityPreset), savedQuality) ? (QualityPreset)savedQuality : DefaultQuality;
            _fullscreen = (bool)cfg.GetValue(SectionName, FullscreenKey, DefaultFullscreen);
            _matchSettings = MatchSettings.ReadFrom(cfg, MatchSettingsSectionName);
            _presets = PresetLibrary.ReadFrom(cfg);
        }
        else
        {
            _masterVolume = DefaultMasterVolume;
            _uiScale = DefaultUiScale;
            _quality = DefaultQuality;
            _fullscreen = DefaultFullscreen;
            _matchSettings = MatchSettings.Default;
            _presets = PresetLibrary.BuiltIn;
        }

        ReadHints(cfg);
        ReadUsedCentres(cfg);
        _loaded = true;
        ReadBindings(cfg);
    }

    public void ApplyAll()
    {
        EnsureLoaded();
        ApplyVolume();
        ApplyUiScale();
        ApplyQuality();
        ApplyFullscreen();
    }

    public void SetMasterVolume(float volume)
    {
        EnsureLoaded();
        _masterVolume = Mathf.Clamp(volume, 0f, 1f);
        Save();
        ApplyVolume();
        Changed?.Invoke();
    }

    public void SetUiScale(float scale)
    {
        EnsureLoaded();
        _uiScale = Mathf.Clamp(scale, MinUiScale, MaxUiScale);
        Save();
        ApplyUiScale();
        Changed?.Invoke();
    }

    public void SetQuality(QualityPreset preset)
    {
        EnsureLoaded();
        _quality = preset;
        Save();
        ApplyQuality();
        Changed?.Invoke();
    }

    public void SetFullscreen(bool on)
    {
        EnsureLoaded();
        _fullscreen = on;
        Save();
        ApplyFullscreen();
        Changed?.Invoke();
    }

    /// <summary>
    /// Saves the Host's Match settings, all but the Map seed, which Match setup draws afresh each
    /// time it opens. Only the Host calls this.
    /// </summary>
    public void SetMatchSettings(MatchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        EnsureLoaded();
        // Preset names aren't saved either: Match setup works them out from the settings.
        _matchSettings = settings with
        {
            MapSeed = MatchSettings.Default.MapSeed,
            MapPresetName = string.Empty,
            MatchPresetName = string.Empty,
        };
        Save();
        Changed?.Invoke();
    }

    /// <summary>Saves the Host's Map presets and Match presets. Only the Host calls this.</summary>
    public void SetPresets(PresetLibrary library)
    {
        ArgumentNullException.ThrowIfNull(library);
        EnsureLoaded();
        _presets = library;
        Save();
        Changed?.Invoke();
    }

    public static int VolumePercent(float volume)
    {
        return Mathf.RoundToInt(Mathf.Clamp(volume, 0f, 1f) * 100f);
    }

    public static int UiScalePercent(float scale)
    {
        return Mathf.RoundToInt(Mathf.Clamp(scale, MinUiScale, MaxUiScale) * 100f);
    }

    private void Save()
    {
        ConfigFile cfg = new();
        cfg.SetValue(SectionName, MasterVolumeKey, _masterVolume);
        cfg.SetValue(SectionName, UiScaleKey, _uiScale);
        cfg.SetValue(SectionName, QualityKey, (int)_quality);
        cfg.SetValue(SectionName, FullscreenKey, _fullscreen);
        _matchSettings.WriteTo(cfg, MatchSettingsSectionName);
        _presets.WriteTo(cfg);
        WriteHints(cfg);
        WriteUsedCentres(cfg);
        _bindings.WriteTo(cfg, BindingsSectionName);
        cfg.Save(_settingsPath);
    }

    private void EnsureLoaded()
    {
        if (!_loaded)
        {
            Reload();
        }
    }

    private void ApplyVolume()
    {
        int masterIdx = AudioServer.GetBusIndex("Master");
        if (masterIdx < 0)
        {
            return;
        }

        if (_masterVolume <= 0.0001f)
        {
            AudioServer.SetBusMute(masterIdx, true);
        }
        else
        {
            AudioServer.SetBusMute(masterIdx, false);
            AudioServer.SetBusVolumeDb(masterIdx, Mathf.LinearToDb(_masterVolume));
        }
    }

    private void ApplyUiScale()
    {
        if (Engine.IsEditorHint())
        {
            return;
        }

        SceneTree? tree = IsInsideTree() ? GetTree() : Engine.GetMainLoop() as SceneTree;
        if (tree?.Root != null)
        {
            tree.Root.ContentScaleFactor = _uiScale;
        }
    }

    private void ApplyQuality()
    {
        QualityChanged?.Invoke(_quality);
    }

    private void ApplyFullscreen()
    {
        if (DisplayServer.GetName() == "headless" || Engine.IsEditorHint())
        {
            return;
        }

        DisplayServer.WindowMode targetMode = _fullscreen
            ? DisplayServer.WindowMode.Fullscreen
            : DisplayServer.WindowMode.Windowed;

        if (DisplayServer.WindowGetMode() != targetMode)
        {
            DisplayServer.WindowSetMode(targetMode);
        }
    }
}

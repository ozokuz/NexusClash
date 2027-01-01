using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Ui.Kit;

namespace NexusClash.App;

/// <summary>
/// App-lifetime autoload storing what the player set (<see cref="GameSetting"/>), the Host's last Match settings and their presets, the hints already shown, where the panels of the HUD stand, the Goods in the small Market, the player's key bindings and how they cast,
/// persisted via Godot ConfigFile at user://settings.cfg.
/// </summary>
public sealed partial class GameSettings : Node
{
    public const string AutoloadName = "GameSettings";
    private const string DefaultSettingsPath = "user://settings.cfg";
    private const string SectionName = "settings";
    private const string MatchSettingsSectionName = "match_settings";

    /// <summary>Every setting and what puts it into effect.</summary>
    private readonly List<(GameSetting Setting, Action? Apply)> _settings = [];
    private string _settingsPath = DefaultSettingsPath;
    private bool _loaded;
    private MatchSettings _matchSettings = MatchSettings.Default;
    private PresetLibrary _presets = PresetLibrary.BuiltIn;

    public GameSettings()
    {
        AddVideo();
        AddAudio();
        AddGame();
        AddCamera();
        AddQuickCast();
        _bindings.Changed += SaveBindings;
    }

    public event Action? Changed;

    public string SettingsPath => _settingsPath;

    private Window? Root => Engine.IsEditorHint() ? null : ((IsInsideTree() ? GetTree() : Engine.GetMainLoop()) as SceneTree)?.Root;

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
        // The first autoload, so that everything else finds the UI in its look.
        EnsureLoaded();
        ApplyLook();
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
        _windowBeforeTrial = null;
        ConfigFile cfg = new();
        Error err = cfg.Load(_settingsPath);
        if (err == Error.Ok)
        {
            _matchSettings = MatchSettings.ReadFrom(cfg, MatchSettingsSectionName);
            _presets = PresetLibrary.ReadFrom(cfg);
        }
        else
        {
            _matchSettings = MatchSettings.Default;
            _presets = PresetLibrary.BuiltIn;
        }

        foreach ((GameSetting setting, _) in _settings)
        {
            setting.ReadFrom(cfg, SectionName);
        }

        ReadOldFullscreen(cfg);
        _quickCasts.ReadOwn(cfg, QuickCastSectionName);
        ReadHints(cfg);
        ReadUsedCentres(cfg);
        ReadPanels(cfg);
        ReadStars(cfg);
        _loaded = true;
        ReadBindings(cfg);
    }

    public void ApplyAll()
    {
        EnsureLoaded();
        foreach (Action apply in _settings.Select(each => each.Apply).OfType<Action>().Distinct())
        {
            apply();
        }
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

    private void Add(GameSetting setting, Action? apply = null)
    {
        _settings.Add((setting, apply));
        setting.Changed += () =>
        {
            Save();
            apply?.Invoke();
            Changed?.Invoke();
        };
    }

    private void Save()
    {
        if (_windowBeforeTrial != null)
        {
            return;
        }

        ConfigFile cfg = new();
        foreach ((GameSetting setting, _) in _settings)
        {
            setting.WriteTo(cfg, SectionName);
        }

        _matchSettings.WriteTo(cfg, MatchSettingsSectionName);
        _presets.WriteTo(cfg);
        _quickCasts.WriteOwn(cfg, QuickCastSectionName);
        WriteHints(cfg);
        WriteUsedCentres(cfg);
        WritePanels(cfg);
        WriteStars(cfg);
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

    private T Loaded<T>(T setting) where T : GameSetting
    {
        EnsureLoaded();
        return setting;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Match;

/// <summary>
/// The Host's Map presets and Match presets: the built-in Map presets first, then the Host's own in
/// the order saved. Only Map presets are built in; the Match presets are all the Host's own. A library
/// is a value; every change returns a new library. Built-in presets can't be changed, renamed or deleted. Renaming a Map preset updates the Match presets that use it, and
/// deleting one falls them back to Standard. A Map preset names no
/// Environment: it is fitted to the one it is used in (<see cref="MatchSettings.Fit"/>). Stored on the Host's machine only
/// (<see cref="WriteTo"/>, <see cref="ReadFrom"/>).
/// </summary>
public sealed partial class PresetLibrary
{
    /// <summary>What the preset dropdowns show once the settings no longer match a saved preset.</summary>
    public const string CustomName = "Custom (unsaved)";


    /// <summary>The longest name a preset may have.</summary>
    public const int MaxNameLength = 32;

    private readonly MapPreset[] _maps;
    private readonly MatchPreset[] _matches;

    private PresetLibrary(IEnumerable<MapPreset> maps, IEnumerable<MatchPreset> matches)
    {
        this._maps = [.. maps];
        this._matches = [.. matches];
    }

    /// <summary>Only the built-in presets: the Map presets authored in match_rules.tres.</summary>
    public static PresetLibrary BuiltIn => new(MatchConfig.DefaultMapPresets(), []);

    /// <summary>
    /// The Standard Map preset: the first built-in, holding the default Map settings. Match presets
    /// whose Map preset is gone fall back to it.
    /// </summary>
    public MapPreset Standard => _maps[0];

    public IReadOnlyList<MapPreset> MapPresets => _maps;
    public IReadOnlyList<MatchPreset> MatchPresets => _matches;

    public MapPreset? FindMap(string name) => _maps.FirstOrDefault(p => SameName(p.Name, name));
    public MatchPreset? FindMatch(string name) => _matches.FirstOrDefault(p => SameName(p.Name, name));

    /// <summary>True for a saved preset the Host may rename or delete: one of their own.</summary>
    public bool CanEdit(PresetKind kind, string name) =>
        kind == PresetKind.Map ? FindMap(name) is { IsBuiltIn: false } : FindMatch(name) is { IsBuiltIn: false };

    /// <summary>
    /// Why <paramref name="name"/> can't name a new preset of <paramref name="kind"/>, or empty when
    /// it can. When <paramref name="renaming"/> names a preset, that preset's own name is allowed.
    /// </summary>
    public string NameProblem(PresetKind kind, string name, string? renaming = null)
    {
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return "Enter a name.";
        }

        if (trimmed.Length > MaxNameLength)
        {
            return $"Use at most {MaxNameLength} characters.";
        }

        if (SameName(trimmed, CustomName))
        {
            return "That name is reserved.";
        }

        IEnumerable<string> taken = kind == PresetKind.Map ? _maps.Select(p => p.Name) : _matches.Select(p => p.Name);
        if (taken.Any(n => SameName(n, trimmed) && (renaming == null || !SameName(n, renaming))))
        {
            return $"A {(kind == PresetKind.Map ? "Map" : "Match")} preset named \"{trimmed}\" already exists.";
        }

        return string.Empty;
    }

    /// <summary>Adds a custom Map preset holding <paramref name="map"/>.</summary>
    public PresetLibrary SaveMap(string name, MapSettings map)
    {
        ArgumentNullException.ThrowIfNull(map);
        string trimmed = RequireNewName(PresetKind.Map, name, renaming: null);
        return new PresetLibrary(_maps.Append(new MapPreset(trimmed, map, IsBuiltIn: false)), _matches);
    }

    /// <summary>
    /// Adds a custom Match preset holding the Match mode with its own settings, Environment, Starting resources, Deposit yield and Hidden map of
    /// <paramref name="settings"/> and its Map preset name, which must name a saved Map preset.
    /// </summary>
    public PresetLibrary SaveMatch(string name, MatchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string trimmed = RequireNewName(PresetKind.Match, name, renaming: null);
        MapPreset map = FindMap(settings.MapPresetName)
            ?? throw new InvalidOperationException("Save the Map settings as a Map preset first.");
        MatchPreset preset = new(trimmed, settings.Mode, settings.Environment, settings.PlayedStartingResources, settings.DepositYield, settings.HiddenMap, map.Name, IsBuiltIn: false) { Economy = settings.PlayedEconomy, Glades = settings.PlayedGlades, GladeDangers = settings.PlayedGladeDangers, Modifiers = settings.PlayedModifiers };
        return new PresetLibrary(_maps, _matches.Append(preset));
    }

    /// <summary>Renames a custom Map preset, and the Match presets that use it follow.</summary>
    public PresetLibrary RenameMap(string from, string to)
    {
        MapPreset preset = RequireCustomMap(from);
        string trimmed = RequireNewName(PresetKind.Map, to, renaming: preset.Name);
        return new PresetLibrary(
            _maps.Select(p => p == preset ? p with { Name = trimmed } : p),
            _matches.Select(p => SameName(p.MapPresetName, preset.Name) ? p with { MapPresetName = trimmed } : p));
    }

    /// <summary>Renames a custom Match preset.</summary>
    public PresetLibrary RenameMatch(string from, string to)
    {
        MatchPreset preset = RequireCustomMatch(from);
        string trimmed = RequireNewName(PresetKind.Match, to, renaming: preset.Name);
        return new PresetLibrary(_maps, _matches.Select(p => p == preset ? p with { Name = trimmed } : p));
    }

    /// <summary>The Match presets that use the Map preset <paramref name="mapName"/>, in order.</summary>
    public IReadOnlyList<string> MatchPresetsUsing(string mapName) =>
        [.. _matches.Where(p => SameName(p.MapPresetName, mapName)).Select(p => p.Name)];

    /// <summary>Deletes a custom Map preset; the Match presets that used it fall back to Standard.</summary>
    public PresetLibrary DeleteMap(string name)
    {
        MapPreset preset = RequireCustomMap(name);
        return new PresetLibrary(
            _maps.Where(p => p != preset),
            _matches.Select(p => SameName(p.MapPresetName, preset.Name) ? p with { MapPresetName = Standard.Name } : p));
    }

    /// <summary>Deletes a custom Match preset.</summary>
    public PresetLibrary DeleteMatch(string name)
    {
        MatchPreset preset = RequireCustomMatch(name);
        return new PresetLibrary(_maps, _matches.Where(p => p != preset));
    }

    /// <summary><paramref name="settings"/> with the Map settings of the Map preset <paramref name="name"/>, and the preset names to match.</summary>
    public MatchSettings ApplyMapPreset(MatchSettings settings, string name)
    {
        ArgumentNullException.ThrowIfNull(settings);
        MapPreset preset = FindMap(name) ?? throw new ArgumentException($"No Map preset named \"{name}\".", nameof(name));
        return WithPresetNames(settings with { Map = Fit(settings, preset), MapPresetName = preset.Name });
    }

    /// <summary><paramref name="settings"/> in <paramref name="environment"/>, with the Map settings fitted to it.</summary>
    public MatchSettings ApplyEnvironment(MatchSettings settings, DefinitionId environment)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Refit(settings with { Environment = environment });
    }

    /// <summary><paramref name="settings"/> in the Match mode <paramref name="mode"/>, with the Map settings fitted to it; unchanged when they are in it already.</summary>
    public MatchSettings ApplyMode(MatchSettings settings, DefinitionId mode)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (mode == settings.Mode)
        {
            return settings;
        }

        // Changed settings that still have the size the mode starts with get that of the other one, too.
        MatchSettings moved = settings with { Mode = mode };
        MapSettings from = settings.FitStandard(Standard.Map);
        MapSettings to = moved.FitStandard(Standard.Map);
        return Refit((settings.Map.Width, settings.Map.Depth) == (from.Width, from.Depth) ? moved with { Map = moved.Map with { Width = to.Width, Depth = to.Depth } } : moved);
    }

    /// <summary>
    /// <paramref name="moved"/>, just put in another Environment or Match mode, with the Map settings fitted to it: those
    /// of the Map preset they match, so that going there and back loses nothing, or else as they are.
    /// </summary>
    private MatchSettings Refit(MatchSettings moved) =>
        WithPresetNames(moved with { Map = FindMap(moved.MapPresetName) is { } named ? Fit(moved, named) : moved.Fit(moved.Map) });

    /// <summary>The Map settings of <paramref name="preset"/> for the Environment and Match mode of <paramref name="settings"/>. Only Standard has another size in some modes: the Host's own presets keep theirs.</summary>
    private MapSettings Fit(MatchSettings settings, MapPreset preset) => preset == Standard ? settings.FitStandard(preset.Map) : settings.Fit(preset.Map);

    /// <summary>
    /// <paramref name="settings"/> with everything the Match preset <paramref name="name"/> holds,
    /// including its Map preset's Map settings. Format, Seats, their Factions and the Map seed stay as they were.
    /// </summary>
    public MatchSettings ApplyMatchPreset(MatchSettings settings, string name)
    {
        ArgumentNullException.ThrowIfNull(settings);
        MatchPreset preset = FindMatch(name) ?? throw new ArgumentException($"No Match preset named \"{name}\".", nameof(name));
        MapPreset map = FindMap(preset.MapPresetName) ?? Standard;
        MatchSettings applied = settings with
        {
            Mode = preset.Mode,
            Environment = preset.Environment,
            StartingResources = preset.StartingResources,
            DepositYield = preset.DepositYield,
            HiddenMap = preset.HiddenMap,
            Economy = preset.Economy,
            Glades = preset.Glades,
            GladeDangers = preset.GladeDangers,
            Modifiers = preset.Modifiers,
            MapPresetName = map.Name,
            MatchPresetName = preset.Name,
        };
        return applied with { Map = Fit(applied, map) };
    }

    /// <summary>
    /// <paramref name="settings"/> with preset names that describe them: each name stays while its
    /// preset still matches the settings, an unmatched or unset name becomes the first matching
    /// preset, and <see cref="CustomName"/> when none matches.
    /// </summary>
    public MatchSettings WithPresetNames(MatchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        MapPreset? map = FindMap(settings.MapPresetName) is { } named && Fit(settings, named) == settings.Map
            ? named
            : _maps.FirstOrDefault(p => Fit(settings, p) == settings.Map);
        string mapName = map?.Name ?? CustomName;

        MatchPreset? match = FindMatch(settings.MatchPresetName) is { } chosen && Matches(chosen, settings, map)
            ? chosen
            : _matches.FirstOrDefault(p => Matches(p, settings, map));
        return settings with { MapPresetName = mapName, MatchPresetName = match?.Name ?? CustomName };
    }

    private static bool Matches(MatchPreset preset, MatchSettings settings, MapPreset? map) =>
        map != null
        && SameName(preset.MapPresetName, map.Name)
        && preset.Mode == settings.Mode
        && preset.Environment == settings.Environment
        && preset.StartingResources == settings.PlayedStartingResources
        && preset.DepositYield == settings.DepositYield
        && preset.HiddenMap == settings.HiddenMap
        && preset.Economy == settings.PlayedEconomy
        && preset.Glades == settings.PlayedGlades && preset.GladeDangers == settings.PlayedGladeDangers
        && preset.Modifiers.Equals(settings.PlayedModifiers);

    private string RequireNewName(PresetKind kind, string name, string? renaming)
    {
        string problem = NameProblem(kind, name, renaming);
        if (problem.Length > 0)
        {
            throw new InvalidOperationException(problem);
        }

        return name.Trim();
    }

    private MapPreset RequireCustomMap(string name) =>
        FindMap(name) is { IsBuiltIn: false } preset
            ? preset
            : throw new InvalidOperationException($"\"{name}\" is not a custom Map preset.");

    private MatchPreset RequireCustomMatch(string name) =>
        FindMatch(name) is { IsBuiltIn: false } preset
            ? preset
            : throw new InvalidOperationException($"\"{name}\" is not a custom Match preset.");

    private static bool SameName(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}

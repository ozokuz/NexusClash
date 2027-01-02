using System;
using Godot;

namespace NexusClash.Match;

/// <summary>
/// Stores the Host's own presets in a <see cref="ConfigFile"/>, one numbered section per preset.
/// Built-ins are never stored; an entry without a usable name is skipped, a bad value falls back
/// to its default and a Match preset whose Map preset is gone falls back to Standard.
/// </summary>
public sealed partial class PresetLibrary
{
    private const string MapSectionPrefix = "map_preset_";
    private const string MatchSectionPrefix = "match_preset_";
    private const string NameKey = "name";
    private const string StartingResourcesKey = "starting_resources";
    private const string DepositYieldKey = "deposit_yield";
    private const string HiddenMapKey = "hidden_map";
    private const string MapPresetKey = "map_preset";

    /// <summary>Stores the Host's own presets in <paramref name="file"/>.</summary>
    public void WriteTo(ConfigFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        int index = 0;
        foreach (MapPreset preset in _maps)
        {
            if (preset.IsBuiltIn)
            {
                continue;
            }

            string section = MapSectionPrefix + index++;
            file.SetValue(section, NameKey, preset.Name);
            MatchSettings.WriteMap(file, section, preset.Map);
        }

        index = 0;
        foreach (MatchPreset preset in _matches)
        {
            if (preset.IsBuiltIn)
            {
                continue;
            }

            string section = MatchSectionPrefix + index++;
            file.SetValue(section, NameKey, preset.Name);
            MatchSettings.WriteMode(file, section, preset.Mode);
            MatchSettings.WriteEnvironment(file, section, preset.Environment);
            file.SetValue(section, StartingResourcesKey, (int)preset.StartingResources);
            file.SetValue(section, DepositYieldKey, (int)preset.DepositYield);
            file.SetValue(section, HiddenMapKey, preset.HiddenMap);
            MatchSettings.WriteEconomy(file, section, preset.Economy);
            MatchSettings.WriteGlades(file, section, preset.Glades, preset.GladeDangers);
            MatchSettings.WriteModifiers(file, section, preset.Modifiers);
            file.SetValue(section, MapPresetKey, preset.MapPresetName);
        }
    }

    /// <summary>The built-ins plus the presets stored in <paramref name="file"/> by <see cref="WriteTo"/>.</summary>
    public static PresetLibrary ReadFrom(ConfigFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        PresetLibrary library = BuiltIn;
        for (int i = 0; file.HasSection(MapSectionPrefix + i); i++)
        {
            string section = MapSectionPrefix + i;
            string name = ReadString(file, section, NameKey);
            if (library.NameProblem(PresetKind.Map, name).Length == 0)
            {
                library = library.SaveMap(name, MatchSettings.ReadMap(file, section));
            }
        }

        for (int i = 0; file.HasSection(MatchSectionPrefix + i); i++)
        {
            string section = MatchSectionPrefix + i;
            string name = ReadString(file, section, NameKey);
            if (library.NameProblem(PresetKind.Match, name).Length > 0)
            {
                continue;
            }

            string mapName = library.FindMap(ReadString(file, section, MapPresetKey))?.Name ?? library.Standard.Name;
            MatchSettings settings = new(
                ReadLevel(file, section, StartingResourcesKey, StartingResourcesLevel.Standard),
                ReadLevel(file, section, DepositYieldKey, DepositYieldLevel.Standard))
            {
                Mode = MatchSettings.ReadMode(file, section),
                Environment = MatchSettings.ReadEnvironment(file, section),
                HiddenMap = file.GetValue(section, HiddenMapKey, false) is { VariantType: Variant.Type.Bool } hidden && hidden.AsBool(),
                Economy = MatchSettings.ReadEconomy(file, section),
                Glades = MatchSettings.ReadGlades(file, section),
                GladeDangers = MatchSettings.ReadGladeDangers(file, section),
                Modifiers = MatchSettings.ReadModifiers(file, section),
                MapPresetName = mapName,
            };
            library = library.SaveMatch(name, settings);
        }

        return library;
    }

    private static string ReadString(ConfigFile file, string section, string key)
    {
        Variant value = file.GetValue(section, key, string.Empty);
        return value.VariantType == Variant.Type.String ? value.AsString() : string.Empty;
    }

    private static T ReadLevel<T>(ConfigFile file, string section, string key, T fallback) where T : struct, Enum
    {
        Variant value = file.GetValue(section, key, -1);
        return value.VariantType == Variant.Type.Int && MatchSettings.TryReadLevel(value.AsInt32(), out T level) ? level : fallback;
    }
}

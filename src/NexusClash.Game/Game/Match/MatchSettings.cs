using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Factions;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.Match;

/// <summary>
/// The Host's Match settings: Match mode, Environment, Format, Seats, their Factions and Bot characters, economy options, Hidden map, the Map settings and the Map seed.
/// Applied to a <see cref="MatchConfig"/> built from the match rules, equally for both sides.
/// </summary>
/// <param name="Map">
/// The Shape, size, Elevation and Cluster rules of the generated Map. Supplying it never loads the
/// match rules; the constructor without it takes the Standard Map preset's (authored in match_rules.tres).
/// </param>
public sealed partial record MatchSettings(
    StartingResourcesLevel StartingResources,
    DepositYieldLevel DepositYield,
    MapSettings Map)
{
    /// <summary>These options on the Standard Map preset's Map settings (authored in match_rules.tres).</summary>
    public MatchSettings(
        StartingResourcesLevel startingResources,
        DepositYieldLevel depositYield)
        : this(startingResources, depositYield, MatchConfig.DefaultMapPresets()[0].Map)
    {
    }

    /// <summary>The selected Map preset name shown in Match setup.</summary>
    public string MapPresetName { get; init; } = string.Empty;

    /// <summary>The selected Match preset name shown in Match setup.</summary>
    public string MatchPresetName { get; init; } = string.Empty;

    /// <summary>
    /// 1v1 with the Host against a Bot and every option on its middle level, on the Standard Map
    /// preset's Map settings (authored in match_rules.tres).
    /// </summary>
    public static MatchSettings Default => new(
        StartingResourcesLevel.Standard,
        DepositYieldLevel.Standard);

    /// <summary>The Match mode of settings that name none, such as those saved before there were Match modes.</summary>
    public static readonly DefinitionId ShortCombat = new("short_combat");

    /// <summary>The Match mode the match is played in, by id.</summary>
    public DefinitionId Mode { get; init; } = ShortCombat;

    /// <summary>The Match mode <paramref name="saved"/> names if Match setup offers it, or else Short Combat.</summary>
    internal static DefinitionId OfferedOrShortCombat(string saved)
    {
        foreach (MatchModeDefinition mode in MatchConfig.OfferedModes)
        {
            if (mode.Id == saved)
            {
                return new DefinitionId(saved);
            }
        }

        return ShortCombat;
    }

    /// <summary>The Environment of settings that name none, such as those saved before there were Environments.</summary>
    public static readonly DefinitionId ForestWorld = new("forest_world");

    /// <summary>The Environment the match is played in, by id.</summary>
    public DefinitionId Environment { get; init; } = ForestWorld;

    /// <summary><paramref name="map"/>, such as a Map preset's, for these settings' Environment and Match mode (<see cref="EnvironmentRecord.Fit"/>).</summary>
    public MapSettings Fit(MapSettings map) => MatchConfig.FindEnvironment(Environment)?.ToRecord().Fit(map, Mode) ?? map;

    /// <summary><paramref name="standard"/>, the Standard Map preset's settings, as <see cref="Fit"/> has them, and as large as a Standard Map is in these settings' Match mode (<see cref="MatchModeDefinition.StandardMapSide"/>).</summary>
    public MapSettings FitStandard(MapSettings standard)
    {
        ArgumentNullException.ThrowIfNull(standard);
        int side = MatchConfig.FindMode(Mode)?.StandardMapSide ?? 0;
        return Fit(side > 0 ? standard with { Width = side, Depth = side } : standard);
    }

    /// <summary>How many Sides the match has and how they form Teams.</summary>
    public MatchFormat Format { get; init; } = MatchFormat.OneVsOne;

    /// <summary>Who holds each Side's Seat: the Host, a Guest or a Bot.</summary>
    public MatchSeats Seats { get; init; } = MatchSeats.HostVsBot;

    /// <summary>
    /// The Faction each Seat's Side plays, by id in Seat order. A Seat past its end plays the default
    /// Faction, so it is empty until the Host picks one.
    /// </summary>
    public ValueList<DefinitionId> Factions { get; init; } = [];

    /// <summary>The Faction <paramref name="side"/>'s Seat plays; null while it is left at the default one.</summary>
    public DefinitionId? FactionOf(SideId side) => (int)side < Factions.Count ? Factions[(int)side] : null;

    /// <summary>These settings with <paramref name="side"/>'s Seat playing <paramref name="faction"/>; Seats before it with none named get <paramref name="defaultFaction"/>.</summary>
    public MatchSettings WithFaction(SideId side, DefinitionId faction, DefinitionId defaultFaction)
    {
        List<DefinitionId> factions = [.. Factions];
        while (factions.Count <= (int)side)
        {
            factions.Add(defaultFaction);
        }

        factions[(int)side] = faction;
        return this with { Factions = [.. factions] };
    }

    /// <summary>The first Faction these settings name that this build doesn't have, or null.</summary>
    public DefinitionId? FindUnknownFaction()
    {
        foreach (DefinitionId faction in Factions)
        {
            if (!MatchConfig.IsAvailableFaction(faction))
            {
                return faction;
            }
        }

        return null;
    }

    /// <summary>Hidden map: Match setup keeps the Map preview from both players; the Map seed stays visible.</summary>
    public bool HiddenMap { get; init; }

    /// <summary>
    /// The Map seed: with the Map settings it decides the whole Map. Not saved with the settings;
    /// Match setup draws a fresh one each time it opens (<see cref="WithFreshMapSeed"/>).
    /// </summary>
    public int MapSeed { get; init; }

    /// <summary>These settings with a newly drawn Map seed.</summary>
    public MatchSettings WithFreshMapSeed()
    {
        return this with { MapSeed = (int)(System.Random.Shared.NextInt64() & int.MaxValue) };
    }

    /// <summary>Overwrites the settings-driven fields of <paramref name="config"/> from <paramref name="rules"/>.</summary>
    public void ApplyTo(MatchConfig config, MatchRulesResource rules)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(rules);

        config.Mode = Mode;
        config.Environment = Environment;
        config.StartingResourcesMultiplier = rules.GetStartingResourcesMultiplier(PlayedStartingResources);
        config.DepositYieldMultiplier = rules.GetDepositYieldMultiplier(DepositYield);
        config.Economy = PlayedEconomy;
        config.Glades = PlayedGlades;
        config.GladeDangers = PlayedGladeDangers;
        config.Modifiers = PlayedModifiers;
        config.MapSettings = Map;
        config.MapSeed = MapSeed;
        config.Format = Format;
        config.Seats = Seats;
        var factions = new DefinitionId[Seats.Count];
        for (int i = 0; i < factions.Length; i++)
        {
            factions[i] = FactionOf((SideId)i) ?? config.Factions[0].Id;
        }

        config.SideFactions = factions;
        config.Characters = WithCharactersDrawn().Characters;
    }

    /// <summary>Stores these settings in <paramref name="section"/> of <paramref name="file"/>.</summary>
    public void WriteTo(ConfigFile file, string section)
    {
        ArgumentNullException.ThrowIfNull(file);
        WriteMode(file, section, Mode);
        WriteEnvironment(file, section, Environment);
        file.SetValue(section, FormatKey, (int)Format);
        file.SetValue(section, SeatsKey, Array.ConvertAll(Seats.ToArray(), occupant => (int)occupant));
        file.SetValue(section, FactionsKey, Array.ConvertAll<DefinitionId, string>([.. Factions], faction => faction.Value));
        WriteCharacters(file, section, Characters);
        file.SetValue(section, StartingResourcesKey, (int)StartingResources);
        file.SetValue(section, DepositYieldKey, (int)DepositYield);
        file.SetValue(section, HiddenMapKey, HiddenMap);
        WriteEconomy(file, section, Economy);
        WriteGlades(file, section, Glades, GladeDangers);
        WriteModifiers(file, section, Modifiers);
        WriteMap(file, section, Map);
    }

    /// <summary>
    /// Reads settings saved by <see cref="WriteTo"/>; any missing or invalid value falls back to its default. Those from before fills, which hold the Standard Map
    /// as it was in every Match mode then, get the Standard Map of theirs.
    /// </summary>
    public static MatchSettings ReadFrom(ConfigFile file, string section)
    {
        ArgumentNullException.ThrowIfNull(file);
        MatchFormat format = ReadLevel(file, section, FormatKey, MatchFormat.OneVsOne);
        DefinitionId mode = ReadMode(file, section);
        MatchSettings read = new(
            ReadLevel(file, section, StartingResourcesKey, Default.StartingResources),
            ReadLevel(file, section, DepositYieldKey, Default.DepositYield))
        {
            Mode = mode,
            Environment = ReadEnvironment(file, section),
            Format = format,
            Seats = ReadSeats(file, section, format),
            Factions = ReadFactions(file, section, format),
            Characters = ReadCharacters(file, section, format, mode),
            HiddenMap = ReadBool(file, section, HiddenMapKey, Default.HiddenMap),
            Economy = ReadEconomy(file, section),
            Glades = ReadGlades(file, section),
            GladeDangers = ReadGladeDangers(file, section),
            Modifiers = ReadModifiers(file, section),
        };
        MapSettings map = read.Fit(ReadMap(file, section));
        return read with { Map = !file.HasSectionKey(section, MapFillDensityKey) && map == read.Fit(Default.Map) ? read.FitStandard(Default.Map) : map };
    }

    /// <summary>Stores the Map settings alone in <paramref name="section"/> of <paramref name="file"/>.</summary>
    internal static void WriteMap(ConfigFile file, string section, MapSettings map)
    {
        file.SetValue(section, MapShapeKey, (int)map.Shape);
        file.SetValue(section, MapWidthKey, map.Width);
        file.SetValue(section, MapDepthKey, map.Depth);
        foreach (ClusterCount clusters in map.Clusters)
        {
            file.SetValue(section, MapClustersKey(clusters.Good), clusters.Count);
        }

        file.SetValue(section, MapStarterClustersPerSideKey, map.StarterClustersPerSide);
        file.SetValue(section, MapClusterSpreadKey, map.ClusterSpread);
        file.SetValue(section, MapPreferHighGroundKey, map.PreferHighGround);
        file.SetValue(section, MapElevationLevelsKey, map.ElevationLevels);
        file.SetValue(section, MapElevationCoverageKey, map.ElevationCoverage);
        file.SetValue(section, MapObstacleDensityKey, map.ObstacleDensity);
        file.SetValue(section, MapObstacleBiasKey, map.ObstacleBias);
        file.SetValue(section, MapFillDensityKey, (int?)map.FillDensity ?? -1);
    }

    /// <summary>
    /// Reads Map settings saved by <see cref="WriteMap"/>; any missing or invalid value falls back to its
    /// default. Only the saved Cluster counts are listed, whichever Environment they are from: <see cref="Fit"/> adds the others.
    /// </summary>
    internal static MapSettings ReadMap(ConfigFile file, string section)
    {
        MapSettings fallback = Default.Map;
        return new MapSettings(
            ReadLevel(file, section, MapShapeKey, fallback.Shape),
            ReadInt(file, section, MapWidthKey, fallback.Width),
            ReadInt(file, section, MapDepthKey, fallback.Depth))
        {
            Clusters = [.. GoodCatalog.All.Where(good => ReadInt(file, section, MapClustersKey(good), -1) >= 0).Select(good => new ClusterCount(good, ReadInt(file, section, MapClustersKey(good), 0)))],
            StarterClustersPerSide = ReadInt(file, section, MapStarterClustersPerSideKey, fallback.StarterClustersPerSide),
            ClusterSpread = ReadFloat(file, section, MapClusterSpreadKey, fallback.ClusterSpread),
            PreferHighGround = ReadBool(file, section, MapPreferHighGroundKey, fallback.PreferHighGround),
            ElevationLevels = ReadInt(file, section, MapElevationLevelsKey, fallback.ElevationLevels),
            ElevationCoverage = ReadInt(file, section, MapElevationCoverageKey, fallback.ElevationCoverage),
            ObstacleDensity = ReadInt(file, section, MapObstacleDensityKey, fallback.ObstacleDensity),
            ObstacleBias = ReadInt(file, section, MapObstacleBiasKey, fallback.ObstacleBias),
            FillDensity = TryReadLevel(ReadInt(file, section, MapFillDensityKey, -1), out FillDensity density) ? density : null,
        };
    }

    private const string ModeKey = "match_mode";
    private const string EnvironmentKey = "environment";
    private const string FormatKey = "format";
    private const string SeatsKey = "seats";
    private const string FactionsKey = "factions";
    // Settings saved before Format and Seats held a Mode instead: 0 Solo, 1 LAN.
    private const string LegacyModeKey = "mode";
    private const string StartingResourcesKey = "starting_resources";
    private const string DepositYieldKey = "deposit_yield";
    private const string HiddenMapKey = "hidden_map";
    private const string MapShapeKey = "map_shape";
    private const string MapWidthKey = "map_width";
    private const string MapDepthKey = "map_depth";
    private const string MapStarterClustersPerSideKey = "map_starter_clusters_per_side";
    private const string MapClusterSpreadKey = "map_cluster_spread";
    private const string MapPreferHighGroundKey = "map_prefer_high_ground";
    private const string MapElevationLevelsKey = "map_elevation_levels";
    private const string MapElevationCoverageKey = "map_elevation_coverage";
    private const string MapObstacleDensityKey = "map_obstacle_density";
    private const string MapObstacleBiasKey = "map_obstacle_bias";
    private const string MapFillDensityKey = "map_fill_density";

    /// <summary>The key of one Raw resource's Cluster count, such as <c>map_wood_clusters</c>.</summary>
    private static string MapClustersKey(DefinitionId good) => $"map_{good}_clusters";

    /// <summary>
    /// Reads the Seats saved by <see cref="WriteTo"/>, or derives them from a saved Mode; Seats that
    /// don't fit <paramref name="format"/> or can't start a match fall back to its default Seats.
    /// </summary>
    private static MatchSeats ReadSeats(ConfigFile file, string section, MatchFormat format)
    {
        var fallback = MatchSeats.DefaultFor(format);
        if (!file.HasSectionKey(section, SeatsKey))
        {
            bool lan = format == MatchFormat.OneVsOne && ReadInt(file, section, LegacyModeKey, 0) == 1;
            return lan ? MatchSeats.HostVsGuest : fallback;
        }

        Variant value = file.GetValue(section, SeatsKey);
        if (value.VariantType != Variant.Type.PackedInt32Array)
        {
            return fallback;
        }

        int[] raw = value.AsInt32Array();
        if (raw.Length != MatchFormats.SideCount(format))
        {
            return fallback;
        }

        var occupants = new SeatOccupant[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            if (!TryReadLevel(raw[i], out occupants[i]))
            {
                return fallback;
            }
        }

        var seats = MatchSeats.Of(occupants);
        return seats.Problem.Length == 0 ? seats : fallback;
    }

    /// <summary>
    /// Reads the Factions saved by <see cref="WriteTo"/>: one this build doesn't have becomes the
    /// default Faction, and those past <paramref name="format"/>'s Seats are dropped.
    /// </summary>
    private static ValueList<DefinitionId> ReadFactions(ConfigFile file, string section, MatchFormat format)
    {
        if (!file.HasSectionKey(section, FactionsKey))
        {
            return [];
        }

        Variant value = file.GetValue(section, FactionsKey);
        if (value.VariantType != Variant.Type.PackedStringArray)
        {
            return [];
        }

        string[] saved = value.AsStringArray();
        var factions = new DefinitionId[Math.Min(saved.Length, MatchFormats.SideCount(format))];
        for (int i = 0; i < factions.Length; i++)
        {
            string id = saved[i];
            foreach (FactionDefinition available in MatchConfig.AvailableFactions)
            {
                if (available.Id == id)
                {
                    factions[i] = new DefinitionId(id);
                }
            }

            if (factions[i] == default)
            {
                factions[i] = new DefinitionId(MatchConfig.AvailableFactions[0].Id);
            }
        }

        return [.. factions];
    }

    /// <summary>Stores <paramref name="mode"/> in <paramref name="section"/> of <paramref name="file"/>, for <see cref="ReadMode"/>.</summary>
    internal static void WriteMode(ConfigFile file, string section, DefinitionId mode) => file.SetValue(section, ModeKey, mode.Value);

    /// <summary>Reads a saved Match mode: Short Combat when there is none, or one Match setup doesn't offer.</summary>
    internal static DefinitionId ReadMode(ConfigFile file, string section) =>
        OfferedOrShortCombat(file.GetValue(section, ModeKey, string.Empty) is { VariantType: Variant.Type.String } saved ? saved.AsString() : string.Empty);

    /// <summary>Stores <paramref name="environment"/> in <paramref name="section"/> of <paramref name="file"/>, for <see cref="ReadEnvironment"/>.</summary>
    internal static void WriteEnvironment(ConfigFile file, string section, DefinitionId environment) => file.SetValue(section, EnvironmentKey, environment.Value);

    /// <summary>Reads a saved Environment: the Forest World when there is none, or one this build doesn't have.</summary>
    internal static DefinitionId ReadEnvironment(ConfigFile file, string section)
    {
        Variant saved = file.GetValue(section, EnvironmentKey, string.Empty);
        foreach (EnvironmentDefinition environment in MatchConfig.AvailableEnvironments)
        {
            if (saved.VariantType == Variant.Type.String && environment.Id == saved.AsString())
            {
                return new DefinitionId(environment.Id);
            }
        }

        return ForestWorld;
    }

    private static int ReadInt(ConfigFile file, string section, string key, int fallback)
    {
        if (!file.HasSectionKey(section, key))
        {
            return fallback;
        }

        Variant value = file.GetValue(section, key);
        return value.VariantType == Variant.Type.Int ? value.AsInt32() : fallback;
    }

    private static float ReadFloat(ConfigFile file, string section, string key, float fallback)
    {
        if (!file.HasSectionKey(section, key))
        {
            return fallback;
        }

        Variant value = file.GetValue(section, key);
        return value.VariantType is Variant.Type.Float or Variant.Type.Int ? value.AsSingle() : fallback;
    }

    private static bool ReadBool(ConfigFile file, string section, string key, bool fallback)
    {
        if (!file.HasSectionKey(section, key))
        {
            return fallback;
        }

        Variant value = file.GetValue(section, key);
        return value.VariantType == Variant.Type.Bool ? value.AsBool() : fallback;
    }

    private static T ReadLevel<T>(ConfigFile file, string section, string key, T fallback) where T : struct, Enum
    {
        if (!file.HasSectionKey(section, key))
        {
            return fallback;
        }

        Variant value = file.GetValue(section, key);
        if (value.VariantType != Variant.Type.Int)
        {
            return fallback;
        }

        return TryReadLevel(value.AsInt32(), out T level) ? level : fallback;
    }

    /// <summary>Turns a stored or received number back into a level; false when no level has that value.</summary>
    public static bool TryReadLevel<T>(int raw, out T level) where T : struct, Enum
    {
        level = default;
        if (!Enum.IsDefined(typeof(T), raw))
        {
            return false;
        }

        level = (T)Enum.ToObject(typeof(T), raw);
        return true;
    }

    /// <summary>Multiplies and rounds down, ignoring float noise just below a whole number.</summary>
    internal static int Scale(int amount, float multiplier)
    {
        return (int)Math.Floor(amount * (double)multiplier + 1e-4);
    }
}

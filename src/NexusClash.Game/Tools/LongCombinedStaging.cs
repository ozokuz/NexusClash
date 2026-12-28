using System;
using Godot;
using NexusClash.App;
using NexusClash.World;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Tools;

/// <summary>What the shots of Long Combined share: the match they are taken in, and which way is into the Map from the HQ.</summary>
internal static class LongCombinedStaging
{
    private const int MapSeed = 4242;

    public static readonly DefinitionId Mode = new("long_combined");

    public static readonly DefinitionId MineralPlanet = new("mineral_planet");

    /// <summary>Long Combined on the one Map all its shots are taken on, in the Forest World or on the Mineral Planet.</summary>
    public static MatchSettings SettingsFor(bool onMineralPlanet)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, Mode) with { MapSeed = MapSeed };
        return onMineralPlanet ? settings with { Environment = MineralPlanet } : settings;
    }

    /// <summary>Has the next match scene play <paramref name="settings"/>, on a Map that <paramref name="change"/> alters.</summary>
    public static void Play(MatchSettings settings, Func<MapSettings, MapSettings>? change = null)
    {
        MapSettings map = settings.Fit(settings.Map);
        SceneRoutes.UseMatchSettings(settings with { Map = change?.Invoke(map) ?? map });
    }

    /// <summary>Open ground, where no Deposit stands in a road's way.</summary>
    public static MapSettings WithoutDeposits(MapSettings map) => map with { Clusters = [], StarterClustersPerSide = 0, ObstacleDensity = 0 };

    /// <summary>1 or -1 along X and Z: from the player's HQ into the Map.</summary>
    public static Vector3 InwardFromHq(ArenaBuildResult arena)
    {
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        return new Vector3(hq.X < 0f ? 1f : -1f, 0f, hq.Z < 0f ? 1f : -1f);
    }

    /// <summary><see cref="InwardFromHq"/>, with the trees or the rock taken away from where a shot stands its buildings.</summary>
    public static Vector3 ClearInwardFromHq(ArenaBuildResult arena)
    {
        Vector3 inward = InwardFromHq(arena);
        MatchStaging.ClearGround(arena.MatchController, arena.PlayerHq.GlobalPosition + (inward * 12f), 20f);
        return inward;
    }
}

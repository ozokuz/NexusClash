using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Test-project autoload that gives Controls the game's Theme and installs the per-process Map and
/// base navmesh caches for Godot tests. Godot applies <c>gui/theme/custom</c> only at engine start,
/// before gdUnit4 mounts the game, so the test runtime has no project theme. The buses of the game's sounds are the same case.
/// </summary>
public sealed partial class GameThemeInstaller : Node
{
    private static readonly Dictionary<(MapSettings Settings, int Seed, MapGenerationRules Rules), MapGenerationResult> _mapCache = [];
    private static readonly ConditionalWeakTable<MapTerrain, DotRecastPathfinder> _pathfinderCache = new();

    public override void _EnterTree()
    {
        InstallTestCaches();
        AudioServer.SetBusLayout(GD.Load<AudioBusLayout>(GameProjectSettings.Get("audio/buses/default_bus_layout").AsString()));

        Theme gameTheme = GameProjectSettings.LoadTheme();
        UiTheme.Show(UiLook.Shown);
        Theme defaultTheme = ThemeDB.GetDefaultTheme();
        defaultTheme.MergeWith(gameTheme);
        if (gameTheme.HasDefaultFont())
        {
            defaultTheme.DefaultFont = gameTheme.DefaultFont;
        }

        if (gameTheme.HasDefaultFontSize())
        {
            defaultTheme.DefaultFontSize = gameTheme.DefaultFontSize;
        }

        if (gameTheme.HasDefaultBaseScale())
        {
            defaultTheme.DefaultBaseScale = gameTheme.DefaultBaseScale;
        }
    }

    private static void InstallTestCaches()
    {
        ArenaBuilder.MapGeneratorOverride = static (settings, seed, rules) =>
        {
            (MapSettings, int, MapGenerationRules) key = (settings, seed, rules);
            if (!_mapCache.TryGetValue(key, out MapGenerationResult? cached))
            {
                cached = MapGenerator.Generate(settings, seed, rules);
                _mapCache[key] = cached;
            }

            return cached;
        };

        MatchController.PathfinderFactoryOverride = static terrain =>
        {
            DotRecastPathfinder basePathfinder = _pathfinderCache.GetValue(terrain, static t => new DotRecastPathfinder(t));
            return basePathfinder.Clone();
        };
    }
}

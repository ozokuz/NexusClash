using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;
using NexusClash.World.Environments;

namespace NexusClash.Tools;

/// <summary>A match for a shot or a measurement, in a world with its dense fill or without any.</summary>
internal static class FillStaging
{
    private const int MapSeed = 309841;
    private const int LargestSide = 192;

    /// <summary>Opens a match of Bots under <paramref name="parent"/>, on a Standard Map or the largest, with the world's fill or on open ground.</summary>
    public static NavSceneRoot Open(Node parent, DefinitionId world, bool isLargest, bool isFilled)
    {
        if (!isFilled)
        {
            MatchRulesResource rules = MatchConfig.LoadDefaultRules();
            rules.EnvironmentCatalog = new EnvironmentCatalogResource { Environments = [.. rules.EnvironmentCatalog!.Environments.Select(WithoutFills)] };
        }

        MatchFormat format = isLargest ? MatchFormat.FreeForAllFour : MatchFormat.OneVsOne;
        MatchSettings settings = MatchSettings.Default with { Environment = world, Format = format, MapSeed = MapSeed };
        settings = PresetLibrary.BuiltIn.ApplyMapPreset(settings with { Seats = MatchSeats.DefaultFor(format) }, isLargest ? "Highlands" : "Standard");
        settings = PresetLibrary.BuiltIn.ApplyMode(settings, new DefinitionId(isLargest ? "long_combined" : "short_combat"));
        MapSettings map = settings.Fit(settings.Map);
        map = isLargest ? settings.Fit(map with { Width = LargestSide, Depth = LargestSide }) : map;
        settings = settings with { Map = map with { FillDensity = isFilled ? FillDensity.Dense : null } };
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.UseMatchSettings(settings);
        SceneRoutes.EventSeed = 1;

        var scene = NavSceneRoot.Instantiate();
        parent.AddChild(scene);
        return scene;
    }

    private static EnvironmentDefinition WithoutFills(EnvironmentDefinition world)
    {
        var open = (EnvironmentDefinition)world.Duplicate();
        open.Fills = [];
        open.Places = [];
        open.Modes = [.. world.Modes.Select(mode => (EnvironmentModeDefinition)mode.Duplicate())];
        foreach (EnvironmentModeDefinition mode in open.Modes)
        {
            mode.Fills = [];
            mode.Places = [];
        }

        return open;
    }
}

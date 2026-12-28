using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>A match for a shot or a measurement, in a world as shipped or with its dense fill, which the Mineral Planet doesn't list yet (<see cref="FillSwitch"/>).</summary>
internal static class FillStaging
{
    private const int MapSeed = 309841;
    private const int LargestSide = 192;

    /// <summary>Opens a match of Bots under <paramref name="parent"/>, on a Standard Map or the largest, with the world's fill if wanted.</summary>
    public static NavSceneRoot Open(Node parent, DefinitionId world, bool isLargest, bool isFilled)
    {
        FillSwitch.IsOn = isFilled;
        MatchFormat format = isLargest ? MatchFormat.FreeForAllFour : MatchFormat.OneVsOne;
        MatchSettings settings = MatchSettings.Default with { Environment = world, Format = format, MapSeed = MapSeed };
        settings = PresetLibrary.BuiltIn.ApplyMapPreset(settings with { Seats = MatchSeats.DefaultFor(format) }, isLargest ? "Highlands" : "Standard");
        settings = PresetLibrary.BuiltIn.ApplyMode(settings, new DefinitionId(isLargest ? "long_combined" : "short_combat"));
        MapSettings map = settings.Fit(settings.Map);
        settings = settings with { Map = isLargest ? settings.Fit(map with { Width = LargestSide, Depth = LargestSide }) : map };
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.UseMatchSettings(settings);
        SceneRoutes.EventSeed = 1;

        var scene = NavSceneRoot.Instantiate();
        parent.AddChild(scene);
        return scene;
    }
}

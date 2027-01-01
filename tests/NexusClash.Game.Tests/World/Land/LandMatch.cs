using System;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tests.Shared;

namespace NexusClash.Tests.World.Land;

/// <summary>A match on a Map with much Obstacle cover, for tests of its land.</summary>
internal static class LandMatch
{
    /// <param name="host">What the match is in, to be cleaned up after the test.</param>
    public static MatchController Start(out Node3D host, int seed = 4242, string world = "forest_world", string mode = "long_combined", string? faction = null)
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = seed }, new DefinitionId(mode)) with { Environment = new DefinitionId(world) };
        if (faction != null)
        {
            settings = settings with { Factions = [new DefinitionId(faction), new DefinitionId(faction)] };
        }

        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { ObstacleDensity = 70 } });
        MatchController match = UiTestHelper.CreateMatchScene(out host).MatchController;
        match.SetBotEnabled(false);
        match.RunTicks(1);
        return match;
    }

    /// <summary>The node in <paramref name="host"/> that has the name of its class.</summary>
    public static T Find<T>(Node host)
        where T : Node => host.FindChild(typeof(T).Name, owned: false) as T ?? throw new InvalidOperationException($"There is no {typeof(T).Name}.");

    public static Vector2 Flat(System.Numerics.Vector3 point) => new(point.X, point.Z);
}

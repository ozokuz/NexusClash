using System;
using System.Threading;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World;

/// <summary>
/// Generates Maps and keeps the last one: a match then begins on the Map that Match setup has just shown, and Restart on the one that was played, without seconds of generating it again. A Map is
/// never written to, so any number of matches may share it.
/// </summary>
internal static class LastMap
{
    private sealed record Kept(MapSettings Settings, int Seed, MapGenerationRules Rules, Lazy<MapGenerationResult> Result);

    private static readonly Lock _gate = new();
    private static Kept? _kept;

    /// <summary>True when <see cref="Generate"/> has the Map of these at hand.</summary>
    public static bool Has(MapSettings settings, int seed, MapGenerationRules rules)
    {
        lock (_gate)
        {
            return _kept is { Result.IsValueCreated: true } kept && kept.Seed == seed && kept.Settings == settings && kept.Rules == rules;
        }
    }

    /// <summary>The Map of <paramref name="settings"/>, <paramref name="seed"/> and <paramref name="rules"/>. Whoever asks for the one that is being generated on another thread waits for it.</summary>
    public static MapGenerationResult Generate(MapSettings settings, int seed, MapGenerationRules rules)
    {
        Kept kept;
        lock (_gate)
        {
            if (_kept == null || _kept.Seed != seed || _kept.Settings != settings || _kept.Rules != rules)
            {
                _kept = new Kept(settings, seed, rules, new Lazy<MapGenerationResult>(() => MapGenerator.Generate(settings, seed, rules)));
            }

            kept = _kept;
        }

        return kept.Result.Value;
    }
}

using System;
using System.Linq;
using System.Collections.Immutable;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Generates a Map from Map settings and a Map seed (ADR 0008). Each attempt runs the stages in
/// order on a <see cref="MapDraft"/> and then the fairness checks; a failed attempt re-rolls with
/// a seed derived from the Map seed, until the retry budget runs out. Every random draw comes
/// from the attempt's <see cref="MapRandom"/>, so the same seed and settings give the same Map.
/// </summary>
public static class MapGenerator
{
    /// <summary>
    /// Bumped whenever a change makes a seed produce a different Map. Host and Guest must run the
    /// same version; the LAN handshake check (#110) compares it.
    /// </summary>
    public const int Version = 10;

    /// <summary>A generator stage. Returns false with a reason when this attempt can't continue.</summary>
    public delegate bool Stage(MapDraft draft, MapRandom random, out MapFailure failure);

    /// <summary>
    /// Stages after the outline, in order. <see cref="MapElevation"/> raises Elevation levels and
    /// Ramps, and <see cref="ReachableGround"/> cuts out any pocket a Unit can't walk to, before
    /// <see cref="HqPlacement"/>; Obstacles go after it so they can keep clear of the
    /// HQs and Ramps and refresh the HQ distance fields before <see cref="ClusterPlacement"/>. Places that are kept free
    /// for something are taken before both and measured again after them.
    /// </summary>
    private static readonly ImmutableArray<Stage> _stages =
    [
        MapElevation.TryRaise,
        ReachableGround.TryTrim,
        HqPlacement.TryPlace,
        PlaceReservation.TryPlace,
        ObstaclePlacement.TryPlace,
        ClusterPlacement.TryPlace,
        PlaceReservation.TryKeep,
        ClosedRamp.TryClose
    ];

    /// <summary>How many tries a Map gets to have enough closed places, when nothing else is wrong with it.</summary>
    private const int TriesForClosed = 3;

    public static MapGenerationResult Generate(MapSettings settings, int seed, MapGenerationRules rules)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(rules);

        string rulesProblem = rules.Problem();
        if (rulesProblem.Length > 0)
        {
            return MapGenerationResult.Failure(rulesProblem, 0);
        }

        if (!AreSettingsInRange(settings, rules, out MapFailure rangeFailure))
        {
            return MapGenerationResult.Failure(rangeFailure, 0);
        }

        MapFailure lastFailure = MapFailure.None;
        (GeneratedMap Map, PlaceShortage Shortage)? best = null;

        // A try that finds no room for closed places ends early, so half as many again cost little.
        int budget = SimMath.Max(1, rules.Reserved.Any(places => places.IsClosed) ? rules.RetryBudget * 3 / 2 : rules.RetryBudget);
        for (int attempt = 0; attempt < budget; attempt++)
        {
            MapRandom random = new(MapRandom.DeriveAttemptSeed(seed, attempt));
            GeneratedMap? map = TryAttempt(settings, seed, attempt, budget, rules, random, out PlaceShortage shortage, out lastFailure);
            if (map != null && (best == null || shortage < best.Value.Shortage))
            {
                best = (map, shortage);
            }

            // A Map with too few places kept free is good enough once half the tries are used up; one with none is only when all are. Closed places are worth a few tries more, and those that matter most three quarters of them.
            if (best is { } found && (found.Shortage == PlaceShortage.None || (found.Shortage == PlaceShortage.Closed && attempt + 1 >= TriesForClosed)
                || (found.Shortage == PlaceShortage.FirstClosed && (attempt + 1) * 4 >= budget * 3) || (found.Shortage == PlaceShortage.Some && (attempt + 1) * 2 >= rules.RetryBudget)))
            {
                break;
            }
        }

        if (best is null or { Shortage: PlaceShortage.All } && rules.Reserved.Any(places => places.IsClosed))
        {
            // A Map never fails for what only makes it richer, nor is it left without any ground that has to be free.
            MapGenerationResult open = Generate(settings, seed, rules with { Reserved = [.. rules.Reserved.Where(places => !places.IsClosed)] });
            if (best == null || open.Map?.Reserved.Count > 0)
            {
                return open;
            }
        }

        if (best != null)
        {
            return MapGenerationResult.Success(best.Value.Map, best.Value.Map.Attempt + 1);
        }

        return MapGenerationResult.Failure(lastFailure with { Reason = $"No valid Map in {budget} tries. {lastFailure.Reason}" }, budget);
    }

    private static GeneratedMap? TryAttempt(
        MapSettings settings,
        int seed,
        int attempt,
        int budget,
        MapGenerationRules rules,
        MapRandom random,
        out PlaceShortage shortage,
        out MapFailure failure)
    {
        MapDraft draft = new(settings, rules, MapOutline.Rasterize(settings, rules, random))
        {
            // All of them in the first quarter of the tries, two thirds of the ground in the next, a third in the next, and then none.
            ClosedPerMille = 1000 * SimMath.Max(0, 3 - (attempt * 4 / budget)) / 3,
            NeedsClosed = (attempt + 1) * 4 < budget * 3,
        };
        shortage = PlaceShortage.None;
        foreach (Stage stage in _stages)
        {
            if (!stage(draft, random, out failure))
            {
                return null;
            }
        }

        FairnessReport fairness = MapFairness.Evaluate(draft);
        failure = fairness.Failure;
        if (!fairness.Passed)
        {
            return null;
        }

        shortage = draft.Shortage;
        return new GeneratedMap(
            settings,
            seed,
            attempt,
            draft.Terrain,
            draft.HqPosition(SideId.Cyan),
            draft.HqPosition(SideId.Orange),
            draft.Clusters,
            fairness,
            draft.Obstacles,
            draft.Sides.Skip(2).Select(draft.HqPosition).ToArray(),
            [.. draft.Reserved]);
    }

    private static bool AreSettingsInRange(MapSettings settings, MapGenerationRules rules, out MapFailure failure)
    {
        if (!Enum.IsDefined(settings.Shape))
        {
            failure = $"Unknown Map shape {(int)settings.Shape}.";
            return false;
        }

        int depth = settings.EffectiveDepth;
        if (settings.Width < rules.MinMapSide || settings.Width > rules.MaxMapSide
            || depth < rules.MinMapSide || depth > rules.MaxMapSide)
        {
            failure = $"Width and Depth must be between {rules.MinMapSide} and {rules.MaxMapSide} m.";
            return false;
        }

        string sizeProblem = rules.SizeProblem(settings);
        if (sizeProblem.Length > 0)
        {
            failure = sizeProblem;
            return false;
        }

        if (settings.ObstacleDensity is < 0 or > 100 || settings.ObstacleBias is < 0 or > 100)
        {
            failure = "Obstacle density and bias must be between 0 and 100.";
            return false;
        }

        if (settings.StarterClustersPerSide < 0 || settings.Clusters.Any(clusters => clusters.Count < 0))
        {
            failure = "Cluster counts and Starter Clusters per side must not be negative.";
            return false;
        }

        foreach (ClusterCount clusters in settings.Clusters)
        {
            if (clusters.Count > 0 && !rules.RawResources.Any(resource => resource.Good == clusters.Good))
            {
                failure = $"The Map settings ask for Clusters of \"{clusters.Good}\", which is not a Raw resource.";
                return false;
            }
        }

        int requiredStarters = settings.StarterClustersPerSide * rules.HqCount;
        RawResourceRules? tooFew = rules.RawResources.FirstOrDefault(
            resource => resource.FormsStarterClusters && settings.ClustersOf(resource.Good) < requiredStarters);
        if (tooFew != null)
        {
            failure = new RawResourceFailure(RawResourceFailureKind.TooFewClusters, tooFew.Good, requiredStarters, settings.StarterClustersPerSide);
            return false;
        }

        if (float.IsNaN(settings.ClusterSpread) || float.IsInfinity(settings.ClusterSpread)
            || settings.ClusterSpread < 0f || settings.ClusterSpread > 1f)
        {
            failure = "Cluster Spread must be between 0 and 1.";
            return false;
        }

        if (settings.ElevationLevels < 0 || settings.ElevationLevels > rules.MaxElevationLevels)
        {
            failure = $"Elevation levels must be between Flat and {rules.MaxElevationLevels}.";
            return false;
        }

        if (settings.ElevationCoverage < 0 || settings.ElevationCoverage > rules.MaxElevationCoverage)
        {
            failure = $"Elevation coverage must be between 0 and {rules.MaxElevationCoverage}%.";
            return false;
        }

        failure = MapFailure.None;
        return true;
    }
}

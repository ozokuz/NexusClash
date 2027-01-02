using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;
using NexusClash.Simulation.Definitions;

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
    public const int Version = 13;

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
        TimedLand.TryShape,
        ReachableGround.TryTrim,
        TryPlaceHqs,
        ChannelLand.TryPart,
        MiddleRoomRules.TryTake,
        ObstaclePlacement.TryPlace,
        ClusterPlacement.TryPlace,
        TimedLand.TrySink,
        PlaceReservation.TryKeep,
        MiddleRoomRules.TryKeep,
        ClosedRamp.TryClose
    ];

    /// <summary>How many tries are made at the same time once the first was not good enough.</summary>
    private const int TriesAtOnce = 4;

    /// <summary>Places the HQs and takes the places that are kept free. Where the same hills leave no fair room it moves the HQs, which costs far less than another Map.</summary>
    private static bool TryPlaceHqs(MapDraft draft, MapRandom random, out MapFailure failure)
    {
        (int Missing, int[] Hqs, ReservedPlace[] Places)? best = null;
        failure = MapFailure.None;
        for (int tries = draft.NeedsClosed ? draft.Rules.ClosedSiteTries : 1; tries > 0; tries--)
        {
            draft.ReleaseAll();
            if (!HqPlacement.TryPlace(draft, random, out failure))
            {
                break;
            }

            if (draft.NeedsClosed && !MapFairness.HasFairRoom(draft))
            {
                failure = MapFairness.UnfairRoom;
                continue;
            }

            if (PlaceReservation.TryPlace(draft, random, out failure) && (best == null || draft.MissingPlaces < best.Value.Missing))
            {
                if (draft.MissingPlaces == 0)
                {
                    return true;
                }

                best = (draft.MissingPlaces, [.. draft.HqCells], [.. draft.Reserved]);
            }
        }

        if (best is not { } found)
        {
            return false;
        }

        draft.SetHqs(found.Hqs);
        draft.ReleaseAll();
        draft.Reserve(found.Places);
        failure = MapFailure.None;
        return true;
    }

    public static MapGenerationResult Generate(MapSettings settings, int seed, MapGenerationRules rules) => Generate(settings, seed, rules, TriesAtOnce);

    /// <summary><see cref="Generate(MapSettings, int, MapGenerationRules)"/> with as many tries at the same time as asked for. How many only changes how long it takes, never the Map.</summary>
    internal static MapGenerationResult Generate(MapSettings settings, int seed, MapGenerationRules rules, int triesAtOnce) => Generate(settings, seed, rules, triesAtOnce, isLastResort: false);

    /// <param name="isLastResort">True when no try found room for the closed places that <paramref name="rules"/> had: each has the wide hills and the open middle from the start.</param>
    private static MapGenerationResult Generate(MapSettings settings, int seed, MapGenerationRules rules, int triesAtOnce, bool isLastResort)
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

        // A try that finds no room for closed places ends early, so half as many again cost little.
        int budget = SimMath.Max(1, rules.Reserved.Any(places => places.IsClosed) ? rules.RetryBudget * 3 / 2 : rules.RetryBudget);
        int most = budget;
        List<Attempt> tries = [];

        // A Map on which no fill is fair to everybody, or with a single Ramp to an HQ, is as good as one that failed. The next best takes its place, and there are more tries to find it.
        (GeneratedMap Map, PlaceShortage Shortage)? best = ChooseBest();
        for (int maps = 1; rules.Fill is FillRecord fill && best is { } bare; maps++)
        {
            MapDraft draft = tries[bare.Map.Attempt].Draft!;
            if (FillPlacement.TryLay(draft, fill, seed, bare.Map.Attempt, out lastFailure) is GeneratedFill laid)
            {
                best = (bare.Map.With(FillGroups.Among(draft, laid, rules.FillGroups, rules.Water, seed, bare.Map.Attempt)), bare.Shortage);
                break;
            }

            tries[bare.Map.Attempt] = new Attempt(null, PlaceShortage.None, lastFailure);
            most = budget * rules.TriesWithFill;
            best = maps < rules.FillLayout.MostMaps ? ChooseBest() : null;
        }

        if (best is null or { Shortage: PlaceShortage.All } && rules.Reserved.Any(places => places.IsClosed))
        {
            // A Map never fails for what only makes it richer, nor is it left without any ground that has to be free.
            MapGenerationResult open = Generate(settings, seed, rules with { Reserved = [.. rules.Reserved.Where(places => !places.IsClosed)] }, triesAtOnce, isLastResort: true);
            if (best == null || open.Map?.Reserved.Any(place => !rules.Reserved.Any(places => places.IsLast && places.Use == place.Use)) == true)
            {
                return open;
            }
        }

        if (best != null)
        {
            return MapGenerationResult.Success(best.Value.Map, best.Value.Map.Attempt + 1);
        }

        return MapGenerationResult.Failure(lastFailure with { Reason = $"No valid Map in {most} tries. {lastFailure.Reason}" }, most);

        (GeneratedMap Map, PlaceShortage Shortage)? ChooseBest()
        {
            (GeneratedMap Map, PlaceShortage Shortage)? best = null;
            for (int attempt = 0; attempt < most; attempt++)
            {
                if (attempt == tries.Count)
                {
                    // The first one is often good enough. After it several are made at once, and still judged one after the other, so how many a machine makes changes no Map.
                    var more = new Attempt[attempt == 0 ? 1 : SimMath.Min(triesAtOnce, most - attempt)];
                    Parallel.For(0, more.Length, i => more[i] = TryAttempt(settings, seed, attempt + i, budget, rules, isLastResort));
                    tries.AddRange(more);
                }

                (GeneratedMap? map, PlaceShortage shortage, lastFailure, _) = tries[attempt];
                if (map != null && (best == null || shortage < best.Value.Shortage))
                {
                    best = (map, shortage);
                }

                // A Map with too few places kept free is good enough once half the tries are used up; one with none is only when all are. Closed places are worth a few tries more, and those that matter most three quarters of them.
                if (best is { } found && (found.Shortage == PlaceShortage.None || (found.Shortage == PlaceShortage.Closed && attempt + 1 >= rules.ClosedTries)
                    || (found.Shortage == PlaceShortage.FirstClosed && (attempt + 1) * 4 >= budget * 3) || (found.Shortage == PlaceShortage.Some && (attempt + 1) * 2 >= rules.RetryBudget)))
                {
                    break;
                }
            }

            return best;
        }
    }

    /// <summary>What one try made: a Map and how far it falls short of its places, or why there is none.</summary>
    private readonly record struct Attempt(GeneratedMap? Map, PlaceShortage Shortage, MapFailure Failure, MapDraft? Draft = null);

    private static Attempt TryAttempt(MapSettings settings, int seed, int attempt, int budget, MapGenerationRules rules, bool isLastResort)
    {
        MapRandom random = new(MapRandom.DeriveAttemptSeed(seed, attempt));
        bool hasClosed = rules.Reserved.Any(places => places.IsClosed);
        int calm = isLastResort ? rules.MostWiderHills : hasClosed ? SimMath.Min(rules.MostWiderHills, attempt / rules.ClosedTries) : 0;
        MapSettings grown = rules.Grown(settings);
        rules = rules.TimedLand?.Land is TimedLandRecord land ? rules with { StarterClusterMaxDistance = land.StarterClusterMaxDistance } : rules;
        MapDraft draft = new(grown, rules, MapOutline.Rasterize(grown, rules, random))
        {
            // All of them in the first quarter of the tries, two thirds of the ground in the next, and then a third.
            ClosedPerMille = 1000 * SimMath.Max(1, 3 - (attempt * 4 / budget)) / 3,
            NeedsClosed = hasClosed,
            HillPercent = 100 + (rules.WiderHillsPercent * calm),
            OpenMiddle = calm > 0 ? rules.OpenMiddleRadius : 0f,
        };
        foreach (Stage stage in _stages)
        {
            if (!stage(draft, random, out MapFailure failure))
            {
                return new Attempt(null, PlaceShortage.None, failure);
            }
        }

        FairnessReport fairness = MapFairness.Evaluate(draft);
        if (!fairness.Passed)
        {
            return new Attempt(null, PlaceShortage.None, fairness.Failure);
        }

        if (TimedLandFairness.Judge(draft) is { IsNone: false } unfair)
        {
            return new Attempt(null, PlaceShortage.None, unfair);
        }

        PlaceReservation.PlaceLast(draft);
        GeneratedMap map = new(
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
        return new Attempt(map, draft.Shortage, MapFailure.None, rules.Fill == null ? null : draft);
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
            if (clusters.Count > 0 && !(rules.Fill is { ReplacesClusters: true } fill && fill.Good == clusters.Good) && !rules.RawResources.Any(resource => resource.Good == clusters.Good))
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

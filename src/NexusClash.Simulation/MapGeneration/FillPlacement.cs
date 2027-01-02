using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Lays the fill of an Environment over a Map where everything else stands (<see cref="FillLayoutRules"/>): it keeps clearings, two winding ways between neighbouring HQs, paths and meadows open, covers as much of the
/// rest as the density asks for or as there is room for, and closes every gap somebody could walk through, but for the thin parts. It moves nothing, and a Map without a fill never comes here.
/// </summary>
internal static class FillPlacement
{
    /// <summary>Keeps the draws of a fill apart from those that made the Map under it.</summary>
    private const int Salt = 0x46696C6C;

    /// <summary>By how many metres the clearing of an HQ grows or shrinks after a try that wasn't fair. It is a step of the search, and no tuning.</summary>
    private const float ClearingStep = 1.5f;

    /// <summary>How much more easily something grows round an HQ after a try that had nothing there, in shares of the whole range of the country. It is a step of the search, and no tuning.</summary>
    private const float LeanStep = 0.6f;

    /// <summary>How often the first woods of the HQs with the most are cut back.</summary>
    private const int Cuts = 4;

    /// <summary>How often the ways to the places of the Map are opened where the fill made them too long. Each time it covers other ground, which may stand in another way.</summary>
    private const int Openings = 3;

    /// <summary>The same on a Map with channels: nothing may stand in those, so the rest stands closer together and is more often in the way again.</summary>
    private const int OpeningsBesideChannels = 8;

    /// <summary>The fill of <paramref name="draft"/>, or null with a reason when no try is fair to everybody.</summary>
    public static GeneratedFill? TryLay(MapDraft draft, FillRecord fill, int seed, int attempt, out MapFailure failure)
    {
        int draws = draft.Rules.FillLayout.Draws;
        FillGround ground = new(draft);
        using CancellationTokenSource enough = new();
        var others = new Task<(GeneratedFill? Laid, MapFailure Failure)>[SimMath.Max(0, draws - 1)];

        // The first draw is mostly fair at once. When it isn't, the others begin beside it: each only reads the Map, and they are still judged one after the other, so that changes no Map.
        (GeneratedFill? Laid, MapFailure Failure) result = Draw(0, BeginOthers);
        for (int draw = 1; draw < draws && result.Laid == null && result.Failure != FillPlot.NoTwoWays; draw++)
        {
            BeginOthers();
            result = others[draw - 1].GetAwaiter().GetResult();
        }

        // Nothing may still read the Map when it goes on to the next step.
        enough.Cancel();
        Task.WaitAll([.. others.Where(other => other != null)]);
        failure = result.Failure;
        return result.Laid;

        void BeginOthers()
        {
            for (int i = 0; i < others.Length; i++)
            {
                int draw = i + 1;
                others[i] ??= Task.Run(() => Draw(draw, () => { }));
            }
        }

        (GeneratedFill? Laid, MapFailure Failure) Draw(int draw, Action onUnfair)
        {
            int drawSeed = MapRandom.DeriveAttemptSeed(seed ^ Salt, (attempt * draws) + draw);
            return (TryDraw(draft, fill, ground, drawSeed, onUnfair, enough.Token, out MapFailure failed), failed);
        }
    }

    /// <summary>Lays the fill with the same draws until it is fair, and evens out what differed between the HQs each time.</summary>
    /// <param name="onUnfair">Called before each try after the first.</param>
    /// <param name="enough">Set once another draw has been taken, and nobody asks for the result of this one.</param>
    private static GeneratedFill? TryDraw(MapDraft draft, FillRecord fill, FillGround ground, int seed, Action onUnfair, CancellationToken enough, out MapFailure failure)
    {
        FillLayoutRules layout = draft.Rules.FillLayout;
        FillDensity density = draft.Settings.FillDensity ?? fill.UsualDensity;
        float[] clearings = [.. draft.Sides.Select(_ => layout.HqClearing)];
        float[] leanings = new float[draft.Sides.Count];
        FillPlot? plot = null;
        failure = MapFailure.None;
        for (int tries = 0; tries < layout.TriesPerDraw && !enough.IsCancellationRequested; tries++)
        {
            if (tries > 0)
            {
                onUnfair();
            }

            if (plot == null)
            {
                plot = new FillPlot(draft, fill, density, ground, new MapRandom(seed));
                if (!plot.TryKeepOpen(clearings, out failure))
                {
                    return null;
                }
            }
            else
            {
                plot.Restart();
            }

            plot.Cover(fill.At(density).SharePercent, clearings, leanings);
            plot.Plant();
            int openings = draft.Rules.TimedLand?.Land.Channels == null ? Openings : OpeningsBesideChannels;
            for (int again = 0; again < openings && !enough.IsCancellationRequested && plot.OpenLongWays(); again++)
            {
                plot.Cover(fill.At(density).SharePercent, clearings, leanings);
                plot.Plant();
            }

            if (!plot.IsJoined())
            {
                failure = "What covers the Map closes something off.";
                return null;
            }

            var measured = Measures.Of(draft, plot);
            if (!MapFairness.WithinShare([.. measured.Room], draft.Rules.BuildableAreaTolerance))
            {
                Even(measured.Room, clearings, layout);
                plot = null;
                failure = MapFairness.UnfairRoom;
                continue;
            }

            if (!fill.IsGathered)
            {
                return plot.Finish();
            }

            failure = new RawResourceFailure(RawResourceFailureKind.UnfairDistance, fill.Good);
            bool isLast = tries + 1 == layout.TriesPerDraw;
            if (measured.InReach.Min() < layout.FirstWoodPieces && !isLast)
            {
                for (int i = 0; i < leanings.Length; i++)
                {
                    leanings[i] += SimMath.Max(0f, LeanStep * (layout.FirstWoodPieces - measured.InReach[i]) / layout.FirstWoodPieces);
                }

                continue;
            }

            for (int cuts = 0; cuts < Cuts && !MapFairness.WithinShare([.. measured.InReach], layout.FirstWoodTolerance); cuts++)
            {
                int most = (int)(measured.InReach.Min() / (1f - layout.FirstWoodTolerance));
                for (int i = 0; i < measured.InReach.Length; i++)
                {
                    if (measured.InReach[i] > most)
                    {
                        plot.CutBack(draft.HqPosition(draft.Sides[i]), measured.Walks[i], most);
                    }
                }

                measured = Measures.Of(draft, plot);
            }

            return MapFairness.WithinShare([.. measured.InReach], layout.FirstWoodTolerance) && MapFairness.WithinShare([.. measured.Room], draft.Rules.BuildableAreaTolerance) && plot.IsJoined()
                && AreAsNear(measured.FirstPiece) && AreAsNear(measured.NearestPiece) ? plot.Finish() : null;
        }

        return null;

        bool AreAsNear(float[] metres) => metres.Max() - metres.Min() <= draft.Rules.NearestGoodTolerance;
    }

    /// <summary>What has to be about the same for every HQ, in Seat order: the cells to build on near it, the metres to the first piece, on foot and in a straight line, and how many pieces the best first Resource Station has in reach.</summary>
    private sealed record Measures(float[] Room, float[] FirstPiece, float[] NearestPiece, float[] InReach, GroundDistanceField[] Walks)
    {
        public static Measures Of(MapDraft draft, FillPlot plot)
        {
            MapTerrain terrain = draft.Terrain;
            GroundRect[] pieces = [.. plot.Footprints()];
            int[] fromPiece = ChamferDistance.From(terrain.CellsX, terrain.CellsZ, plot.IsPlanted, borderIsSource: false);
            int sides = draft.Sides.Count;
            Measures measured = new(new float[sides], new float[sides], new float[sides], new float[sides], new GroundDistanceField[sides]);
            for (int i = 0; i < sides; i++)
            {
                SideId side = draft.Sides[i];
                var walk = GroundDistanceField.From(terrain, draft.HqCell(side), [.. MapFairness.SolidFootprints(draft, side), .. pieces]);
                measured.Walks[i] = walk;
                measured.Room[i] = MapFairness.CountBuildableCells(draft, side, walk, cell => fromPiece[cell] > GroundDistanceField.StraightCost);
                measured.FirstPiece[i] = plot.WayToFirstPiece(draft.HqPosition(side), walk);
                measured.NearestPiece[i] = plot.DistanceToFirstPiece(draft.HqPosition(side));
                measured.InReach[i] = plot.MostInReach(draft.HqPosition(side), walk);
            }

            return measured;
        }
    }

    /// <summary>Widens the clearing of the HQ with the least room, and narrows that of the one with the most.</summary>
    private static void Even(float[] room, float[] clearings, FillLayoutRules layout)
    {
        int least = Array.IndexOf(room, room.Min());
        int most = Array.IndexOf(room, room.Max());
        clearings[least] = SimMath.Min(layout.HqClearing + layout.HqClearingSpread, clearings[least] + ClearingStep);
        clearings[most] = SimMath.Max(layout.HqClearing - layout.HqClearingSpread, clearings[most] - ClearingStep);
    }
}

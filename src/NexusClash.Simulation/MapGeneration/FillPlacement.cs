using System;
using System.Linq;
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

    /// <summary>The fill of <paramref name="draft"/>, or null with a reason when no try is fair to everybody.</summary>
    public static GeneratedFill? TryLay(MapDraft draft, FillRecord fill, int seed, int attempt, out MapFailure failure)
    {
        FillLayoutRules layout = draft.Rules.FillLayout;
        FillGround ground = new(draft);
        failure = MapFailure.None;
        for (int draw = 0; draw < layout.Draws; draw++)
        {
            int drawSeed = MapRandom.DeriveAttemptSeed(seed ^ Salt, (attempt * layout.Draws) + draw);
            if (TryDraw(draft, fill, ground, drawSeed, out failure) is GeneratedFill laid)
            {
                return laid;
            }

            if (failure == FillPlot.NoTwoWays)
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>Lays the fill with the same draws until it is fair, and evens out what differed between the HQs each time.</summary>
    private static GeneratedFill? TryDraw(MapDraft draft, FillRecord fill, FillGround ground, int seed, out MapFailure failure)
    {
        FillLayoutRules layout = draft.Rules.FillLayout;
        FillDensity density = draft.Settings.FillDensity ?? fill.UsualDensity;
        float[] clearings = [.. draft.Sides.Select(_ => layout.HqClearing)];
        float[] leanings = new float[draft.Sides.Count];
        FillPlot? plot = null;
        failure = MapFailure.None;
        for (int tries = 0; tries < layout.TriesPerDraw; tries++)
        {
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
            for (int again = 0; again < Openings && plot.OpenLongWays(); again++)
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

using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>Keeps the places of a Map as fair as they were before anything grew (<see cref="PlaceSetRules.UnfairPerMille"/>): a wood in the way of one Side alone would make its way far longer.</summary>
internal sealed partial class FillPlot
{
    /// <summary>By how many metres a piece counts as larger on each side, where two that touch have to be shut.</summary>
    private const float Seam = 0.1f;

    /// <summary>Opens the straight way to each place that what grows now has made too far for somebody, for the next <see cref="Cover"/>. False when there was nothing to do.</summary>
    public bool OpenLongWays()
    {
        // A corner on the edge between two pieces that touch counts as clear, though nobody walks between them: a little larger they shut it.
        Vector2 seam = new(Seam);
        GroundRect[] pieces = [.. Footprints().Select(piece => new GroundRect(piece.Position - seam, piece.Size + (2 * seam)))];
        GroundDistanceField[] walks = [.. _draft.Sides.Select(side => GroundDistanceField.From(_terrain, _draft.HqCell(side), [.. MapFairness.SolidFootprints(_draft, side), .. pieces]))];
        (SideId From, ReservedPlace To)[] tooLong = [.. _draft.Reserved.Where(place => place.Use != _draft.Rules.ClosedRamp?.Use).GroupBy(place => place.Set).SelectMany(set => LongWays([.. set], walks))];
        if (tooLong.Length == 0)
        {
            return false;
        }

        // The trees are gone from here on: only what stood before them is in the way.
        Restart();
        int[] even = [.. _ground.Clear.Select(isClear => isClear ? OpenPrice : Shut)];
        foreach ((SideId from, ReservedPlace to) in tooLong)
        {
            FillGround.Errand errand = new(to.Position, to.Size, _draft.Rules.InteractionReach, IsFaced: to.WayRound == 0f);
            List<int> way = Route(even, [CornerOf(_draft.HqPosition(from))], corner => IsThere(errand, corner));
            if (way.Count > 0)
            {
                Open(way);
            }
        }

        Remember();
        return true;
    }

    /// <summary>Who has further to a place of <paramref name="set"/> than its rules allow, beside the shortest way of all it has to match.</summary>
    private IEnumerable<(SideId From, ReservedPlace To)> LongWays(ReservedPlace[] set, GroundDistanceField[] walks)
    {
        int unfair = _draft.Rules.Reserved.First(rules => rules.Use == set[0].Use && rules.Sharing == set[0].Sharing).UnfairPerMille;
        (SideId From, ReservedPlace To, float Meters)[] ways =
        [
            .. from place in set
               from team in place.For.GroupBy(side => MatchFormats.TeamOf(_draft.Rules.Format, side))
               select team.Select(side => (side, place, walks[(int)side].ApproachMeters(place.Position, place.Size, _draft.Rules.InteractionReach))).MinBy(way => way.Item3),
        ];
        float most = ways.Min(way => way.Meters) * 1000f / (1000 - unfair);
        return ways.Where(way => way.Meters > most).Select(way => (way.From, way.To));
    }
}

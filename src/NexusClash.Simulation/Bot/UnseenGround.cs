using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>Looks for ground that nobody of a Team has seen, for those who are sent to find something.</summary>
internal static class UnseenGround
{
    /// <summary>How many cells lie between two points it asks about.</summary>
    private const int Step = 6;

    /// <summary>The unseen point with the least <paramref name="meters"/>, which are infinite for one that isn't wanted; null when there is none.</summary>
    public static Vector3? Nearest(Match match, SideId side, Func<Vector3, float> meters)
    {
        FogOfWar fog = match.Fog;
        if (!fog.Enabled)
        {
            return null;
        }

        IReadOnlyList<VisibilityState> cells = fog.TeamOf(side).Cells;
        Vector3? best = null;
        float least = float.PositiveInfinity;
        for (int z = Step / 2; z < fog.Height; z += Step)
        {
            for (int x = Step / 2; x < fog.Width; x += Step)
            {
                if (cells[fog.CellIndex(x, z)] != VisibilityState.Unexplored)
                {
                    continue;
                }

                Vector3 point = match.BuildGrid.CellCenter(x, z);
                float away = meters(point);
                if (away < least)
                {
                    (best, least) = (point, away);
                }
            }
        }

        return best;
    }

    /// <summary>The one nearest to <paramref name="from"/> that the Workers of a Bot can walk to as far as it knows.</summary>
    public static Vector3? Nearest(BotWorld w, Vector3 from, IReadOnlySet<Vector3>? except = null) => w.Hq is not { } hq ? null : Nearest(w.Match, w.Side, point =>
        except?.Contains(point) == true || float.IsInfinity(w.FromHq(hq, point)) ? float.PositiveInfinity : BotWorld.HorizontalDistance(from, point));
}

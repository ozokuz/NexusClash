using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>What single Choices ask of a crew beyond hands, time and Goods: to stay, to have nobody move, to wait for rain, to come from behind, or to go one at a time.</summary>
public sealed partial class Match
{
    /// <summary>True while the crew has something to do: for a Choice in the first part of a Storm only then, and for one that waits out a Storm only between them.</summary>
    private bool IsRightWeather(GladeChoiceRecord choice) => choice.StormSeconds == 0 ? !IsStormOn || !WaitsOutStorm(choice) : (_weather is { Phase: WeatherPhase.Storm } storm && TicksOf(WeatherPhase.Storm) - storm.TicksLeft <= TicksOf(choice.StormSeconds));

    /// <summary>True for a Choice that would be for nothing in a Storm, such as one that brings it on.</summary>
    private static bool WaitsOutStorm(GladeChoiceRecord choice) => choice.Effects.Any(effect => effect.WaitsOutStorm);

    /// <summary>True when somebody walks about in the open space of <paramref name="glade"/> who isn't one of its own.</summary>
    private bool IsAnybodyMovingIn(GladeState glade)
    {
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Mover.IsMoving && glade.Screen.IsInsideAt(unit.Position) && !IsCreature(unit))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when one can walk in from two places that aren't side by side, or when most of the Cover is gone.</summary>
    private static bool HasSecondLane(GladeState glade)
    {
        CoverScreen screen = glade.Screen;
        if (glade.Cuts.Count * 2 > Enumerable.Range(0, screen.Count).Count(screen.IsOfRing))
        {
            return true;
        }

        int ways = 0;
        HashSet<int> left = [.. glade.Cuts];
        foreach (int cut in glade.Cuts)
        {
            if (!left.Remove(cut))
            {
                continue;
            }

            (bool isOutside, bool isInside) = (false, false);
            Queue<int> next = new([cut]);
            while (next.TryDequeue(out int cell))
            {
                (int x, int z) = (cell % screen.Cells, cell / screen.Cells);
                foreach ((int X, int Z) beside in new[] { (x - 1, z), (x + 1, z), (x, z - 1), (x, z + 1) })
                {
                    int each = (beside.Z * screen.Cells) + beside.X;
                    bool isIn = beside.X >= 0 && beside.Z >= 0 && beside.X < screen.Cells && beside.Z < screen.Cells;
                    isInside |= isIn && screen.IsInside(each);
                    isOutside |= !isIn || (!screen.IsInside(each) && !screen.IsOfRing(each));
                    if (isIn && left.Remove(each))
                    {
                        next.Enqueue(each);
                    }
                }
            }

            ways += isOutside && isInside ? 1 : 0;
        }

        return ways >= 2;
    }
}

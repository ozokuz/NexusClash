using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Simulation.Glades;

/// <summary>The one straight way that can be made through a whole Glade, three cells wide: it runs to and from the middle of the Map. It follows from where the Glade is, so its sign, what stands inside and the match agree on it.</summary>
public readonly record struct GladeWay(Vector3 Position, int Cells)
{
    private const int HalfWidth = 1;

    /// <summary>True when it runs along X, false along Z.</summary>
    public bool RunsAlongX => SimMath.Abs(Position.X) >= SimMath.Abs(Position.Z);

    /// <summary>The middle one of its three rows of cells.</summary>
    private int Row => Cells / 2;

    /// <summary>The middle of the way where it is <paramref name="along"/> cells from the edge.</summary>
    public Vector3 At(int along)
    {
        float ahead = (along + 0.5f - (Cells * 0.5f)) * BuildGrid.CellSize;
        float aside = (Row + 0.5f - (Cells * 0.5f)) * BuildGrid.CellSize;
        return Position + (RunsAlongX ? new Vector3(ahead, 0f, aside) : new Vector3(aside, 0f, ahead));
    }

    /// <summary>All its cells of the Glade.</summary>
    internal IEnumerable<int> CellsOf()
    {
        for (int across = Row - HalfWidth; across <= Row + HalfWidth; across++)
        {
            for (int along = 0; along < Cells; along++)
            {
                yield return RunsAlongX ? (across * Cells) + along : (along * Cells) + across;
            }
        }
    }
}

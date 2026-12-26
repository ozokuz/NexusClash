using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>Where somebody opens the Cover of a Glade: the cells to take away, from the outside in, and how far that is.</summary>
internal sealed class GladeLane
{
    private int _next;
    private int _work;
    private bool _isPaid;
    private bool _goesOnAlone;

    private GladeLane()
    {
    }

    public GladeLane(SideId side, DefinitionId opening, IEnumerable<int> cells, bool isPaid)
    {
        Side = side;
        Opening = opening;
        Cells.AddRange(cells);
        _isPaid = isPaid;
    }

    /// <summary>Whose Workers began it.</summary>
    public SideId Side { get; private set; }

    public DefinitionId Opening { get; private set; }

    public List<int> Cells { get; } = [];

    /// <summary>How many of the <see cref="Cells"/> are done.</summary>
    public int Next { get => _next; set => _next = value; }

    /// <summary>What was worked at the cell in front, in ticks of one Worker.</summary>
    public int Work { get => _work; set => _work = value; }

    /// <summary>True once what the opening costs was brought.</summary>
    public bool IsPaid { get => _isPaid; set => _isPaid = value; }

    /// <summary>True when it needs nobody any more.</summary>
    public bool GoesOnAlone { get => _goesOnAlone; set => _goesOnAlone = value; }

    /// <summary>The cell that goes next; null when all are done.</summary>
    public int? Front => _next < Cells.Count ? Cells[_next] : null;

    public static GladeLane Walk(IStateWalker walker, GladeLane? lane)
    {
        lane ??= new GladeLane();
        int side = (int)lane.Side;
        DefinitionId opening = lane.Opening;
        walker.Walk(ref side);
        walker.Walk(ref opening);
        lane.Side = (SideId)side;
        lane.Opening = opening;
        walker.Walk(ref lane._next);
        walker.Walk(ref lane._work);
        walker.Walk(ref lane._isPaid);
        walker.Walk(ref lane._goesOnAlone);
        Match.WalkList(walker, lane.Cells, cell =>
        {
            walker.Walk(ref cell);
            return cell;
        });
        return lane;
    }
}

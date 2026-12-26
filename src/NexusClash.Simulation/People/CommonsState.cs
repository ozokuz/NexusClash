using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.People;

/// <summary>The shelf of one Commons: a row for each kind of comfort its Side put on it. The Goods lie in its In-tray.</summary>
internal sealed class CommonsState
{
    private readonly List<ShelfRow> _rows = [];
    private bool _isLocked;

    /// <summary>True when its door is locked, so that no rival sees what is on the shelf.</summary>
    public bool IsLocked { get => _isLocked; set => _isLocked = value; }

    /// <summary>In the order its Side put them up.</summary>
    public List<ShelfRow> Rows => _rows;

    public ShelfRow? RowOf(int comfort) => _rows.Find(row => row.Comfort == comfort);

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _isLocked);
        int count = _rows.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _rows.Clear();
        }

        for (int i = 0; i < count; i++)
        {
            if (walker.IsReading)
            {
                _rows.Add(new ShelfRow());
            }

            _rows[i].Walk(walker);
        }
    }
}

/// <summary>One kind of comfort on a shelf.</summary>
internal sealed class ShelfRow
{
    private int _comfort;
    private int _ticksLeft;
    private bool _wasServed;

    /// <summary>Which, by its position in the comforts of the Side's mood.</summary>
    public int Comfort { get => _comfort; init => _comfort = value; }

    /// <summary>For how many more ticks what was last taken from the shelf does; 0 when people have none.</summary>
    public int TicksLeft { get => _ticksLeft; set => _ticksLeft = value; }

    /// <summary>True once people had some of it from here: they notice when it is gone.</summary>
    public bool WasServed { get => _wasServed; set => _wasServed = value; }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _comfort);
        walker.Walk(ref _ticksLeft);
        walker.Walk(ref _wasServed);
    }
}

using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tiers;

/// <summary>How far one Side has grown in a Match mode with Tiers: its Tier, the HQ that has it, and how it means to pay for the next.</summary>
internal sealed class SideTier
{
    private int _tier;
    private int _heard;
    private EntityId _hq;
    private bool _isUpgrading;
    private int _ticksClosed;
    private int[] _choices = [];

    /// <summary>The number of its Tier, 0 for the first.</summary>
    public int Tier { get => _tier; set => _tier = value; }

    /// <summary>The last Tier everyone heard it reach. It may have lost that since.</summary>
    public int Heard { get => _heard; set => _heard = value; }

    /// <summary>The main HQ, which has the Tier; none while the Side has no finished one.</summary>
    public EntityId Hq { get => _hq; set => _hq = value; }

    /// <summary>True from the moment a Bill is put on the HQ until the next Tier is reached.</summary>
    public bool IsUpgrading { get => _isUpgrading; set => _isUpgrading = value; }

    /// <summary>For how many more ticks the HQ is closed; 0 while it is open.</summary>
    public int TicksClosed { get => _ticksClosed; set => _ticksClosed = value; }

    public bool IsClosed => _ticksClosed > 0;

    /// <summary>Which of its choices the Side pays line <paramref name="line"/> of the next Bill with.</summary>
    public int ChoiceOf(int line) => line < _choices.Length ? _choices[line] : 0;

    public void Choose(int line, int choice)
    {
        if (line >= _choices.Length)
        {
            System.Array.Resize(ref _choices, line + 1);
        }

        _choices[line] = choice;
    }

    /// <summary>The upgrade is over or lost. The next Bill starts with the first choice on every line.</summary>
    public void EndUpgrade()
    {
        _isUpgrading = false;
        _ticksClosed = 0;
        _choices = [];
    }

    public void Walk(IStateWalker walker)
    {
        walker.Walk(ref _tier);
        walker.Walk(ref _heard);
        int hq = _hq.Value;
        walker.Walk(ref hq);
        _hq = new EntityId(hq);
        walker.Walk(ref _isUpgrading);
        walker.Walk(ref _ticksClosed);
        int count = _choices.Length;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _choices = new int[count];
        }

        for (int i = 0; i < count; i++)
        {
            walker.Walk(ref _choices[i]);
        }
    }
}

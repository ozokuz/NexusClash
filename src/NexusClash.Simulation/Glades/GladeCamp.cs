using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>
/// The Camp of one Side in a Glade: which Choice its crew works for and how full its bar is. The bar uses up the price as it fills, so what it holds of that is spent, and everything else is still in the Camp.
/// </summary>
internal sealed class GladeCamp
{
    private int _building;
    private DefinitionId? _choice;
    private int _work;
    private long _leftAt;
    private int _partner;
    private bool _isByWay;
    private DefinitionId? _scarce;

    private GladeCamp()
    {
    }

    public GladeCamp(EntityId building)
    {
        _building = building.Value;
    }

    public EntityId Building => new(_building);

    /// <summary>What it is for; null until its Side says so.</summary>
    public DefinitionId? Choice => _choice;

    /// <summary>What was worked, in thousandths of a tick of the crew the Choice asks for.</summary>
    public int Work { get => _work; set => _work = value; }

    /// <summary>The last tick in which its crew worked.</summary>
    public long LeftAt { get => _leftAt; set => _leftAt = value; }

    /// <summary>The Camp it shares its Choice with, whose bar is the same; none when it works for itself.</summary>
    public EntityId Partner { get => new(_partner); set => _partner = value.Value; }

    /// <summary>True when its crew works in the way a technology of its Side taught it (<see cref="AddGladeWay"/>).</summary>
    public bool IsByWay => _isByWay;

    /// <summary>What its Side had least of as it chose, where the Choice asks for that (<see cref="GladePriceRecord.Scarcest"/>).</summary>
    public DefinitionId? Scarce => _scarce;

    /// <summary>Begins anew for <paramref name="choice"/>.</summary>
    public void Choose(DefinitionId? choice, bool byWay = false, DefinitionId? scarce = null)
    {
        _scarce = scarce;
        _isByWay = byWay;
        _choice = choice;
        _work = 0;
        _leftAt = 0;
        _partner = 0;
    }

    public static GladeCamp Walk(IStateWalker walker, GladeCamp? camp)
    {
        camp ??= new GladeCamp();
        walker.Walk(ref camp._building);
        walker.Walk(ref camp._choice);
        walker.Walk(ref camp._work);
        walker.Walk(ref camp._leftAt);
        walker.Walk(ref camp._partner);
        walker.Walk(ref camp._isByWay);
        walker.Walk(ref camp._scarce);
        return camp;
    }
}

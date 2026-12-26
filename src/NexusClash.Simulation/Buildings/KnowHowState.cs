using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>What a building keeps for the ways of working that research opens. The match walks it in a mode with research.</summary>
public sealed class KnowHowState
{
    private int _partner;
    private bool _restsForPartner;
    private int _ticksIdle;

    /// <summary>The building it shares one crew with; none when it has its own.</summary>
    public EntityId Partner => new(_partner);

    internal EntityId? PartnerOrNull => _partner == 0 ? null : Partner;

    /// <summary>True while that crew is with its partner, so that it stands still.</summary>
    public bool RestsForPartner { get => _restsForPartner; internal set => _restsForPartner = value; }

    /// <summary>For how long the crew has had nothing to work on here, in ticks.</summary>
    internal int TicksIdle { get => _ticksIdle; set => _ticksIdle = value; }

    internal void Tie(EntityId partner, bool rests)
    {
        _partner = partner.Value;
        _restsForPartner = rests;
        _ticksIdle = 0;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _partner);
        walker.Walk(ref _restsForPartner);
        walker.Walk(ref _ticksIdle);
    }
}

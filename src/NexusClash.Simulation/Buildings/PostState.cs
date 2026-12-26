using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Buildings;

/// <summary>What a building with a watch keeps: its lamp, and whom it has in sight; and what one with a gate keeps. The match walks each part only for a building whose record has it.</summary>
public sealed class PostState
{
    private readonly List<EntityId> _inSight = new();
    private bool _isLampOn;
    private int _quietTicks;
    private bool _isHeldOpen;
    private int _keeper;
    private int _keeperOut;
    private long _keptUntil;

    /// <summary>True while its player wants the lamp lit; it shines while somebody keeps watch.</summary>
    public bool IsLampOn { get => _isLampOn; internal set => _isLampOn = value; }

    /// <summary>For how much longer it doesn't warn again.</summary>
    internal int QuietTicks { get => _quietTicks; set => _quietTicks = value; }

    /// <summary>The enemies it saw when it last looked, in entity-id order.</summary>
    internal List<EntityId> InSight => _inSight;

    /// <summary>True while its player keeps its gate open for everybody.</summary>
    public bool IsHeldOpen { get => _isHeldOpen; internal set => _isHeldOpen = value; }

    /// <summary>Whose enemies its shut gate keeps out, as in <see cref="Navigation.NavFootprint.Keeper"/>; 0 while it is open.</summary>
    internal int Keeper { get => _keeper; set => _keeper = value; }

    /// <summary>How wide the way through its gate is, from its record; 0 for a building without one. Set again after a restore, so not walked.</summary>
    internal float PassWidth { get; set; }

    /// <summary>Who went out of its crew last for a meal or for care, and the tick until which it counts as in there when it is the only one (<see cref="Match.IsManned"/>).</summary>
    internal EntityId KeeperOut { get => new(_keeperOut); set => _keeperOut = value.Value; }

    internal long KeptUntil { get => _keptUntil; set => _keptUntil = value; }

    internal void WalkKeeper(IStateWalker walker)
    {
        walker.Walk(ref _keeperOut);
        walker.Walk(ref _keptUntil);
    }

    internal void WalkGate(IStateWalker walker)
    {
        walker.Walk(ref _isHeldOpen);
        walker.Walk(ref _keeper);
    }

    internal void WalkWatch(IStateWalker walker)
    {
        walker.Walk(ref _isLampOn);
        walker.Walk(ref _quietTicks);
        SideWeather.WalkIds(walker, _inSight);
    }
}

using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Buildings;

/// <summary>What a building with a watch keeps: its lamp, and whom it has in sight. The match walks it only for a building whose record has a <see cref="WatchRecord"/>.</summary>
public sealed class PostState
{
    private readonly List<EntityId> _inSight = new();
    private bool _isLampOn;
    private int _quietTicks;

    /// <summary>True while its player wants the lamp lit; it shines while somebody keeps watch.</summary>
    public bool IsLampOn { get => _isLampOn; internal set => _isLampOn = value; }

    /// <summary>For how much longer it doesn't warn again.</summary>
    internal int QuietTicks { get => _quietTicks; set => _quietTicks = value; }

    /// <summary>The enemies it saw when it last looked, in entity-id order.</summary>
    internal List<EntityId> InSight => _inSight;

    internal void WalkWatch(IStateWalker walker)
    {
        walker.Walk(ref _isLampOn);
        walker.Walk(ref _quietTicks);
        SideWeather.WalkIds(walker, _inSight);
    }
}

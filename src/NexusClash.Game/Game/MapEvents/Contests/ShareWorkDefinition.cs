using System.Linq;
using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>A piece of work that everybody may share in. <see cref="ShareWork"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ShareWorkDefinition : ContestDefinition
{
    /// <summary>How much of each Good it takes, by its id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Needs { get; set; } = new();

    /// <summary>The most a Worker carries each time.</summary>
    [Export] public int PerTrip { get; set; }

    public override ContestRules ToRecord() => new ShareWork([.. AuthoredGoods.ToAmounts(Needs).Select(need => new WorkNeed(need.Good, need.Amount))], PerTrip);
}

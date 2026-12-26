using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>Two keys to turn at once. <see cref="TurnKeys"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TurnKeysDefinition : FieldContestDefinition
{
    /// <summary>How far one lock is from the other, in metres.</summary>
    [Export] public float Apart { get; set; }

    /// <summary>How far the white stones reach round the vault, in metres.</summary>
    [Export] public float StonesRadius { get; set; }

    /// <summary>How long a key stays turned, in seconds.</summary>
    [Export] public int WindowSeconds { get; set; }

    /// <summary>What is in each crate, by the ids of the Goods; with more crates it begins again.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Crates { get; set; } = new();
    [Export] public int Count { get; set; }

    /// <summary>How many more there are each time nobody opened it.</summary>
    [Export] public int MoreEachTime { get; set; }

    /// <summary>What one that shares gets when the other grabs.</summary>
    [Export] public int LeftForOther { get; set; }

    /// <summary>What each gets when both grab.</summary>
    [Export] public int BothGrab { get; set; }

    public override ContestRules ToRecord() => new TurnKeys(Apart, StonesRadius, WindowSeconds, AuthoredGoods.ToAmounts(Crates), Count, MoreEachTime, LeftForOther, BothGrab);
}

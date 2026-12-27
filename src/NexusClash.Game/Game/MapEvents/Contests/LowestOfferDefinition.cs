using Godot;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>Whoever asks for least gets a job and has to do it. <see cref="LowestOffer"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LowestOfferDefinition : ContestDefinition
{
    /// <summary>What is wanted: how much of each Good, by its id.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Wants { get; set; } = new();

    /// <summary>The most one may ask for, in thousandths of what it costs at the Call.</summary>
    [Export] public int MostPerMille { get; set; }

    /// <summary>How much less the next has to ask for, in thousandths of the same.</summary>
    [Export] public int StepPerMille { get; set; }

    [Export] public int OfferSeconds { get; set; }

    /// <summary>How long is left at least after an offer, in seconds.</summary>
    [Export] public int LateSeconds { get; set; }

    /// <summary>By how much that can draw it out in all, in seconds.</summary>
    [Export] public int MostLateSeconds { get; set; }

    [Export] public int DeliverSeconds { get; set; }

    /// <summary>The most a Worker carries each time.</summary>
    [Export] public int PerTrip { get; set; }

    public override ContestRules ToRecord() => new LowestOffer([.. AuthoredGoods.ToAmounts(Wants)], MostPerMille, StepPerMille, OfferSeconds, LateSeconds, MostLateSeconds, DeliverSeconds, PerTrip);
}

using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests.Egg;
using NexusClash.Simulation.Goods;

namespace NexusClash.MapEvents.Contests.Egg;

/// <summary>The Egg in its crater, for whoever has people enough at its ropes. <see cref="LieInCrater"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LieInCraterDefinition : FieldContestDefinition
{
    /// <summary>How many have to pull.</summary>
    [Export] public int Crew { get; set; }

    /// <summary>How near the Egg one pulls, in metres.</summary>
    [Export] public float RopeReach { get; set; }

    /// <summary>How near the HQ it is home, in metres.</summary>
    [Export] public float HomeReach { get; set; }

    /// <summary>What the Traders leave for it, by the id of the Good.</summary>
    [Export] public string Payment { get; set; } = string.Empty;

    [Export] public int PaymentAmount { get; set; }

    public override ContestRules ToRecord() => new LieInCrater(Crew, RopeReach, HomeReach, new GoodAmount(new DefinitionId(Payment), PaymentAmount));

    public override string PartText(FieldPart part, int number, MatchController match) => part.Side is SideId side && part.State == (int)EggPhase.Moves ? $"{part.Count} of {SideNames.Of(side)} pull it home"
        : part.State == (int)EggPhase.Lies && part.Count > 0 ? $"{part.Count} of {part.Most} at the ropes" : base.PartText(part, number, match);
}

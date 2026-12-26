using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>Something old that goes to whoever is kindest to it. <see cref="TendWalker"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TendWalkerDefinition : FieldContestDefinition
{
    [Export] public UnitDefinition? Walker { get; set; }

    /// <summary>What it likes, by the ids of the Goods.</summary>
    [Export] public string[] Gifts { get; set; } = [];
    [Export] public int PerTrip { get; set; }

    /// <summary>How long into a Calm it sets out.</summary>
    [Export] public int ListenSeconds { get; set; }

    /// <summary>After how many rests it takes root.</summary>
    [Export] public int Stops { get; set; }

    /// <summary>How far from an HQ it rests, in metres.</summary>
    [Export] public float Near { get; set; }

    /// <summary>What grows again around it.</summary>
    [Export] public string Grows { get; set; } = string.Empty;
    [Export] public float Radius { get; set; }

    /// <summary>How much of what they held at first the Deposits there get back, in thousandths.</summary>
    [Export] public int PerMille { get; set; }

    /// <summary>What grows under it once it took root.</summary>
    [Export] public string Under { get; set; } = string.Empty;

    /// <summary>How many Deposits it leaves then.</summary>
    [Export] public int Grove { get; set; }

    /// <summary>What lies there once it is felled, by the ids of the Goods.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Felled { get; set; } = new();

    public override ContestRules ToRecord() => new TendWalker(new DefinitionId(Walker?.Id ?? string.Empty), [.. Gifts.Select(gift => new DefinitionId(gift))], PerTrip, ListenSeconds, Stops, Near, new DefinitionId(Grows), Radius, PerMille,
        new DefinitionId(Under), Grove, AuthoredGoods.ToAmounts(Felled));

    /// <summary>What a Side brought since it last walked: that decides where it goes.</summary>
    public override string SaidText(int said) => said > 0 ? $"{said} since it last walked" : string.Empty;

    public override string PartText(FieldPart part, int number, MatchController match) => number == 0 && part.Side is NexusClash.Simulation.SideId side && part.State == (int)WalkerPhase.Walks ? $"on its way to {SideNames.Of(side)}"
        : number == 0 ? base.PartText(part, number, match) : "it likes that";
}

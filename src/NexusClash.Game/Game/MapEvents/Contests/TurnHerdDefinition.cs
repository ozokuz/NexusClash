using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>A hungry herd to turn away, or towards somebody. <see cref="TurnHerd"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TurnHerdDefinition : FieldContestDefinition
{
    [Export] public UnitDefinition? Beast { get; set; }
    [Export] public int Count { get; set; }

    /// <summary>What it eats besides what grows on fields, by the id of the Good.</summary>
    [Export] public string Food { get; set; } = string.Empty;
    [Export] public int EatSeconds { get; set; }

    /// <summary>How much of all there is to eat it eats, in thousandths.</summary>
    [Export] public int SharePerMille { get; set; }

    /// <summary>How long nothing grows on a field it ate bare.</summary>
    [Export] public int BareSeconds { get; set; }

    /// <summary>How many Workers turn it.</summary>
    [Export] public int Line { get; set; }

    /// <summary>How far it runs at most, in metres.</summary>
    [Export] public float DriveMetres { get; set; }

    /// <summary>How long nobody can turn it again.</summary>
    [Export] public int DriveSeconds { get; set; }

    /// <summary>How near an HQ is home, in metres.</summary>
    [Export] public float HomeRadius { get; set; }
    [Export] public int CatchSeconds { get; set; }

    /// <summary>What whoever catches it gets, by the ids of the Goods.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Catch { get; set; } = new();

    /// <summary>What one that is killed leaves.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Carcass { get; set; } = new();

    /// <summary>How long it runs at most when it can't get to where it is driven, in seconds.</summary>
    [Export] public int RunSeconds { get; set; }

    public override ContestRules ToRecord() => new TurnHerd(new DefinitionId(Beast?.Id ?? string.Empty), Count, new DefinitionId(Food), EatSeconds, SharePerMille, BareSeconds, Line, DriveMetres, DriveSeconds, HomeRadius, CatchSeconds,
        AuthoredGoods.ToAmounts(Catch), AuthoredGoods.ToAmounts(Carcass), RunSeconds);

    public override string PartText(FieldPart part, int number, MatchController match) => number == TurnHerd.Herd ? base.PartText(part, number, match) : "nothing is left there for now";

    /// <summary>Only the herd itself, not what it ate bare.</summary>
    public override bool DoesAt(int number) => number == TurnHerd.Herd;
}

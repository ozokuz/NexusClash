using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Systems.Goods;

namespace NexusClash.MapEvents.Contests;

/// <summary>Holes in the ice that are kept warm. <see cref="BurnAtHoles"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BurnAtHolesDefinition : FieldContestDefinition
{
    /// <summary>How far the holes lie from the middle, in metres.</summary>
    [Export] public float Apart { get; set; }

    /// <summary>What burns there, by the ids of the Goods.</summary>
    [Export] public string[] Fuels { get; set; } = [];
    [Export] public int PerTrip { get; set; }

    /// <summary>After how much of it the steam is a step thicker.</summary>
    [Export] public int SteamAt { get; set; }

    /// <summary>What it breathes out, by the ids of the Goods.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> Gift { get; set; } = new();

    /// <summary>How many cells of a road it breaks where nobody kept a hole open.</summary>
    [Export] public int LostRoad { get; set; }

    public override ContestRules ToRecord() => new BurnAtHoles(Apart, [.. Fuels.Select(fuel => new DefinitionId(fuel))], PerTrip, SteamAt, AuthoredGoods.ToAmounts(Gift), LostRoad);

    public override bool TakesAt(int number) => number < Fuels.Length;

    public override string PartName(FieldPart part, int number, int count, MatchController match) => part.Good is DefinitionId fuel ? match.Config.Goods.GetDisplayName(fuel)
        : part.Side is NexusClash.Simulation.SideId side ? $"Hole of {SideNames.Of(side)}" : "A hole";

    public override string PartText(FieldPart part, int number, MatchController match) => part.Good != null ? "it burns" : base.PartText(part, number, match);
}

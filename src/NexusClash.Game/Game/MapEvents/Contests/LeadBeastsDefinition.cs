using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Contests;

/// <summary>Beasts follow whoever feeds them. <see cref="LeadBeasts"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class LeadBeastsDefinition : ContestDefinition
{
    [Export] public UnitDefinition? Beast { get; set; }
    [Export] public int Count { get; set; }

    /// <summary>How far they stray from the place, in metres.</summary>
    [Export] public float SpreadRadius { get; set; }

    /// <summary>The ids of the Goods they eat, what they like best first.</summary>
    [Export] public string[] Foods { get; set; } = [];

    /// <summary>How much a meal is.</summary>
    [Export] public int Meal { get; set; }

    /// <summary>How long one walks after it, in seconds.</summary>
    [Export] public int MealSeconds { get; set; }

    /// <summary>How much each carries of a Good that costs from <see cref="LeastPrice"/> to <see cref="MostPrice"/>.</summary>
    [Export] public int Load { get; set; }
    [Export] public int LeastPrice { get; set; }
    [Export] public int MostPrice { get; set; }

    /// <summary>How near an HQ one has to be to be home, in metres.</summary>
    [Export] public float HomeReach { get; set; }

    public override ContestRules ToRecord() =>
        new LeadBeasts(new DefinitionId(Beast?.Id ?? string.Empty), Count, SpreadRadius, AuthoredIds.ToIds(Foods), Meal, MealSeconds, Load, LeastPrice, MostPrice, HomeReach);

    /// <summary>What everybody's crates held.</summary>
    public override string EndText(ContestView contest, MatchConfig config) => contest is not LeadBeastsView view || view.Beasts.All(beast => !beast.IsHome) ? string.Empty
        : $"In the crates: {string.Join(", ", view.Beasts.Where(beast => beast is { IsHome: true, Load: not null }).GroupBy(beast => beast.Load!.Value).Select(load => $"{load.Count() * Load} {config.Goods.GetDisplayName(load.Key)}"))}.";
}

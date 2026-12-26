using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Contests;

namespace NexusClash.MapEvents.Contests;

/// <summary>People who ask for a place to live. <see cref="TakeInPeople"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class TakeInPeopleDefinition : FieldContestDefinition
{
    [Export] public int Count { get; set; }

    /// <summary>How many have to arrive for 1 Renown.</summary>
    [Export] public int PeoplePerRenown { get; set; }

    /// <summary>How many times as much a broken promise costs as a kept one gives.</summary>
    [Export] public int BrokenTimes { get; set; }

    [Export] public string Clothes { get; set; } = string.Empty;
    [Export] public int ClothesEach { get; set; }
    [Export] public string Food { get; set; } = string.Empty;
    [Export] public int FoodEach { get; set; }

    /// <summary>The most a Worker brings at once.</summary>
    [Export] public int PerTrip { get; set; }

    [Export] public string Gift { get; set; } = string.Empty;
    [Export] public int GiftEach { get; set; }

    /// <summary>Who walks about in the camp.</summary>
    [Export] public UnitDefinition[] Folk { get; set; } = [];
    [Export] public int FolkCount { get; set; }
    [Export] public float CampRadius { get; set; }

    public override ContestRules ToRecord() => new TakeInPeople(Count, PeoplePerRenown, BrokenTimes, new GoodAmount(new DefinitionId(Clothes), ClothesEach), new GoodAmount(new DefinitionId(Food), FoodEach), PerTrip,
        new GoodAmount(new DefinitionId(Gift), GiftEach), [.. Folk.Select(person => new DefinitionId(person.Id))], FolkCount, CampRadius);

    /// <summary>What it said is a number of people.</summary>
    public override string SaidText(int said) => said > 0 ? $"promised {said}" : string.Empty;
}

using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Stories;

/// <summary>The Egg. <see cref="EggStoryRules"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class EggStoryDefinition : StoryDefinition
{
    [Export] public UnitDefinition? Egg { get; set; }
    [Export] public UnitDefinition? Child { get; set; }

    /// <summary>What the child eats in each Weather cycle, by the id of the Good.</summary>
    [Export] public string Meal { get; set; } = string.Empty;
    [Export] public int MealAmount { get; set; }

    /// <summary>The second step for an Egg that was hauled home, sold or left alone.</summary>
    [Export] public MapEventDefinition? HatchesAtHome { get; set; }

    /// <summary>See <see cref="HatchesAtHome"/>.</summary>
    [Export] public MapEventDefinition? OfferedBack { get; set; }

    /// <summary>See <see cref="HatchesAtHome"/>.</summary>
    [Export] public MapEventDefinition? HatchesInCrater { get; set; }

    /// <summary>The third step for each of these.</summary>
    [Export] public MapEventDefinition? ComesToTown { get; set; }

    /// <summary>See <see cref="ComesToTown"/>.</summary>
    [Export] public MapEventDefinition? VisitsOwners { get; set; }

    /// <summary>See <see cref="ComesToTown"/>.</summary>
    [Export] public MapEventDefinition? LandsAtCrater { get; set; }

    /// <summary>How often the child looks for another Cart to follow.</summary>
    [Export] public int FollowSeconds { get; set; }

    /// <summary>In how many cycles it may have gone hungry and still be well.</summary>
    [Export] public int MostHungry { get; set; }

    /// <summary>How near a Cart the child sits down in front of it, in metres.</summary>
    [Export] public float RoadReach { get; set; }

    /// <summary>How far from the buildings of the town its mother lies round no Storm reaches, in metres.</summary>
    [Export] public float ShelterReach { get; set; }

    public override StoryRules ToRecord() => new EggStoryRules(new DefinitionId(Id), IdOf(First), LeastBetween, MostBetween, new DefinitionId(Egg?.Id ?? string.Empty), new DefinitionId(Child?.Id ?? string.Empty),
        new GoodAmount(new DefinitionId(Meal), MealAmount), new EggCards(IdOf(HatchesAtHome), IdOf(OfferedBack), IdOf(HatchesInCrater)), new EggCards(IdOf(ComesToTown), IdOf(VisitsOwners), IdOf(LandsAtCrater)),
        FollowSeconds, MostHungry, RoadReach, ShelterReach);

    public override string TextOf(StoryNote note)
    {
        string who = note.By is SideId side ? SideNames.Of(side) : "Nobody";
        return note.Deed switch
        {
            StoryDeed.EggHauledHome => $"{who} hauled the Egg home.",
            StoryDeed.EggSold => $"{who} sold the Egg to the Traders.",
            StoryDeed.EggLeftAlone => "Everybody left the Egg alone.",
            StoryDeed.ChildStayed => $"The child stayed with {who}.",
            StoryDeed.ChildLuredAway => $"{who} lured the child away.",
            StoryDeed.EggBoughtBack => $"{who} bought the Egg from the Traders.",
            StoryDeed.NobodyBoughtEgg => "The Traders are stuck with the Egg.",
            StoryDeed.WentNearChild => $"{who} went near the child.",
            StoryDeed.NobodyWentNearChild => "Nobody went near the child.",
            StoryDeed.MotherThankful => $"Its mother lay round {who}'s town for a night.",
            StoryDeed.MotherAngry => $"Its mother took the child from {who}, and more.",
            StoryDeed.MotherGotEggBack => note.By == null ? "Its mother has the Egg again." : $"{who} said sorry, and its mother has the Egg again.",
            StoryDeed.MotherTookChildHome => "Its mother took the child home.",
            StoryDeed.WentBackAlone => "Whoever had it is gone. It went back to its crater.",
            _ => string.Empty,
        };
    }

    /// <summary>How well the child eats: that is what decides how its mother takes it.</summary>
    public override string StateText(StoryView story) => story.Owner is not SideId owner ? string.Empty
        : story.Step < 2 ? $"{SideNames.Of(owner)} has it."
        : $"It lives with {SideNames.Of(owner)} and eats {MealAmount} Meat in each cycle. {(story.Hungry == 0 ? "It never went hungry." : story.Hungry == 1 ? "It went hungry once." : $"It went hungry {story.Hungry} times.")}";
}

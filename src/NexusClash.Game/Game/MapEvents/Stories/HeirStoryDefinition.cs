using System.Linq;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Stories;

/// <summary>The Heir, Probably. <see cref="HeirStoryRules"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class HeirStoryDefinition : StoryDefinition
{
    [Export] public UnitDefinition? Heir { get; set; }
    [Export] public UnitDefinition? Hen { get; set; }

    /// <summary>The second step for an Heir whom half of all Sides supported, or fewer, or nobody.</summary>
    [Export] public MapEventDefinition? Crowned { get; set; }

    /// <summary>See <see cref="Crowned"/>.</summary>
    [Export] public MapEventDefinition? Guest { get; set; }

    /// <summary>See <see cref="Crowned"/>.</summary>
    [Export] public MapEventDefinition? Shop { get; set; }

    /// <summary>The third step for each of these.</summary>
    [Export] public MapEventDefinition? RulerJudged { get; set; }

    /// <summary>See <see cref="RulerJudged"/>.</summary>
    [Export] public MapEventDefinition? HostRewarded { get; set; }

    /// <summary>See <see cref="RulerJudged"/>.</summary>
    [Export] public MapEventDefinition? EnvoysInsulted { get; set; }

    /// <summary>Of how many crates that Carts bring somewhere the ruler takes one.</summary>
    [Export] public int TaxEvery { get; set; }

    /// <summary>What a guest eats, by the ids of the Goods: of these what their host has most of.</summary>
    [Export] public string[] Food { get; set; } = [];

    /// <summary>How much of that in each Weather cycle.</summary>
    [Export] public int Meals { get; set; }

    /// <summary>For how many cycles people are proud of a new title.</summary>
    [Export] public int ProudCycles { get; set; }

    public override StoryRules ToRecord() => new HeirStoryRules(new DefinitionId(Id), IdOf(First), LeastBetween, MostBetween, new DefinitionId(Heir?.Id ?? string.Empty), new DefinitionId(Hen?.Id ?? string.Empty),
        new HeirCards(IdOf(Crowned), IdOf(Guest), IdOf(Shop)), new HeirCards(IdOf(RulerJudged), IdOf(HostRewarded), IdOf(EnvoysInsulted)), TaxEvery, [.. Food.Select(food => new DefinitionId(food))], Meals, ProudCycles);

    public override string TextOf(StoryNote note)
    {
        string who = note.By is SideId side ? SideNames.Of(side) : "Nobody";
        return note.Deed switch
        {
            StoryDeed.HeirSupported => $"{who} supported the Heir.",
            StoryDeed.HeirCalledFraud => $"{who} called them a fraud.",
            StoryDeed.NobodySupportedHeir => "Nobody supported the Heir.",
            StoryDeed.HeirCrowned => "The Heir was crowned.",
            StoryDeed.HeirMovedIn => $"The Heir moved in with {who}.",
            StoryDeed.HeirOpenedShop => "The Heir opened a small shop.",
            StoryDeed.TitleBought => $"{who} bought a title.",
            StoryDeed.HeirWasReal => "The envoys knew them at once. They were real.",
            StoryDeed.HeirWasFraud => "The envoys had never seen them before. They were a fraud.",
            StoryDeed.EnvoysPaidHost => $"The envoys gave back all that {who} had spent.",
            StoryDeed.HeirLeftInTheNight => $"They left {who} in the night, with the savings. The hen stayed.",
            StoryDeed.EnvoysInsulted => "Everybody insulted the envoys, who will tell the Traders.",
            StoryDeed.HeirRetired => "They closed the shop and retired. Each Side found a crown. It is paper.",
            StoryDeed.HeirOnTheirOwn => "Whoever supported them is gone. They look after themselves now.",
            _ => string.Empty,
        };
    }

    /// <summary>What the taxes and the guest cost, and what the guest said, which only their host is sent.</summary>
    public override string StateText(StoryView story)
    {
        string[] taxes = [.. story.Sides.Select((side, i) => (Side: SideNames.Of((SideId)i), side.TaxPaid, side.TaxGot)).Where(each => each.TaxPaid > 0 || each.TaxGot > 0).Select(each => $"{each.Side} paid {each.TaxPaid} and got {each.TaxGot}")];
        string[] titles = [.. story.Sides.Select((side, i) => (Side: SideNames.Of((SideId)i), side.Titles)).Where(each => each.Titles > 0).Select(each => $"{each.Side} {each.Titles}")];
        return string.Join(" ", new[]
        {
            taxes.Length > 0 ? $"Crates of tax: {string.Join(", ", taxes)}." : string.Empty,
            titles.Length > 0 ? $"Titles: {string.Join(", ", titles)}." : string.Empty,
            story.Owner is SideId host && story.Step >= 2 ? $"They live with {SideNames.Of(host)} and eat {Meals} of the food in each cycle. {(story.Hungry == 0 ? "They are content." : "They are hungry, and say nothing.")}" : string.Empty,
            story.Foreseen is DefinitionId next ? $"Your guest is sure that {MatchConfig.GetMapEventDisplayName(next)} comes after the next Map event." : string.Empty,
        }.Where(line => line.Length > 0));
    }
}

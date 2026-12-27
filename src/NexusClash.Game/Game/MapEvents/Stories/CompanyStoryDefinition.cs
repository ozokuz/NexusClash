using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.MapEvents.Stories;

/// <summary>The Company from Elsewhere. <see cref="CompanyStoryRules"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class CompanyStoryDefinition : StoryDefinition
{
    [Export] public UnitDefinition? Agent { get; set; }

    /// <summary>The second step when all Sides signed, when some did, and when nobody did.</summary>
    [Export] public MapEventDefinition? TownOpens { get; set; }

    /// <summary>See <see cref="TownOpens"/>.</summary>
    [Export] public MapEventDefinition? ShopsOpen { get; set; }

    /// <summary>See <see cref="TownOpens"/>.</summary>
    [Export] public MapEventDefinition? BetterOffer { get; set; }

    /// <summary>The third step for each of these.</summary>
    [Export] public MapEventDefinition? Bankrupt { get; set; }

    /// <summary>See <see cref="Bankrupt"/>.</summary>
    [Export] public MapEventDefinition? PlotsSold { get; set; }

    /// <summary>See <see cref="Bankrupt"/>.</summary>
    [Export] public MapEventDefinition? Leaves { get; set; }

    /// <summary>How many cells a plot is wide and deep.</summary>
    [Export] public int PlotCells { get; set; }

    /// <summary>What it puts on a plot in its town.</summary>
    [Export] public BuildingDefinition? Workshop { get; set; }

    /// <summary>The factory that is for whoever bought it. The Company makes the same by its recipes.</summary>
    [Export] public BuildingDefinition? Works { get; set; }

    [Export] public BuildingDefinition? Shop { get; set; }

    /// <summary>How often a workshop of the Company makes something.</summary>
    [Export] public int WorkSeconds { get; set; }

    /// <summary>How many Workers of each Side it hires.</summary>
    [Export] public int Hands { get; set; }

    /// <summary>What a shop pays every <see cref="RentSeconds"/>, in Credits where there are any.</summary>
    [Export] public int Rent { get; set; }

    /// <summary>What the rent is in where there are none, by the id of the Good. Empty for Credits.</summary>
    [Export] public string RentGood { get; set; } = string.Empty;
    [Export] public int RentSeconds { get; set; }

    /// <summary>How far from the HQ a plot begins at most, in cells.</summary>
    [Export] public int PlotReach { get; set; }

    /// <summary>How long somebody it hired looks for the way there, in seconds.</summary>
    [Export] public int LongestWay { get; set; }

    /// <summary>How many Workers a Side keeps, however many it hires.</summary>
    [Export] public int WorkersKept { get; set; }

    public override StoryRules ToRecord() => new CompanyStoryRules(new DefinitionId(Id), IdOf(First), LeastBetween, MostBetween, new DefinitionId(Agent?.Id ?? string.Empty),
        new CompanyCards(IdOf(TownOpens), IdOf(ShopsOpen), IdOf(BetterOffer)), new CompanyCards(IdOf(Bankrupt), IdOf(PlotsSold), IdOf(Leaves)), PlotCells, IdOf(Workshop), IdOf(Works), IdOf(Shop), WorkSeconds, Hands,
        RentGood.Length == 0 ? new Payment(Rent) : new Payment(0, new GoodAmount(new DefinitionId(RentGood), Rent)), RentSeconds, PlotReach, LongestWay, WorkersKept);

    private static DefinitionId IdOf(BuildingDefinition? building) => new(building?.Id ?? string.Empty);

    public override string TextOf(StoryNote note)
    {
        string who = note.By is SideId side ? SideNames.Of(side) : "Nobody";
        return note.Deed switch
        {
            StoryDeed.PlotSold => $"{who} sold the Company a plot.",
            StoryDeed.NobodySoldPlot => "Nobody sold the Company anything.",
            StoryDeed.CompanyTownOpened => "The Company opened its workshops.",
            StoryDeed.ShopsOpened => "The Company opened its shops.",
            StoryDeed.CompanyBankrupt => "The Company is bankrupt.",
            StoryDeed.WorkshopSold => $"{who} bought a workshop.",
            StoryDeed.PlotBoughtBack => $"{who} bought its plot back.",
            StoryDeed.PlotSoldOn => $"{who} bought a plot, and the shop on it.",
            StoryDeed.ShopGivenUp => $"The shop beside {who}'s HQ is closed.",
            StoryDeed.CompanyLeft => "The Company has gone.",
            StoryDeed.SignersGone => "Whoever had signed is gone.",
            _ => string.Empty,
        };
    }

    /// <summary>Whose land it has, who works there and what the rents came to.</summary>
    public override string StateText(StoryView story)
    {
        string rent = RentGood.Length == 0 ? "Credits" : GoodCatalog.GetDisplayName(new DefinitionId(RentGood));
        string[] sides = [.. story.Sides.Select((side, i) => (Side: SideNames.Of((SideId)i), side.Hired, side.Rent)).Where(each => each.Hired > 0 || each.Rent > 0)
            .Select(each => each.Hired > 0 ? $"{each.Hired} {(each.Hired == 1 ? "Worker" : "Workers")} of {each.Side} {(each.Hired == 1 ? "works" : "work")} for it." : $"{each.Side} got {each.Rent} {rent} of rent.")];
        string[] others = [.. story.Plots.Where(plot => plot.Holder != null).Select(plot => $"The plot beside {SideNames.Of(plot.Land)}'s HQ belongs to {SideNames.Of(plot.Holder!.Value)}.")];
        return string.Join(" ", sides.Concat(others));
    }
}

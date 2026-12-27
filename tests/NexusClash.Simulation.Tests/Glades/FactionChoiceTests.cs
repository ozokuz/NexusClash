using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>Choices that only one Faction has.</summary>
public sealed class FactionChoiceTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    private static readonly DefinitionId _relieve = new("relieve");
    private static readonly DefinitionId _notebook = new("read_notebook");

    /// <summary>A match may be played without a Faction, so nothing else says that a name is wrong.</summary>
    [Fact]
    public void OnlyShippedFactionsHaveOne()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        DefinitionId[] named = [.. shipped.Modes.SelectMany(mode => mode.Glades?.Catalogue ?? []).SelectMany(glade => glade.Choices).Select(choice => choice.Faction).OfType<DefinitionId>().Distinct()];
        Assert.NotEmpty(named);
        Assert.Empty(named.Except(shipped.Factions.Select(faction => faction.Id)));
    }

    /// <summary>Its own people see it. A rival sees a Camp that works at something, and nothing of it is there in a match without the Faction.</summary>
    [Fact]
    public void OnlyItsFactionSeesAndMakesIt()
    {
        Match match = TestColonies.BeginBetween(TestFactions.Clankers, ShippedElarans.Id);
        match.AddGlade(TestGlades.Middle, new("old_foundry"), TestGlades.Thicket, ring: 2);
        TestGlades.CutIn(match, Orange, TestGlades.Workers(match, Orange, 3));
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        TestMatches.RunTicks(match, 2);
        GladeChoiceView[] Choices(SideId side) => [.. TestGlades.Seen(match, side).Content!.Choices];
        Assert.Contains(Choices(Cyan), choice => choice.Id == _relieve);
        Assert.DoesNotContain(Choices(Orange), choice => choice.Id == _relieve);
        Assert.Null(TestPerils.Opened("old_foundry").Glades[0].Whole!.Content.Find(_relieve));
    }

    [Fact]
    public void ARivalWondersWhatACampDoes()
    {
        Match match = TestColonies.BeginBetween(TestFactions.Clankers, ShippedElarans.Id);
        match.AddGlade(TestGlades.Middle, new("old_foundry"), TestGlades.Thicket, ring: 2);
        TestGlades.CutIn(match, Cyan, TestGlades.Workers(match, Cyan, 3));
        TestPerils.Begin(match, "relieve", 1);
        Assert.Equal((_relieve, false), (TestGlades.CampOf(match, Cyan).Choice, TestGlades.CampOf(match, Cyan).IsPuzzling));
        GladeCampView camp = Assert.Single(TestGlades.Seen(match, Orange).Camps);
        Assert.Equal((null, true), (camp.Choice, camp.IsPuzzling));
        Assert.Equal(OrderRejection.InvalidOrder, TestGlades.Choose(match, Orange, TestGlades.AddCamp(match, Orange), _relieve));
    }

    /// <summary>The foundry works at once, and what its old order asks for has to be paid after Storms.</summary>
    [Fact]
    public void ARelievedFoundryIsASmelterWithAnOrder()
    {
        Match match = TestPerils.OpenedBy(TestFactions.Clankers, "old_foundry");
        TestPerils.Begin(match, "relieve", 1);
        TestPerils.WaitForAnswer(match, "relieve", 60f);
        Assert.Contains(match.Buildings, building => building.Definition.Value == "smelter" && building.Side == Cyan);
        Assert.True(match.Glades[0].IsOver);
    }

    /// <summary>Whoever read the notebook knows what a rival has for the rest of the match, and nobody else does.</summary>
    [Fact]
    public void ANotebookShowsARivalsStockpileForGood()
    {
        Match Create() => TestGlades.BeginShort(new("stuck_merchant"), faction: ShippedBlackquill.Id);
        Match match = Create();
        Assert.Null(StockpileOf(Cyan, Orange));
        TestGlades.AnswerShort(match, Cyan, _notebook);
        TestMatches.RunTicks(match, 2);
        Assert.NotNull(StockpileOf(Cyan, Orange));
        Assert.Null(StockpileOf(Orange, Cyan));
        ShippedGlades.Check(match, Create, _notebook);

        GoodAmounts? StockpileOf(SideId reader, SideId owner) => TestDeals.Seen(match, reader).Sides.Single(side => side.Side == owner).Goods;
    }
}

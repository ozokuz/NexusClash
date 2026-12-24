using GdUnit4;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>With a Faction that has Housing, the Stockpile bar follows the Unit cap and a selected building shows its next arrival.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class HousingHudTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
    }

    [TestCase]
    public void TheHudShowsTheCapAsHousingChangesAndTheCountdownOfAnArrivingBuilding()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host, HousingFaction.Rules());
        MatchController match = nav.MatchController;
        StockpileBarView bar = nav.Hud!.StockpileBar;
        SelectionManager selection = nav.Arena!.PlayerInput.Selection;
        SelectionPanelView panel = nav.Hud.SelectionView;
        SideState side = match.GetSide(SideId.Cyan);

        string DetailsOf(Building building)
        {
            selection.SelectSingleBuilding(building);
            panel.Refresh(selection, side, match);
            return panel.DetailsLabel.Text;
        }

        match.RunTicks(1);
        AssertThat(bar.UnitCapText).IsEqual("4/6");
        AssertThat(bar.UnitCapTooltip().Body).Contains("Housing for 6; 9 is the most");
        AssertThat(DetailsOf(match.PlayerHq!)).IsEqual("Operational\nHousing 6  •  Next Worker in 10s");

        match.RunTicks(10 * TickRate.TicksPerSecond);
        AssertThat(bar.UnitCapText).IsEqual("5/6");

        match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        Building cottage = UiTestHelper.PlacePlayerBuilding(match, HousingFaction.Cottage);
        AssertThat(bar.UnitCapText).IsEqual("5/6");
        MatchStaging.FinishConstruction(cottage);
        match.RunTicks(1);
        AssertThat(bar.UnitCapText).IsEqual("5/9");
        AssertThat(DetailsOf(cottage)).IsEqual("Operational\nHousing 4  •  Next Worker in 20s");

        while (side.UsedUnitCap < 9)
        {
            match.SpawnUnit(SideId.Cyan, UnitIds.Worker, match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 8f));
        }

        match.RunTicks(1);
        AssertThat(bar.IsAtUnitCap).IsTrue();
        AssertThat(DetailsOf(cottage)).IsEqual("Operational\nHousing 4  •  Unit cap reached, next Worker waits");
    }

    [TestCase]
    public void MatchSetupSaysAFactionsCapComesFromHousing()
    {
        MatchRulesResource rules = HousingFaction.Rules();

        AssertThat(MatchSettingsDescriptions.Faction(rules, rules.FactionCatalog!.Factions[0]).Body).EndsWith("Unit cap from Housing, at most 9.");
        AssertThat(MatchSettingsDescriptions.Faction(MatchConfig.LoadDefaultRules(), MatchConfig.AvailableFactions[0]).Body).EndsWith("Unit cap 24.");
    }
}

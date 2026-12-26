using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>A selected building offers what its Side has learned to do with it, and nothing before.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class KnowHowBarTests
{
    private static readonly DefinitionId _sawmill = new("sawmill");

    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void ThePlayerTiesTwoWorkshopsAndRingsForOneOfThem()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined")));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        EntityId mill = MatchStaging.AddFinished(match, SideId.Cyan, _sawmill, match.BesideHq(9f));
        EntityId other = MatchStaging.AddFinished(match, SideId.Cyan, _sawmill, match.BesideHq(14f));
        match.RunTicks(1);
        nav.PlayerInput.Selection.SelectSingleBuilding(match.GetBuildings(SideId.Cyan).First(building => building.Id == mill));
        KnowHowBar bar = nav.Hud!.SelectionView.KnowHowBar;
        Refresh();
        AssertThat(bar.Visible).IsFalse();

        match.Simulation!.StageTechnologies(SideId.Cyan, new DefinitionId("swing_crews"), new DefinitionId("rush_order"), new DefinitionId("master_works"));
        match.RunTicks(1);
        Refresh();
        AssertThat(bar.Partners.Contains(other)).IsTrue();
        bar.OnPartnerSelected(bar.Partners.ToList().IndexOf(other) + 1);
        bar.RushButton.InvokeClick();
        bar.MasterButton.InvokeClick();
        match.RunTicks(1);
        Refresh();

        AssertThat(match.LastView!.TryGetBuilding(mill, out BuildingView shown)).IsTrue();
        AssertThat(shown.KnowHow!.Partner).IsEqual(other);
        AssertThat(shown.KnowHow.RushSeconds).IsNotNull();
        AssertThat(bar.RushButton.Visible).IsFalse();
        AssertThat(shown.KnowHow.MasterPercent).IsNotNull();
        AssertThat(match.GetBuildings(SideId.Cyan).First(building => building.Id == mill).WorkSigns!.IsMasterShown).IsTrue();
        AssertThat(bar.StatusText).IsNotEmpty();

        void Refresh() => nav.Hud!.SelectionView.Refresh(nav.PlayerInput.Selection, match.GetSide(SideId.Cyan), match);
    }
}

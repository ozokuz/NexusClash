using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Construction;

/// <summary>A factory held over a Gas Vent of the Mineral Planet: the preview tells what it would run there, and the vent goes under it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class VentPlacementTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void ThePreviewSaysWhatAVentGivesBeforeTheFactoryCoversIt()
    {
        MatchSettings settings = MatchSettings.Default with { Environment = new DefinitionId("mineral_planet"), MapSeed = 4242 };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        Deposit vent = match.Deposits.First(deposit => deposit.Good == new DefinitionId("gas"));
        Vector3 spot = vent.GlobalPosition;
        match.SpawnUnit(SideId.Cyan, UnitIds.Worker, spot + new Vector3(5f, 0f, 3f));
        match.RunTicks(1);
        BuildingPlacementController placement = nav.PlacementController;
        placement.BeginPlacement(BuildingIds.MetalFactory);
        placement.SetProcess(false);

        AssertThat(HintAt(spot)).Contains("On a Gas Deposit: ").Contains(", no Wood");
        AssertThat(HintAt(spot + new Vector3(2f, 0f, 0f))).NotContains("Gas");
        AssertThat(placement.LastValidation.Reason).IsEqual(PlacementRejection.DepositNotCovered);
        placement.CancelPlacement();

        AssertThat(vent.IsRenderedForPlayer).IsTrue();
        AssertThat(match.TryPlaceBuilding(SideId.Cyan, BuildingIds.MetalFactory, spot, out _, out _)).IsTrue();
        match.RunTicks(1);
        nav.Arena!.FogOfWar.Redraw();
        AssertThat(vent.IsRenderedForPlayer).IsFalse();

        string HintAt(Vector3 at)
        {
            placement.UpdatePreviewAt(at, new Vector2(400f, 300f));
            nav.Hud!._Process(0.0);
            return nav.Hud.PlacementHint.ActionText;
        }
    }
}

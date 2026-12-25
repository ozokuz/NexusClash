using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.World;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>A factory with several recipes shows them as cards, and a click on one switches to it, for a Guest too.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class RecipeListTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_host);
        _host = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void ACardSwitchesTheFactoryToItsRecipe()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host, RecipeRules.Create());
        MatchController match = nav.MatchController;
        match.SetBotEnabled(false);
        match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        SelectionPanelView panel = nav.Hud!.SelectionView;
        Building metal = Finished(match, BuildingIds.MetalFactory);
        Building munitions = Finished(match, BuildingIds.MunitionsFactory);

        Select(nav, metal);
        AssertThat(panel.RecipeRow.IsVisibleInTree()).IsFalse();
        AssertThat(panel.RecipeList.Cards.Count).IsEqual(2);
        AssertThat(panel.RecipeList.Cards[0].IsActive).IsTrue();
        AssertThat(panel.RecipeList.Cards[1].Amounts.ByProducts).ContainsExactly((ShippedGoods.Crystal, "2"));

        panel.RecipeList.Cards[1].Button.InvokeClick();
        match.RunTicks(TickRate.TicksPerSecond);
        Select(nav, metal);

        AssertThat(match.Simulation!.GetBuilding(metal.Id).AutomaticFactory!.Recipe).IsEqual(RecipeRules.Second);
        AssertThat(panel.RecipeList.Cards[1].IsActive).IsTrue();

        Select(nav, munitions);
        AssertThat(panel.RecipeList.IsShown).IsFalse();
        AssertThat(panel.RecipeRow.IsVisibleInTree()).IsTrue();
    }

    [TestCase]
    public void AGuestSwitchesItsFactoryWithTheSameClick()
    {
        MatchController host = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D hostScene, RecipeRules.Create()).MatchController;
        _host = hostScene;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(200, 200, 200, 200));
        EntityId factory = LanTestHelper.PlaceOperational(host, SideId.Orange, BuildingIds.MetalFactory, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f));
        host.RunTicks(1);
        byte[] before = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.SwitchRecipe(SideId.Orange, factory, BuildingIds.MunitionsFactory)).Rejection)
            .IsEqual(OrderRejection.RecipeNotRunHere);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.SwitchRecipe(SideId.Orange, factory, RecipeRules.Second)).Succeeded).IsTrue();
        host.RunTicks(1);
        byte[] switching = LanTestHelper.SerializeLastTickForGuest(host);

        LanTestHelper.CleanupLanAndUi(_host);
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out Node3D guestScene, RecipeRules.Create());
        _host = guestScene;
        MatchController guest = nav.MatchController;
        RecipeList list = nav.Hud!.SelectionView.RecipeList;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, before);
        AssertThat(guest.TryGetBuilding(factory, out Building? drawn)).IsTrue();
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;

        nav.PlayerInput.Selection.SelectSingleBuilding(drawn!);
        list.Cards[1].Button.InvokeClick();

        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.SwitchRecipe);
        AssertThat(received.Target).IsEqual(factory);
        AssertThat(received.Definition).IsEqual(RecipeRules.Second);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, switching);
        nav.Hud.SelectionView.Refresh(nav.PlayerInput.Selection, guest.GetSide(SideId.Orange), guest);
        AssertThat(list.Cards[1].IsActive).IsTrue();
        AssertThat(drawn!.RecipeSwitchIcon!.Visible).IsTrue();
    }

    /// <summary>An enemy's building can't be selected, so what it switches to stands over it in the world, for as long as it is seen switching.</summary>
    [TestCase]
    public void AnEnemysSwitchIsMarkedOverItsBuilding()
    {
        MatchController host = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D hostScene, RecipeRules.Create()).MatchController;
        _host = hostScene;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(200, 200, 200, 200));
        EntityId factory = LanTestHelper.PlaceOperational(host, SideId.Orange, BuildingIds.MetalFactory, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f));
        LanTestHelper.WarpUnit(host.GetUnits(SideId.Cyan)[0], host.Simulation!.GetBuilding(factory).Position.ToGodot() + new Vector3(4f, 0f, 0f));
        host.RunTicks(1);
        AssertThat(host.TryGetBuilding(factory, out Building? drawn)).IsTrue();
        RecipeSwitchIcon icon = drawn!.RecipeSwitchIcon!;
        AssertThat(drawn.Shown!.Detail).IsNull();
        AssertThat(icon.Visible).IsFalse();

        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.SwitchRecipe(SideId.Orange, factory, RecipeRules.Second)).Succeeded).IsTrue();
        host.RunTicks(1);

        AssertThat(icon.Visible).IsTrue();
        AssertThat(icon.Good).IsEqual(GoodCatalog.GetIcon(ShippedGoods.Metal));

        host.RunTicks((int)(host.Simulation!.Mode.RecipeSwitchSeconds + 1f) * TickRate.TicksPerSecond);
        AssertThat(icon.Visible).IsFalse();
    }

    private static Building Finished(MatchController match, NexusClash.Simulation.Definitions.DefinitionId type)
    {
        Building building = UiTestHelper.PlacePlayerBuilding(match, type);
        MatchStaging.FinishConstruction(building);
        match.RunTicks(1);
        return building;
    }

    private static void Select(NavSceneRoot nav, Building building)
    {
        nav.PlayerInput.Selection.SelectSingleBuilding(building);
        nav.Hud!.SelectionView.Refresh(nav.PlayerInput.Selection, nav.MatchController.GetSide(SideId.Cyan), nav.MatchController);
    }
}

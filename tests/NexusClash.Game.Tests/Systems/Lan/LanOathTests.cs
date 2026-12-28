using System;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.RuleStates;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest sees its own offers and the Host's sworn Oath, and swears with the same clicks as the Host.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanOathTests
{
    private IDisposable? _rules;
    private Node3D? _sceneHost;

    [BeforeTest]
    public void SetUp() => _rules = OathRules.Install();

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        _rules?.Dispose();
    }

    private NavSceneRoot Play(NetworkRole role)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(role, out Node3D created, OathRules.Settings() with { Seats = MatchSeats.HostVsGuest }, SideId.Orange);
        _sceneHost = created;
        return nav;
    }

    [TestCase]
    public void AGuestSwearsOneOfItsOffersAndSeesTheHostsOath()
    {
        NavSceneRoot hostScene = Play(NetworkRole.LanHost);
        MatchController host = hostScene.MatchController;
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            MatchStaging.SetGoods(host, side, ShippedGoods.Of(500, 500, 500, 500, 500));
            LanTestHelper.PlaceOperational(host, side, OathRules.Stone, host.GetHq(side)!.GlobalPosition + new Vector3(0f, 0f, side == SideId.Cyan ? 9f : -9f));
        }

        host.RunTicks(1);
        RuleStatesView hostView = hostScene.Hud!.RuleStates;
        hostView.Refresh();
        AssertThat(UiTestHelper.OpenPanel(hostScene, HudPanelTable.RuleStates)).IsTrue();
        AssertThat(hostView.Others.Count).IsEqual(0);
        hostView.Own[0].ChooseButton.InvokeClick();
        hostView.Choices.Single(choice => choice.Choice == OathRules.TearItDown).Button.InvokeClick();
        host.RunTicks(1);
        byte[] offered = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.Choose(SideId.Orange, OathRules.TearItDown)).Succeeded).IsTrue();
        byte[] sworn = LanTestHelper.SerializeLastTickForGuest(host);
        hostView.Refresh();
        AssertThat(hostView.Others.Single().TitleText).IsEqual("Tear It Down");

        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchController guest = nav.MatchController;
        RuleStatesView view = nav.Hud!.RuleStates;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, offered);
        view.Refresh();
        AssertThat(UiTestHelper.OpenPanel(nav, HudPanelTable.RuleStates)).IsTrue();
        AssertThat(view.Others.Single().SideText).IsEqual("Cyan");
        AssertThat(view.Others[0].TitleText).IsEqual("Tear It Down");
        AssertThat(view.Own.Single().TitleText).IsEqual("Oaths on offer");

        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        view.Own[0].ChooseButton.InvokeClick();
        view.Choices.Single(choice => choice.Choice == OathRules.TearItDown).Button.InvokeClick();
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.Choose);
        AssertThat(received.Side).IsEqual(SideId.Orange);
        AssertThat(received.Definition).IsEqual(OathRules.TearItDown);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, sworn);
        view.Refresh();
        AssertThat(view.Own.Single().TitleText).IsEqual("Tear It Down");
        AssertThat(view.Choices).IsEmpty();
    }
}

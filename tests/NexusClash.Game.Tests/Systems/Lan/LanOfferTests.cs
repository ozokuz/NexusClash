using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Trade;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest reads an offer of the Host on the same card, and its answer reaches the Host.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanOfferTests
{
    private static readonly DefinitionId _planks = new("planks");

    private Node3D? _sceneHost;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void AGuestAnswersAnOfferOfTheHost()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        host.SetBotEnabled(false);
        TradeStaging.StageNeighbours(host);
        OrderOutcome made = LanTestHelper.SubmitAsGuest(host, SideId.Cyan, MatchOrder.MakeOffer(SideId.Cyan, new OfferTerms(SideId.Orange, [OfferItem.Of(_planks, 20)], [], 1, OfferRisk.Sender)));
        AssertThat(made.Rejection).IsEqual(OrderRejection.None);
        host.RunTicks(1);
        byte[] offered = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        LanTestHelper.ApplySerializedSnapshot(nav.MatchController.LanSync!, offered);
        OfferCard card = nav.Hud!.OfferCard;
        card.Refresh();
        AssertThat(card.Visible).IsTrue();
        AssertThat(card.GetsText).Contains("20");

        card.YesButton.InvokeClick();
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.AcceptOffer);
        AssertThat(received.Target).IsEqual(made.Created);
    }

    private NavSceneRoot Play(NetworkRole role)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined")));
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(role, out Node3D created);
        _sceneHost = created;
        return nav;
    }
}

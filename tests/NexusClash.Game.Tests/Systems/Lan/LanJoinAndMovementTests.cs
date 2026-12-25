using NexusClash.Simulation.Definitions;
using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Simulation.Orders;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Entities.Units.Worker;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Units;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Port of Unity's LanJoinAndMovementVerifier:
/// - Address parsing (IPv4, IPv4:port, localhost, invalid rejection) & local IPv4 resolution
/// - Match setup LAN Mode (copyable address + cancel) & Join Match (direct address entry + cancel)
/// - Opening stockpiles & Host Stockpile privacy across Guest snapshots
/// - Host snapshot filtering (only own entities + enemies in Current sight)
/// - Host move-order validation (side ownership + NavMesh reachability)
/// - Large StateSnapshot round-trip serialization
/// </summary>
[TestSuite]
public sealed class LanJoinAndMovementTests
{
    [TestCase]
    public void AddressParsingAndLocalIpv4Resolution()
    {
        AssertThat(LanSession.TryParseAddress("192.168.1.42", out string ip, out ushort port, out _)).IsTrue();
        AssertThat(ip).IsEqual("192.168.1.42");
        AssertThat(port).IsEqual(LanSession.DefaultPort);

        AssertThat(LanSession.TryParseAddress("127.0.0.1:17777", out ip, out port, out _)).IsTrue();
        AssertThat(ip).IsEqual("127.0.0.1");
        AssertThat(port).IsEqual((ushort)17777);

        AssertThat(LanSession.TryParseAddress("localhost:8888", out ip, out port, out _)).IsTrue();
        AssertThat(ip).IsEqual("127.0.0.1");
        AssertThat(port).IsEqual((ushort)8888);

        AssertThat(LanSession.TryParseAddress("", out _, out _, out string err)).IsFalse();
        AssertThat(err).IsNotEmpty();

        AssertThat(LanSession.TryParseAddress("not-an-ip", out _, out _, out err)).IsFalse();
        AssertThat(err).IsNotEmpty();

        AssertThat(LanSession.TryParseAddress("127.0.0.1:99999", out _, out _, out err)).IsFalse();
        AssertThat(err).IsNotEmpty();

        AssertThat(LanSession.ResolveLocalLanIpv4()).IsNotEmpty();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LanSessionAutoloadCoexistsWithIsolatedStandIn()
    {
        ushort port = LanTestHelper.FreePort();
        var autoload = LanSession.From(null);
        AssertThat(autoload).IsNotNull();
        AssertThat(autoload!.IsInsideTree()).IsTrue();
        AssertThat(autoload.Name.ToString()).IsEqual(LanSession.AutoloadName);

        var tree = (SceneTree)Engine.GetMainLoop();
        Node3D host = new() { Name = "LanStandInHost" };
        tree.Root.AddChild(host);
        LanSession standIn = new() { Name = "StandInLanSession" };
        try
        {
            host.AddChild(standIn);
            AssertThat(GodotObject.IsInstanceValid(standIn)).IsTrue();
            AssertThat(standIn.IsQueuedForDeletion()).IsFalse();

            AssertThat(standIn.StartGuest($"127.0.0.1:{port}")).IsTrue();
            AssertThat(standIn.IsLanGuest).IsTrue();
            AssertThat(autoload.Mode).IsEqual(NetworkRole.Solo);
            AssertThat(LanSession.From(host)).IsSame(autoload);
        }
        finally
        {
            standIn.ShutdownSession(silent: true);
            autoload.ShutdownSession(silent: true);
            host.GetParent()?.RemoveChild(host);
            host.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TitleLanFlowsCopyAddressAndCancel()
    {
        ushort port = LanTestHelper.FreePort();
        using System.IDisposable isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_title_lan_flows.cfg");
        Node3D? host = null;
        try
        {
            TitleSceneRoot scene = UiTestHelper.CreateTitleScene(out host);
            TitleScreenController title = scene.TitleController;
            LanSession session = LanSession.From(scene)!;

            // Host: Create Match, then Mode → LAN starts hosting with a copyable address.
            title.CreateMatchButton.InvokeClick();
            MatchSetupPanel setup = title.MatchSetup;
            setup.LanPort = port;
            setup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
            AssertThat(setup.HostAddressLabel.Text).Contains(":");
            AssertThat(session.Phase).IsEqual(LanSessionPhase.HostingWaiting);

            setup.CopyHostAddress();
            AssertThat(setup.LastCopiedHostAddress).IsEqual(setup.HostAddressLabel.Text);

            setup.Cancel();
            AssertThat(setup.IsOpen).IsFalse();
            AssertThat(session.Mode).IsEqual(NetworkRole.Solo);
            AssertThat(session.Phase).IsEqual(LanSessionPhase.Idle);

            // Guest: Join Match with a bad address keeps the dialog open.
            title.OpenJoinMatch();
            AssertThat(title.IsJoinMatchOpen).IsTrue();
            title.JoinMatch.AddressInput.Text = "invalid-addr";
            title.ConnectToHost();
            AssertThat(session.Mode).IsEqual(NetworkRole.Solo);
            AssertThat(session.LastError).IsNotEmpty();

            title.CancelJoinMatch();
            AssertThat(title.IsJoinMatchOpen).IsFalse();
            AssertThat(session.Mode).IsEqual(NetworkRole.Solo);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(host!);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void OpeningStockpilesAndStockpilePrivacyAcrossLanMatches()
    {
        GoodAmounts opening = ShippedGoods.Of(wood: 40, ore: 20, crystal: 8, metal: 0, ammo: 24);
        GoodAmounts hostPrivateGoods = ShippedGoods.Of(wood: 50, ore: 60, crystal: 70, metal: 80, ammo: 90);
        GoodAmounts guestRemaining = ShippedGoods.Of(wood: 20, ore: 10, crystal: 4);

        for (int matchNumber = 1; matchNumber <= 2; matchNumber++)
        {
            Node3D? hostRoot = null;
            Node3D? guestRoot = null;
            try
            {
                NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
                MatchController host = hostNav.Arena!.MatchController;

                AssertThat(host.GoodsOf(SideId.Cyan).Equals(opening)).IsTrue();
                AssertThat(host.GoodsOf(SideId.Orange).Equals(opening)).IsTrue();
                AssertStockpileBar(hostNav.Hud!.StockpileBar, opening);

                host.SetGoods(SideId.Cyan, hostPrivateGoods);
                AssertStockpileBar(hostNav.Hud.StockpileBar, hostPrivateGoods);

                byte[] openingBytes = LanTestHelper.SerializeGuestSnapshot(host.LanSync!);
                MatchSnapshot openingSnap = LanTestHelper.DeserializeGuestSnapshot(openingBytes);
                AssertThat(openingSnap.View.SideOf(SideId.Orange)!.Goods.Equals(opening)).IsTrue();

                byte[]? spentBytes = null;
                if (matchNumber == 1)
                {
                    AssertThat(host.TrySpendGoods(SideId.Orange, ShippedGoods.Of(wood: 20, ore: 10, crystal: 4, ammo: 24))).IsTrue();
                    spentBytes = LanTestHelper.SerializeGuestSnapshot(host.LanSync!);
                }

                LanTestHelper.CleanupLanAndUi(hostRoot);
                hostRoot = null;

                NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
                MatchController guest = guestNav.Arena!.MatchController;
                AssertStockpileBar(guestNav.Hud!.StockpileBar, default);

                LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, openingBytes);
                AssertStockpileBar(guestNav.Hud.StockpileBar, opening);
                if (spentBytes != null)
                {
                    LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, spentBytes);
                    AssertStockpileBar(guestNav.Hud.StockpileBar, guestRemaining);
                }

                AssertThat(guest.GoodsOf(SideId.Cyan).Equals(default(GoodAmounts))).IsTrue();
            }
            finally
            {
                LanTestHelper.CleanupLanAndUi(hostRoot);
                LanTestHelper.CleanupLanAndUi(guestRoot);
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HostSnapshotFilteringAndMoveValidation()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController match = nav.Arena!.MatchController;
            LanMatchSync sync = match.LanSync!;

            MatchView snap = sync.BuildGuestView();

            int guestUnits = 0, enemyUnits = 0;
            foreach (UnitView r in snap.Units)
            {
                if (r.Side == SideId.Orange)
                {
                    guestUnits++;
                }
                else
                {
                    enemyUnits++;
                }
            }
            int guestBuildings = 0, enemyBuildings = 0;
            foreach (BuildingView b in snap.Buildings)
            {
                if (b.Side == SideId.Orange)
                {
                    guestBuildings++;
                }
                else
                {
                    enemyBuildings++;
                }
            }

            AssertThat(guestUnits).IsEqual(4);
            AssertThat(enemyUnits).IsEqual(0);
            AssertThat(guestBuildings).IsEqual(1);
            AssertThat(enemyBuildings).IsEqual(0);

            Unit hostWorker = match.GetUnits(SideId.Cyan)[0];
            EntityId guestWorker = TestUnits.Of(match, SideId.Orange)[0].Id;
            Vector3 originalHostPos = hostWorker.GlobalPosition;

            LanTestHelper.WarpUnit(hostWorker, TestUnits.PositionOf(match, guestWorker) + new Vector3(-3f, 0f, -3f));
            snap = sync.BuildGuestView();
            int visibleEnemies = 0;
            foreach (UnitView r in snap.Units)
            {
                if (r.Side == SideId.Cyan)
                {
                    visibleEnemies++;
                }
            }
            AssertThat(visibleEnemies).IsEqual(1);

            LanTestHelper.WarpUnit(hostWorker, originalHostPos);
            snap = sync.BuildGuestView();
            visibleEnemies = 0;
            foreach (UnitView r in snap.Units)
            {
                if (r.Side == SideId.Cyan)
                {
                    visibleEnemies++;
                }
            }
            AssertThat(visibleEnemies).IsEqual(0);

            // Ownership rejection
            OrderOutcome badOwnerOutcome = LanTestHelper.SubmitAsGuest(match, SideId.Orange, MatchOrder.GroupMove(
                MatchOrderKind.Move, SideId.Orange, [hostWorker.Id], System.Numerics.Vector3.Zero, 1f, 0.5f));
            AssertThat(badOwnerOutcome.Applied).IsFalse();
            AssertThat(badOwnerOutcome.Refused).IsGreater(0);

            // Unreachable rejection
            OrderOutcome unreachableOutcome = LanTestHelper.SubmitAsGuest(match, SideId.Orange, MatchOrder.GroupMove(
                MatchOrderKind.Move, SideId.Orange, [guestWorker], new System.Numerics.Vector3(500f, 0f, 500f), 1f, 0.5f));
            AssertThat(unreachableOutcome.Applied).IsFalse();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    private static void AssertStockpileBar(StockpileBarView bar, GoodAmounts amounts)
    {
        bar.Refresh();
        foreach (DefinitionId good in GoodCatalog.All)
        {
            AssertThat(bar.AmountText(good)).IsEqual(amounts[good].ToString());
        }
    }
}

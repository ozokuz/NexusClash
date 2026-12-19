using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Screens.Title;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Port of Unity's LanJoinAndMovementVerifier:
/// - Address parsing (IPv4, IPv4:port, localhost, invalid rejection) & local IPv4 resolution
/// - Match setup LAN Mode (copyable address + cancel) & Join Match (direct address entry + cancel)
/// - Opening stockpiles & Host Stockpile privacy across Guest snapshots
/// - Host snapshot filtering (only own entities + enemies in Current sight)
/// - Host move-order validation (side ownership + NavMesh reachability)
/// - Large StateSnapshot round-trip serialization
/// - BotController disabled in LAN mode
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

            standIn.ConfigureModeForTesting(MatchMode.LanGuest, LanSessionPhase.Playing);
            AssertThat(standIn.IsLanGuest).IsTrue();
            AssertThat(autoload.Mode).IsEqual(MatchMode.Solo);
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
            setup.LanPort = 17781;
            setup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
            AssertThat(setup.HostAddressLabel.Text).Contains(":");
            AssertThat(session.Phase).IsEqual(LanSessionPhase.HostingWaiting);

            setup.CopyHostAddress();
            AssertThat(setup.LastCopiedHostAddress).IsEqual(setup.HostAddressLabel.Text);

            setup.Cancel();
            AssertThat(setup.IsOpen).IsFalse();
            AssertThat(session.Mode).IsEqual(MatchMode.Solo);
            AssertThat(session.Phase).IsEqual(LanSessionPhase.Idle);

            // Guest: Join Match with a bad address keeps the dialog open.
            title.OpenJoinMatch();
            AssertThat(title.IsJoinMatchOpen).IsTrue();
            title.JoinMatch.AddressInput.Text = "invalid-addr";
            title.ConnectToHost();
            AssertThat(session.Mode).IsEqual(MatchMode.Solo);
            AssertThat(session.LastError).IsNotEmpty();

            title.CancelJoinMatch();
            AssertThat(title.IsJoinMatchOpen).IsFalse();
            AssertThat(session.Mode).IsEqual(MatchMode.Solo);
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
        GoodAmounts opening = new(wood: 40, ore: 20, crystal: 8, metal: 0, ammo: 24);
        GoodAmounts hostPrivateGoods = new(wood: 50, ore: 60, crystal: 70, metal: 80, ammo: 90);
        GoodAmounts guestRemaining = new(wood: 20, ore: 10, crystal: 4);

        for (int matchNumber = 1; matchNumber <= 2; matchNumber++)
        {
            Node3D? hostRoot = null;
            Node3D? guestRoot = null;
            try
            {
                NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(MatchMode.LanHost, out hostRoot);
                MatchController host = hostNav.Arena!.MatchController;
                Stockpile hostStockpile = host.GetStockpile(SideId.Cyan);
                Stockpile guestStockpile = host.GetStockpile(SideId.Orange);

                AssertThat(hostStockpile.Amounts.Equals(opening)).IsTrue();
                AssertThat(guestStockpile.Amounts.Equals(opening)).IsTrue();
                AssertStockpileBar(hostNav.Hud!.StockpileBar, opening);

                hostStockpile.Reset(hostPrivateGoods);
                AssertStockpileBar(hostNav.Hud.StockpileBar, hostPrivateGoods);

                byte[] openingBytes = LanTestHelper.SerializeGuestSnapshot(host.LanSync!);
                LanStateSnapshot openingSnap = LanTestHelper.DeserializeGuestSnapshot(openingBytes);
                AssertThat(openingSnap.GuestStockpile.Equals(opening)).IsTrue();

                byte[]? spentBytes = null;
                if (matchNumber == 1)
                {
                    AssertThat(guestStockpile.TrySpend(new GoodAmounts(wood: 20, ore: 10, crystal: 4, ammo: 24))).IsTrue();
                    spentBytes = LanTestHelper.SerializeGuestSnapshot(host.LanSync!);
                }

                LanTestHelper.CleanupLanAndUi(hostRoot);
                hostRoot = null;

                NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(MatchMode.LanGuest, out guestRoot);
                MatchController guest = guestNav.Arena!.MatchController;
                AssertStockpileBar(guestNav.Hud!.StockpileBar, default);

                LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, openingBytes);
                AssertStockpileBar(guestNav.Hud.StockpileBar, opening);
                if (spentBytes != null)
                {
                    LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, spentBytes);
                    AssertStockpileBar(guestNav.Hud.StockpileBar, guestRemaining);
                }

                AssertThat(guest.GetStockpile(SideId.Cyan).Amounts.Equals(default(GoodAmounts))).IsTrue();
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
    public void HostSnapshotFilteringMoveValidationAndBotDisabled()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(MatchMode.LanHost, out hostRoot);
            MatchController match = nav.Arena!.MatchController;
            LanMatchSync sync = match.LanSync!;

            AssertThat(match.BotController != null && match.BotController.IsProcessing()).IsFalse();

            LanStateSnapshot snap = new();
            sync.BuildGuestSnapshot(snap);

            int guestRobots = 0, enemyRobots = 0;
            foreach (LanRobotState r in snap.Robots)
            {
                if (r.Side == SideId.Orange)
                {
                    guestRobots++;
                }
                else
                {
                    enemyRobots++;
                }
            }
            int guestBuildings = 0, enemyBuildings = 0;
            foreach (LanBuildingState b in snap.Buildings)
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

            AssertThat(guestRobots).IsEqual(4);
            AssertThat(enemyRobots).IsEqual(0);
            AssertThat(guestBuildings).IsEqual(1);
            AssertThat(enemyBuildings).IsEqual(0);

            Robot hostWorker = match.GetRobots(SideId.Cyan)[0];
            Robot guestWorker = match.GetRobots(SideId.Orange)[0];
            Vector3 originalHostPos = hostWorker.GlobalPosition;

            LanTestHelper.WarpRobot(hostWorker, guestWorker.GlobalPosition + new Vector3(-3f, 0f, -3f));
            sync.BuildGuestSnapshot(snap);
            int visibleEnemies = 0;
            foreach (LanRobotState r in snap.Robots)
            {
                if (r.Side == SideId.Cyan)
                {
                    visibleEnemies++;
                }
            }
            AssertThat(visibleEnemies).IsEqual(1);

            LanTestHelper.WarpRobot(hostWorker, originalHostPos);
            sync.BuildGuestSnapshot(snap);
            visibleEnemies = 0;
            foreach (LanRobotState r in snap.Robots)
            {
                if (r.Side == SideId.Cyan)
                {
                    visibleEnemies++;
                }
            }
            AssertThat(visibleEnemies).IsEqual(0);

            // Ownership rejection
            MoveOrderResult badOwner = sync.ExecuteValidatedMoveOrderForSide(
                SideId.Orange, new[] { hostWorker.NetId }, Vector3.Zero, sendFeedbackToGuest: false);
            AssertThat(badOwner.AnyAccepted).IsFalse();
            AssertThat(badOwner.RejectedCount).IsGreater(0);

            // Unreachable rejection
            MoveOrderResult unreachable = sync.ExecuteValidatedMoveOrderForSide(
                SideId.Orange, new[] { guestWorker.NetId }, new Vector3(500f, 0f, 500f), sendFeedbackToGuest: false);
            AssertThat(unreachable.AnyAccepted).IsFalse();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void LargeStateSnapshotRoundTripSerialization()
    {
        LanStateSnapshot original = new()
        {
            Sequence = 42,
            GuestStockpile = new GoodAmounts(wood: 123, ore: 45, crystal: 19, metal: 8, ammo: 60),
            GuestReservedRobotSlots = 2
        };

        for (int i = 1; i <= 48; i++)
        {
            original.Robots.Add(new LanRobotState
            {
                NetId = 100 + i,
                Side = i % 2 == 0 ? SideId.Orange : SideId.Cyan,
                Type = i % 3 == 0 ? RobotType.CombatRobot : RobotType.Worker,
                Position = new Vector3(i * 0.5f, 0f, -i * 0.25f),
                RotationY = (i * 15f) % 360f,
                CurrentHp = 70,
                MaxHp = 80,
                IsMoving = i % 2 == 0,
                WorkerState = WorkerState.Gathering,
                CargoType = RawResourceType.Crystal,
                CargoAmount = 3,
                AssignedStationNetId = 200,
                AssignedConstructionSiteNetId = 201,
                IsOneTimeDelivery = true,
                CombatState = CombatRobotState.Attacking,
                CurrentAmmo = 18,
                MagazineCapacity = 24,
                CombatStatusNote = "Low ammo"
            });
        }

        for (int i = 1; i <= 20; i++)
        {
            original.Buildings.Add(new LanBuildingState
            {
                NetId = 200 + i,
                Side = i % 2 == 0 ? SideId.Orange : SideId.Cyan,
                Type = BuildingType.WoodStation,
                Position = new Vector3(i, 0f, i),
                Footprint = new Vector2(3f, 3f),
                CurrentHp = 150,
                MaxHp = 160,
                IsUnderConstruction = i % 2 == 1,
                ConstructionProgress = 0.45f,
                ActiveBuilderCount = 2
            });
        }

        original.GuestAutoFactories.Add(new LanAutoFactoryState
        {
            BuildingNetId = 202,
            IsPaused = false,
            IsProducing = true,
            CycleDuration = 6f,
            CycleElapsed = 3f,
            BlockReason = ""
        });

        original.GuestRobotFactories.Add(new LanRobotFactoryState
        {
            BuildingNetId = 204,
            IsPaused = false,
            HasActiveBuild = true,
            ActiveRobotType = RobotType.CombatRobot,
            BuildDuration = 10f,
            BuildElapsed = 4.5f,
            BlockReason = RobotProductionBlockReason.None,
            BlockMessage = "",
            WaitingQueue = new List<RobotType> { RobotType.Worker, RobotType.CombatRobot }
        });

        using LanPacketWriter writer = new(8192);
        LanMessages.WriteStateSnapshot(writer, original);
        byte[] bytes = writer.ToArray();

        LanStateSnapshot decoded = new();
        using LanPacketReader reader = new(bytes);
        LanMessages.ReadStateSnapshot(reader, decoded);

        AssertThat(decoded.Sequence).IsEqual(original.Sequence);
        AssertThat(decoded.GuestStockpile.Equals(original.GuestStockpile)).IsTrue();
        AssertThat(decoded.GuestReservedRobotSlots).IsEqual(2);
        AssertThat(decoded.Robots.Count).IsEqual(48);
        AssertThat(decoded.Buildings.Count).IsEqual(20);
        AssertThat(decoded.GuestAutoFactories.Count).IsEqual(1);
        AssertThat(decoded.GuestRobotFactories.Count).IsEqual(1);
        AssertThat(decoded.GuestRobotFactories[0].WaitingQueue.Count).IsEqual(2);
        AssertThat(decoded.Robots[47].CombatStatusNote).IsEqual("Low ammo");
    }

    private static void AssertStockpileBar(StockpileBarView bar, GoodAmounts amounts)
    {
        foreach (GoodType good in GoodCatalog.All)
        {
            AssertThat(bar.AmountText(good)).IsEqual(amounts.Get(good).ToString());
        }
    }
}

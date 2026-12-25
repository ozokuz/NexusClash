using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest who bought a Side gives Orders for both of its Sides, and for no other. One whose Side was bought plays on in its partner's, together with the partner.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanBuyoutTests
{
    private static readonly MatchSettings _settings = BuyoutRules.FreeForAll(SeatOccupant.Host, SeatOccupant.Guest, SeatOccupant.Bot);

    private BuyoutRules? _rules;
    private Node3D? _sceneHost;

    [BeforeTest]
    public void SetUp() => _rules = new BuyoutRules();

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        _rules?.Dispose();
    }

    [TestCase]
    public void AGuestWithTwoSidesGivesOrdersForBoth()
    {
        MatchController host = Play(NetworkRole.LanHost, _settings, SideId.Orange);
        host.SetBotEnabled(false);
        BuyoutRules.BuyOut(host, SideId.Orange, SideId.Lime);
        byte[] bought = LanTestHelper.SerializeLastTickForGuest(host);

        // Over the wire: the Host answers for each Side the Guest names.
        AssertThat(Move(host, SideId.Orange)).IsTrue();
        AssertThat(Move(host, SideId.Lime)).IsTrue();
        AssertThat(Move(host, SideId.Cyan)).IsFalse();

        MatchController guest = Play(NetworkRole.LanGuest, _settings, SideId.Orange);
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, bought);
        AssertThat(guest.LocalSide).IsEqual(SideId.Orange);
        guest.PlayAs(SideId.Cyan);
        AssertThat(guest.LocalSide).IsEqual(SideId.Orange);
        guest.PlayAs(SideId.Lime);
        AssertThat(guest.LocalSide).IsEqual(SideId.Lime);
        AssertThat(guest.AreAllies(SideId.Lime, SideId.Orange)).IsTrue();
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        guest.Submit(MatchOrder.SellShare(guest.LocalSide, SideId.Orange, default));
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Side).IsEqual(SideId.Lime);
    }

    [TestCase]
    public void AGuestWhoseSideWasBoughtPlaysThePartnersSideTogetherWithIt()
    {
        MatchSettings settings = BuyoutRules.TwoVsTwo(SeatOccupant.Guest);
        MatchController host = Play(NetworkRole.LanHost, settings, BuyoutRules.Partner);
        host.SetBotEnabled(false);
        BuyoutRules.BuyOut(host, BuyoutRules.Rival, BuyoutRules.Partner);

        // The Host sees what the Guest has a Worker do, and orders another of the same Side itself.
        AssertThat(Move(host, BuyoutRules.Partner)).IsFalse();
        AssertThat(Move(host, SideId.Cyan)).IsTrue();
        UnitState[] workers = [.. TestUnits.Of(host, SideId.Cyan)];
        AssertThat(host.LastView!.TryGetUnit(workers[0].Id, out _)).IsTrue();
        host.Submit(MatchOrders.Queued(MatchOrderKind.Move, [], null, host.OnGround(TestUnits.PositionOf(host, workers[1].Id) + new Vector3(4f, 0f, -4f)), 1f, 0.5f)
            with
        { Side = SideId.Cyan, Units = [workers[1].Id] });
        host.RunTicks(1);
        AssertThat(TestUnits.State(host, workers[1].Id).Mover.IsMoving).IsTrue();
        GoodAmounts goods = host.GoodsOf(SideId.Cyan);
        byte[] both = LanTestHelper.SerializeLastTickForGuest(host);

        // Leaving gives up a Side of its own, never the partner's.
        host.LanSync!.ApplySurrenderFromGuest(BuyoutRules.Partner);
        AssertThat(host.IsDefeated(SideId.Cyan)).IsFalse();

        MatchController guest = Play(NetworkRole.LanGuest, settings, BuyoutRules.Partner);
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, both);
        AssertThat(guest.IsSpectating).IsFalse();
        AssertThat(guest.LocalSide).IsEqual(SideId.Cyan);
        AssertThat(guest.ControlledSeat).IsEqual(SideId.Cyan);
        AssertThat(guest.SideToSurrender).IsNull();
        AssertThat(guest.GoodsOf(SideId.Cyan)).IsEqual(goods);
        foreach (UnitState worker in workers[..2])
        {
            AssertThat(guest.LastView!.TryGetUnit(worker.Id, out UnitView shown) && shown.Detail?.Route?.Destination != null).IsTrue();
        }
    }

    /// <summary>True when a Worker of <paramref name="side"/> walks after the Guest's session sent the Host a Move for it.</summary>
    private static bool Move(MatchController host, SideId side)
    {
        UnitState worker = TestUnits.Of(host, side).First();
        Vector3 to = host.OnGround(TestUnits.PositionOf(host, worker.Id) + new Vector3(4f, 0f, 4f));
        int before = host.LanSync!.OrdersReceived;
        LanTestHelper.SendOrder(LanTestHelper.Partners[0], MatchOrders.Queued(MatchOrderKind.Move, [], null, to, 1f, 0.5f) with { Side = side, Units = [worker.Id] });
        AssertThat(LanTestHelper.PumpLoopback(() => host.LanSync.OrdersReceived > before)).IsTrue();
        host.RunTicks(1);
        return TestUnits.State(host, worker.Id).Mover.IsMoving;
    }

    private MatchController Play(NetworkRole role, MatchSettings settings, SideId seat)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(role, out Node3D created, settings, seat);
        _sceneHost = created;
        return nav.MatchController;
    }
}

using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Schemes on land: one that holds up work at a stake or a Construction site, and one that takes a toll on Freight.</summary>
public sealed class LandSchemeTests
{
    private static readonly Vector3 _spot = new(8f, 0f, 8f);

    /// <summary>The stake outlives it with all the time it had, and what was planned can be built then.</summary>
    [Fact]
    public void NobodyBuildsOnAHeldStakeOrPullsItOutAndItLosesNoTime()
    {
        Match match = TestLateSchemes.OnFlatGround();
        StakeState stake = StakeOf(match, SideId.Orange, _spot);
        long expiresAt = stake.ExpiresAt;
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Cyan, TestLateSchemes.Forgery, stake.Id));
        long played = match.Tick;

        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 90, ore: 90));
        EntityId puller = TestLand.WorkerAt(match, SideId.Orange, _spot);
        Assert.Equal(OrderRejection.PlaceHeld, Build(match, SideId.Orange, _spot));
        Assert.True(LandPreview.IsHeld(TestDeals.Seen(match, SideId.Orange), match.Definitions, match.Settings, stake.Id));
        Assert.Equal(OrderRejection.PlaceHeld, TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.PullStake, SideId.Orange, [puller], stake.Id)).Rejection);
        Leave(match, puller);

        TestLand.RunSeconds(match, TestLateSchemes.Seconds);

        Assert.InRange(stake.ExpiresAt - expiresAt, match.Tick - played - TickRate.TicksPerSecond, match.Tick - played + 2);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 90, ore: 90));
        Assert.Equal(OrderRejection.None, Build(match, SideId.Orange, _spot));
    }

    [Fact]
    public void AHeldConstructionSiteStandsStillAndGoesOnAfterwards()
    {
        Match match = TestLateSchemes.OnFlatGround();
        EntityId site = SiteOf(match, _spot);
        TestLand.RunSeconds(match, 1);
        float before = match.GetBuilding(site).ConstructionElapsed;
        Assert.True(before > 0f);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Cyan, TestLateSchemes.Forgery, site));

        TestLand.RunSeconds(match, TestLateSchemes.WorkerSeconds - 1);
        Assert.InRange(match.GetBuilding(site).ConstructionElapsed, before, before + 0.1f);

        // Its builder reads the forged stake meanwhile and needs no other Order.
        TestLand.RunSeconds(match, 2);
        Assert.True(match.GetBuilding(site).ConstructionElapsed > before + 0.5f);
    }

    /// <summary>The site is a building of its Side already. A stake is none.</summary>
    [Fact]
    public void AGuardAlsoCatchesOneOnAConstructionSiteThatTouchesItsBuilding()
    {
        Match match = TestLateSchemes.OnFlatGround();
        EntityId guarded = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, _spot);
        EntityId site = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, _spot + new Vector3(match.GetBuilding(guarded).Footprint.X, 0f, 0f), underConstruction: true);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Orange, TestSchemes.Guard, guarded));

        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Cyan, TestLateSchemes.Forgery, site));

        Assert.Empty(match.CardsInPlay);
        Assert.IsType<SenderExposed>(TestDeals.Seen(match, SideId.Lime).Market!.Ticker[^1]);
    }

    /// <summary>To build at once is the best answer to it, and must not cost the victim the name. The site rests from the next one as the stake would have.</summary>
    [Fact]
    public void ItsTellGoesOnAtTheSiteThatTakesThePlaceOfTheStake()
    {
        Match match = TestLateSchemes.OnFlatGround();
        StakeState stake = StakeOf(match, SideId.Orange, _spot);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Cyan, TestLateSchemes.Forgery, stake.Id));
        EntityId reader = TestLand.WorkerAt(match, SideId.Orange, _spot);
        TestLand.RunSeconds(match, TestLateSchemes.WorkerSeconds + 1);
        Leave(match, reader);
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 90, ore: 90));

        Assert.Equal(OrderRejection.None, Build(match, SideId.Orange, _spot));

        Assert.Empty(match.Stakes);
        EntityId site = Assert.Single(match.Buildings, building => building.Side == SideId.Orange && building.IsUnderConstruction).Id;
        Assert.Equal(site, Assert.Single(TestDeals.Seen(match, SideId.Orange).Tells).Building);
        Assert.Equal(OrderRejection.BuildingHitLately, TestLateSchemes.PlayAt(match, SideId.Lime, TestLateSchemes.Forgery, site));
        Assert.Equal(OrderRejection.None, TestMarketSchemes.Expose(match, SideId.Orange));
    }

    /// <summary>A Hero needs less time than a Worker, somebody else's people don't count, and neither does one that leaves again.</summary>
    [Theory]
    [InlineData(false, TestLateSchemes.WorkerSeconds)]
    [InlineData(true, TestLateSchemes.HeroSeconds)]
    public void WhoeverStandsAtItForLongEnoughEndsIt(bool isHero, int seconds)
    {
        Match match = TestTradingHero.OnFlatGround(TestTradingHero.Definitions(edit: economy => economy with { Schemes = TestLateSchemes.Schemes }));
        StakeState stake = StakeOf(match, SideId.Orange, _spot);
        TestLand.WorkerAt(match, SideId.Cyan, _spot);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Cyan, TestLateSchemes.Forgery, stake.Id));
        EntityId first = TestLand.WorkerAt(match, SideId.Orange, _spot);
        TestLand.RunSeconds(match, TestLateSchemes.WorkerSeconds - 1);
        Leave(match, first);
        TestLand.RunSeconds(match, 1);
        Assert.NotEmpty(match.CardsInPlay);

        Vector3 beside = _spot + new Vector3(2.5f, 0f, -1f);
        _ = isHero ? TestTradingHero.Spawn(match, beside, SideId.Orange).Id : match.SpawnUnit(SideId.Orange, TestMatches.Worker, beside);
        TestLand.RunSeconds(match, seconds - 0.5f);
        Assert.NotEmpty(match.CardsInPlay);
        TestLand.RunSeconds(match, 0.6f);

        Assert.Empty(match.CardsInPlay);
        Assert.Equal(OrderRejection.None, TestMarketSchemes.Expose(match, SideId.Orange));
    }

    /// <summary>Every load that passes is charged twice, whoever's it is, and the sender gets the other half. The Credits only change hands, and its Worth doesn't tell at once.</summary>
    [Fact]
    public void AGateTakesTheFreightOfEveryLoadThatPassesOnceMoreForItsSender()
    {
        Match match = TestLateSchemes.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(-18f, 0f, 0f));
        EntityId far = TestSchemes.Factory(match, SideId.Orange, new Vector3(18f, 0f, 0f));
        EntityId near = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, new Vector3(-10f, 0f, 0f));
        TestLand.RunSeconds(match, 1);
        Credits usual = match.FreightOf(far);
        Credits shortWay = match.FreightOf(near);
        Credits sender = TestLand.CreditsOf(match, SideId.Cyan);
        Credits payer = TestLand.CreditsOf(match, SideId.Orange);

        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Gate, new Vector3(4f, 0f, 0f)));
        Assert.Equal(usual + usual, match.FreightOf(far));
        Assert.Equal(shortWay, match.FreightOf(near));
        MatchView seen = TestDeals.Seen(match, SideId.Orange);
        Assert.Equal(usual + usual, LandPreview.FreightAt(seen, match.Definitions, match.Settings, SideId.Orange, seen.Buildings.Single(building => building.Id == far)));
        Assert.Equal((0, 1), LandPreview.FreightPassing(seen, match.Definitions, match.Settings, SideId.Lime, new Vector3(4f, 0f, 0f), TestLateSchemes.GateWidth));

        TestMatches.RunUntil(match, () => TestLand.CreditsOf(match, SideId.Cyan) > sender, TestLateSchemes.Seconds);
        Credits toll = TestLand.CreditsOf(match, SideId.Cyan) - sender;
        Assert.Equal(0, toll.Hundredths % usual.Hundredths);
        Assert.True(payer - TestLand.CreditsOf(match, SideId.Orange) >= toll + toll);
        TestLand.RunSeconds(match, 1);
        Assert.Equal(Credits.Of(5000), TestDeals.Seen(match, SideId.Lime).SideOf(SideId.Cyan)!.Worth!.Worth);

        TestLand.RunSeconds(match, TestLateSchemes.Seconds);
        Assert.Equal(usual, match.FreightOf(far));
    }

    /// <summary>However many stand on its way. Of two that cost the same it pays the first.</summary>
    [Fact]
    public void ALoadPaysOneGateAtMost()
    {
        Match match = TestLateSchemes.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(-18f, 0f, 0f));
        EntityId far = TestSchemes.Factory(match, SideId.Orange, new Vector3(18f, 0f, 0f));
        TestLand.RunSeconds(match, 1);
        Credits usual = match.FreightOf(far);
        Credits[] before = [TestLand.CreditsOf(match, SideId.Cyan), TestLand.CreditsOf(match, SideId.Lime)];

        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Gate, new Vector3(6f, 0f, 0f)));
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Lime, TestLateSchemes.Gate, new Vector3(-6f, 0f, 0f)));

        Assert.Equal(usual + usual, match.FreightOf(far));
        MatchView seen = TestDeals.Seen(match, SideId.Orange);
        Assert.Equal(usual + usual, LandPreview.FreightAt(seen, match.Definitions, match.Settings, SideId.Orange, seen.Buildings.Single(building => building.Id == far)));
        TestMatches.RunUntil(match, () => TestLand.CreditsOf(match, SideId.Cyan) > before[0], TestLateSchemes.Seconds);
        Assert.Equal(before[1], TestLand.CreditsOf(match, SideId.Lime));
    }

    /// <summary>A gate is no obstacle: in the only gap between the HQs every way stays open, for Units and for Goods. It isn't put where nobody walks, nor beside another.</summary>
    [Fact]
    public void AGateInTheLastGapClosesNoWay()
    {
        Match match = TestLateSchemes.OnFlatGround(MatchFormat.OneVsOne);
        for (float z = -22f; z <= 22f; z += 4f)
        {
            if (z != 2f)
            {
                match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(0f, 0f, z));
            }
        }

        EntityId walker = match.SpawnUnit(SideId.Orange, TestMatches.Worker, new Vector3(12f, 0f, 2f));
        TestLand.RunSeconds(match, 0.5f);
        Vector3 gap = new(0f, 0f, 2f);
        Assert.Equal(OrderRejection.NotOnAWay, TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Gate, new Vector3(0f, 0f, -6f)));
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Gate, gap));
        Assert.Equal(OrderRejection.GroundTaken, TestLateSchemes.PlayOn(match, SideId.Orange, TestLateSchemes.Gate, gap + new Vector3(2f, 0f, 0f)));

        TestMatches.Order(match, SideId.Orange, MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, [walker], new Vector3(-12f, 0f, 2f), 1f, 0.5f));
        TestLand.RunSeconds(match, TestLateSchemes.Seconds - 2);

        Assert.True(match.GetUnit(walker).Position.X < -8f);
    }

    /// <summary>Everybody sees both, for a stake and a gate stand in the open. Nobody is told whose they are.</summary>
    [Fact]
    public void EverybodySeesThemAndNobodyIsSentWhoPlayedThem()
    {
        Match match = TestLateSchemes.OnFlatGround(fogOfWar: true);
        StakeState stake = StakeOf(match, SideId.Orange, _spot);
        match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(-8f, 0f, 0f));
        TestLand.RunSeconds(match, 0.5f);
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayAt(match, SideId.Cyan, TestLateSchemes.Forgery, stake.Id));
        Assert.Equal(OrderRejection.None, TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Gate, new Vector3(-8f, 0f, 2f)));

        Assert.Equal([TestLateSchemes.Forgery, TestLateSchemes.Gate], TestLateSchemes.CardsSeenBy(match, SideId.Lime));
        MatchView lime = TestDeals.Seen(match, SideId.Lime);
        TellView tell = Assert.Single(lime.Tells);
        Assert.Equal((TellPlace.Ground, null), (tell.Place, tell.Sender));
        Assert.Equal(2, TestDeals.Seen(match, SideId.Orange).Tells.Count);
        Assert.Empty(TestDeals.Seen(match, SideId.Cyan).Tells);
    }

    /// <summary>Taken while somebody has read half of it.</summary>
    [Fact]
    public void AKeyframeKeepsTheirPlacesAndHowFarSomebodyHasRead()
    {
        Match match = TestLateSchemes.OnFlatGround();
        StakeState stake = StakeOf(match, SideId.Orange, _spot);
        TestLateSchemes.PlayAt(match, SideId.Cyan, TestLateSchemes.Forgery, stake.Id);
        TestLateSchemes.PlayOn(match, SideId.Cyan, TestLateSchemes.Gate, new Vector3(-8f, 0f, 2f));
        TestLand.WorkerAt(match, SideId.Orange, _spot);
        TestLand.RunSeconds(match, TestLateSchemes.WorkerSeconds / 2);
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        byte[] seen = MatchSnapshot.Encode(Observer.Observe(match, Viewer.Spectator), []);

        Match restored = TestLateSchemes.OnFlatGround();
        restored.RestoreKeyframe(keyframe);
        Assert.Equal(keyframe.StateHash, restored.ComputeStateHash());
        Assert.Equal(TestDeals.Seen(match: restored, null) with { Epoch = 0 }, MatchSnapshot.Decode(seen).View with { Epoch = 0 });
        TestLand.RunSeconds(match, TestLateSchemes.WorkerSeconds - 1);
        TestLand.RunSeconds(restored, TestLateSchemes.WorkerSeconds - 1);

        Assert.Equal(TestLateSchemes.Gate, Assert.Single(restored.CardsInPlay).Card);
        Assert.Equal(match.ComputeStateHash(), restored.ComputeStateHash());
    }

    private static StakeState StakeOf(Match match, SideId side, Vector3 at)
    {
        TestMatches.SetGoods(match, side, []);
        EntityId worker = TestLand.WorkerAt(match, side, at);
        Assert.True(TestLand.Stake(match, worker, TestMatches.MetalFactory, at).Succeeded);
        TestLand.RunSeconds(match, 1);
        StakeState stake = Assert.Single(match.Stakes);
        Leave(match, worker);
        return stake;
    }

    private static void Leave(Match match, EntityId unit) => TestMatches.Order(match, match.GetUnit(unit).Side, MatchOrder.DebugDestroy(match.GetUnit(unit).Side, unit));

    /// <summary>A Construction site of Orange with a Worker building it.</summary>
    private static EntityId SiteOf(Match match, Vector3 at)
    {
        EntityId site = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, at, underConstruction: true);
        EntityId worker = TestLand.WorkerAt(match, SideId.Orange, at);
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.ForUnits(MatchOrderKind.Build, SideId.Orange, [worker], site)).Succeeded);
        TestLand.RunSeconds(match, 2);
        return site;
    }

    private static OrderRejection Build(Match match, SideId side, Vector3 at) => TestMatches.Place(match, side, TestMatches.MetalFactory, at).Rejection;
}

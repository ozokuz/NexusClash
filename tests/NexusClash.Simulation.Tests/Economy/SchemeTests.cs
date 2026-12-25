using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Schemes in play: what stopping and guarding a building do, how long both are left alone afterwards, and what a Tell gives away.</summary>
public sealed class SchemeTests
{
    private static readonly Vector3 _spot = new(8f, 0f, 8f);

    [Fact]
    public void AStoppedBuildingWorksUntilTheNoticeIsOverAndKeepsWhatItWasMaking()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        TestLand.RunSeconds(match, 2);
        Hit(match, SideId.Cyan, factory);

        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds - 1);
        Assert.Equal(ProductionBlock.None, BlockOf(match, factory));
        TestLand.RunSeconds(match, 1.1f);
        Assert.Equal(ProductionBlock.Stopped, BlockOf(match, factory));
        float progress = match.GetBuilding(factory).AutomaticFactory!.Progress;
        Assert.True(progress > 0f);

        TestLand.RunSeconds(match, TestSchemes.StopSeconds - 1);
        Assert.Equal(progress, match.GetBuilding(factory).AutomaticFactory!.Progress);
        TestLand.RunSeconds(match, 1);
        Assert.Equal(ProductionBlock.None, BlockOf(match, factory));
        Assert.True(match.GetBuilding(factory).AutomaticFactory!.Progress > progress);
    }

    /// <summary>A Scheme does nothing to one's own Team, to a building that makes nothing, or to one nobody has found, and stays in the pocket then.</summary>
    [Fact]
    public void ASchemeThatCantHitItsTargetIsNotUsedUp()
    {
        Match match = TestSchemes.OnFlatGround(fogOfWar: true);
        EntityId own = TestSchemes.Factory(match, SideId.Cyan, -_spot);
        EntityId unseen = TestSchemes.Factory(match, SideId.Orange, new Vector3(20f, 0f, 20f));
        EntityId shed = match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(-14f, 0f, -8f));
        TestLand.WorkerAt(match, SideId.Cyan, new Vector3(-14f, 0f, -12f));
        TestSchemes.Give(match, SideId.Cyan, TestSchemes.Stop);
        TestLand.RunSeconds(match, 1);

        Assert.Equal(OrderRejection.FriendlyTarget, TestSchemes.Play(match, SideId.Cyan, TestSchemes.Stop, own));
        Assert.Equal(OrderRejection.InvalidTarget, TestSchemes.Play(match, SideId.Cyan, TestSchemes.Stop, unseen));
        Assert.Equal(OrderRejection.NothingToAffect, TestSchemes.Play(match, SideId.Cyan, TestSchemes.Stop, shed));
        Assert.Equal(OrderRejection.SchemeNotHeld, TestSchemes.Play(match, SideId.Cyan, TestSchemes.Guard, own));

        Assert.Equal([TestSchemes.Stop], match.BackMarket!.PocketOf(SideId.Cyan).Select(held => held.Scheme));
    }

    [Fact]
    public void ABuildingAndASideAreLeftAloneForAWhileAfterAHit()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId first = TestSchemes.Factory(match, SideId.Orange, _spot);
        EntityId second = TestSchemes.Factory(match, SideId.Orange, -_spot);
        Hit(match, SideId.Cyan, first);

        // Whoever sends it: the building rests from every Scheme, its Side from this one.
        TestSchemes.Give(match, SideId.Lime, TestSchemes.Stop);
        TestSchemes.Give(match, SideId.Lime, TestSchemes.Halt);
        Assert.Equal(OrderRejection.BuildingHitLately, TestSchemes.Play(match, SideId.Lime, TestSchemes.Halt, first));
        Assert.Equal(OrderRejection.SideHitLately, TestSchemes.Play(match, SideId.Lime, TestSchemes.Stop, second));

        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds + TestSchemes.BuildingRestSeconds - 1);
        Assert.Equal(OrderRejection.BuildingHitLately, TestSchemes.Play(match, SideId.Lime, TestSchemes.Halt, first));
        TestLand.RunSeconds(match, 1);
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Lime, TestSchemes.Halt, first));
        Assert.Equal(OrderRejection.SideHitLately, TestSchemes.Play(match, SideId.Lime, TestSchemes.Stop, second));
        TestLand.RunSeconds(match, TestSchemes.SameSchemeRestSeconds - TestSchemes.BuildingRestSeconds);
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Lime, TestSchemes.Stop, second));
    }

    [Fact]
    public void TheOwnerPaysTheCrewAndItIsBackAtOnceButTheTellStays()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        Hit(match, SideId.Cyan, factory);
        var pay = MatchOrder.BuyOffScheme(SideId.Orange, factory);
        Assert.Equal(OrderRejection.NothingToAffect, TestMatches.Order(match, SideId.Orange, pay).Rejection);
        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds);
        Credits before = TestLand.CreditsOf(match, SideId.Orange);

        Assert.Equal(OrderRejection.NotOwned, TestMatches.Order(match, SideId.Lime, MatchOrder.BuyOffScheme(SideId.Lime, factory)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, pay).Rejection);

        Assert.Equal(before - Credits.Of(60), TestLand.CreditsOf(match, SideId.Orange));
        Assert.Equal(ProductionBlock.None, BlockOf(match, factory));
        Assert.Equal(OrderRejection.None, Expose(match, SideId.Orange));
    }

    /// <summary>Only the victim can look into it, only while the Tell is there, and only once. It gets what the sender paid.</summary>
    [Fact]
    public void WhoeverFindsTheTellInTimeIsPaidWhatTheSchemeCostAndEveryoneReadsTheName()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        TestDebt.Give(match, SideId.Lime, 100, []);
        TestLand.RunSeconds(match, 1);
        Assert.Equal(OrderRejection.None, TestSchemes.Buy(match, SideId.Lime, TestSchemes.Stop));
        Assert.Equal(Credits.Of(30), TestLand.CreditsOf(match, SideId.Lime));
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Lime, TestSchemes.Stop, factory));
        EntityId tell = Assert.Single(TestDeals.Seen(match, SideId.Orange).Tells).Id;
        TestLand.RunSeconds(match, 1);
        Credits victim = TestLand.CreditsOf(match, SideId.Orange);

        Assert.Equal(OrderRejection.TellGone, TestMatches.Order(match, SideId.Cyan, MatchOrder.ExposeScheme(SideId.Cyan, tell)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Orange, MatchOrder.ExposeScheme(SideId.Orange, tell)).Rejection);
        Assert.Equal(OrderRejection.TellGone, TestMatches.Order(match, SideId.Orange, MatchOrder.ExposeScheme(SideId.Orange, tell)).Rejection);

        // It has 30 Credits left and pays 70 all the same, as with any other penalty.
        Assert.Equal(victim + Credits.Of(70), TestLand.CreditsOf(match, SideId.Orange));
        Assert.Equal(Credits.Of(-40), TestLand.CreditsOf(match, SideId.Lime));
        Assert.Equal(new SenderExposed(match.Tick - 2, SideId.Lime, SideId.Orange, TestSchemes.Stop, false), TestDeals.Seen(match, SideId.Cyan).Market!.Ticker[^1]);
    }

    [Fact]
    public void ATellFoundLateGivesNothing()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        Hit(match, SideId.Cyan, factory);
        EntityId tell = Assert.Single(TestDeals.Seen(match, SideId.Orange).Tells).Id;
        Credits before = TestLand.CreditsOf(match, SideId.Orange);

        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds + TestSchemes.StopSeconds);

        Assert.Equal(OrderRejection.TellGone, TestMatches.Order(match, SideId.Orange, MatchOrder.ExposeScheme(SideId.Orange, tell)).Rejection);
        Assert.Equal(before, TestLand.CreditsOf(match, SideId.Orange));
    }

    /// <summary>Victim and third Side are sent the same to the byte whoever sent it, before it is exposed; a Spectator is told.</summary>
    [Fact]
    public void NobodyIsSentWhoPlayedAScheme()
    {
        byte[][] SentAfterAHitBy(SideId sender)
        {
            Match match = TestSchemes.OnFlatGround(MatchFormat.FreeForAllFour);
            EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
            Hit(match, sender, factory);
            TestLand.RunSeconds(match, TestSchemes.NoticeSeconds);
            Assert.Equal(sender, Assert.Single(TestDeals.Seen(match, null).Tells).Sender);
            Assert.Empty(TestDeals.Seen(match, SideId.Magenta).Tells);
            Assert.Null(Assert.Single(TestDeals.Seen(match, SideId.Orange).Tells).Sender);
            return [Sent(match, SideId.Orange), Sent(match, SideId.Magenta)];
        }

        Assert.Equal(SentAfterAHitBy(SideId.Cyan), SentAfterAHitBy(SideId.Lime));

        static byte[] Sent(Match match, SideId side)
        {
            MatchView view = Observer.Observe(match, Viewer.Of(side));
            Assert.Equal(TestSchemes.Stop, Assert.Single(view.Cards).Card);
            return MatchSnapshot.Encode(view, []);
        }
    }

    /// <summary>The lantern guards what it stands by and what touches that, once. Whoever is caught pays and is named, and the building isn't counted as hit.</summary>
    [Fact]
    public void AGuardCatchesTheNextSchemeOnItsBuildingOrOneThatTouchesIt()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId guarded = TestSchemes.Factory(match, SideId.Orange, _spot);
        EntityId beside = TestSchemes.Factory(match, SideId.Orange, _spot + new Vector3(match.GetBuilding(guarded).Footprint.X, 0f, 0f));
        TestSchemes.Give(match, SideId.Orange, TestSchemes.Guard);
        TestSchemes.Give(match, SideId.Orange, TestSchemes.Guard);
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, SideId.Orange, TestSchemes.Guard, guarded));
        Assert.Equal(OrderRejection.AlreadySet, TestSchemes.Play(match, SideId.Orange, TestSchemes.Guard, guarded));
        Credits victim = TestLand.CreditsOf(match, SideId.Orange);

        Hit(match, SideId.Cyan, beside);

        Assert.Empty(match.CardsInPlay);
        Assert.Equal(victim + Credits.Of(140), TestLand.CreditsOf(match, SideId.Orange));
        SenderExposed news = Assert.IsType<SenderExposed>(TestDeals.Seen(match, SideId.Lime).Market!.Ticker[^1]);
        Assert.Equal((SideId.Cyan, true), (news.Side, news.WasCaught));

        Hit(match, SideId.Cyan, beside);
        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds);
        Assert.Equal(ProductionBlock.Stopped, BlockOf(match, beside));
    }

    [Fact]
    public void ARivalIsSentAGuardOnlyWithSomebodyNear()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        TestSchemes.Give(match, SideId.Orange, TestSchemes.Guard);
        TestSchemes.Play(match, SideId.Orange, TestSchemes.Guard, factory);
        TestLand.WorkerAt(match, SideId.Lime, _spot);

        Assert.Single(TestDeals.Seen(match, SideId.Orange).Cards);
        Assert.Single(TestDeals.Seen(match, SideId.Lime).Cards);
        Assert.Empty(TestDeals.Seen(match, SideId.Cyan).Cards);
    }

    /// <summary>Its crew stays where it is until the building works again.</summary>
    [Fact]
    public void TheCrewOfAStoppedBuildingCantBeSentElsewhere()
    {
        MatchDefinitions crewed = TestCrews.With(TestRetraining.With(TestLand.Definitions(economy: TestSchemes.Economy)));
        Match match = TestLand.OnFlatGround(definitions: crewed, factions: [TestRetraining.Village, TestFactions.Clankers]);
        EntityId bloomery = match.AddBuilding(SideId.Cyan, TestCrews.Bloomery, Vector3.Zero);
        TestCrews.CrewWith(match, bloomery, TestRetraining.Villager, 1);
        Hit(match, SideId.Orange, bloomery);
        TestLand.RunSeconds(match, TestSchemes.NoticeSeconds);

        Assert.Equal(OrderRejection.CrewHeld, TestCrews.Release(match, bloomery).Rejection);

        TestLand.RunSeconds(match, TestSchemes.StopSeconds);
        Assert.Equal(OrderRejection.None, TestCrews.Release(match, bloomery).Rejection);
    }

    /// <summary>Whoever owns the victim now finds the Tell in its place, unless that is the sender: then nobody is left to tell.</summary>
    [Theory]
    [InlineData(SideId.Lime, true)]
    [InlineData(SideId.Cyan, false)]
    public void AVictimBoughtOutMeanwhileLeavesItsTellToItsOwner(SideId buyer, bool canExpose)
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        TestBuyouts.Hold(match, buyer, SideId.Orange, 6);
        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds - 2);
        Hit(match, SideId.Cyan, factory);
        TestLand.RunSeconds(match, 3);
        Assert.Equal(buyer, match.OwnerOf(SideId.Orange));
        EntityId tell = Assert.Single(match.SchemeHits).Id;
        Credits before = TestLand.CreditsOf(match, buyer);
        Assert.Equal(canExpose ? [tell] : [], TestDeals.Seen(match, buyer).Tells.Select(seen => seen.Id));

        OrderRejection rejection = TestMatches.Order(match, buyer, MatchOrder.ExposeScheme(SideId.Orange, tell)).Rejection;

        Assert.Equal(canExpose ? OrderRejection.None : OrderRejection.TellGone, rejection);
        Assert.Equal(canExpose ? before + Credits.Of(140) : before, TestLand.CreditsOf(match, buyer));
        Assert.Equal(canExpose ? 1 : 0, TestDeals.Seen(match, null).Market!.Ticker.Count(entry => entry is SenderExposed));

        // The Scheme itself goes on either way, and no Branch buys or plays one of its own.
        TestLand.RunSeconds(match, 1);
        Assert.Equal(ProductionBlock.Stopped, BlockOf(match, factory));
        Assert.Equal(OrderRejection.IsBranch, TestMatches.Order(match, buyer, MatchOrder.PlayScheme(SideId.Orange, TestSchemes.Stop, factory)).Rejection);
    }

    [Fact]
    public void ASenderBoughtOutMeanwhileIsStillTheOneNamedAndItsOwnerPays()
    {
        Match match = TestSchemes.OnFlatGround();
        EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
        TestBuyouts.Hold(match, SideId.Lime, SideId.Cyan, 6);
        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds - 2);
        Hit(match, SideId.Cyan, factory);
        TestLand.RunSeconds(match, 3);
        Assert.Equal(SideId.Lime, match.OwnerOf(SideId.Cyan));
        Credits before = TestLand.CreditsOf(match, SideId.Lime);

        Assert.Equal(OrderRejection.None, Expose(match, SideId.Orange));

        Assert.Equal(before - Credits.Of(140), TestLand.CreditsOf(match, SideId.Lime));
        Assert.Equal(SideId.Cyan, TestDeals.Seen(match, SideId.Orange).Market!.Ticker.OfType<SenderExposed>().Single().Side);
    }

    [Fact]
    public void TheSchemesOfABoughtSideGoToItsOwnerAsFarAsThatHasRoom()
    {
        Match match = TestSchemes.OnFlatGround();
        TestSchemes.Give(match, SideId.Cyan, TestSchemes.Guard);
        TestSchemes.Give(match, SideId.Orange, TestSchemes.Stop);
        TestSchemes.Give(match, SideId.Orange, TestSchemes.Halt);

        TestBuyouts.BuyOut(match, SideId.Cyan, SideId.Orange);

        Assert.Equal([TestSchemes.Guard, TestSchemes.Stop], match.BackMarket!.PocketOf(SideId.Cyan).Select(held => held.Scheme));
        Assert.Empty(match.BackMarket.PocketOf(SideId.Orange));
    }

    /// <summary>With a partner still in play it sees with that one's eyes and plays its Side: its pocket and its Tells without a sender, and no more of the rivals than before. Alone it is a Spectator.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABoughtPlayerIsSentTheSecretsOfRivalsOnlyWithoutAPartnerLeft(bool withPartnerRules)
    {
        EconomyRecord economy = TestSchemes.Economy with { Partners = withPartnerRules ? TestPartners.Economy.Partners : null };
        Match match = TestBuyouts.OnFlatGround(MatchFormat.TwoVsTwo, economy: economy);
        EntityId partners = TestSchemes.Factory(match, TestPartners.Partner, _spot);
        EntityId rivals = TestSchemes.Factory(match, TestPartners.OtherRival, -_spot);
        TestBuyouts.Hold(match, TestPartners.Rival, SideId.Cyan, 6);
        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds);
        Assert.True(match.IsBranch(SideId.Cyan));
        Hit(match, TestPartners.Rival, partners);
        Hit(match, TestPartners.Partner, rivals);
        foreach (SideId side in MatchFormats.Sides(MatchFormat.TwoVsTwo).Where(side => side != SideId.Cyan))
        {
            TestSchemes.Give(match, side, TestSchemes.Guard);
        }

        MatchView seen = TestDeals.Seen(match, SideId.Cyan);

        Assert.All(seen.Sides.Where(side => side.Side != TestPartners.Partner), side => Assert.True(side is { Pocket: null, Books: null, Goods: null, MarketLines: null, Worth: null or { Parts: null } }));
        Assert.Equal(withPartnerRules, seen.SideOf(TestPartners.Partner)!.Pocket != null);
        Assert.Equal(withPartnerRules ? [TestPartners.Partner] : [], seen.Tells.Select(tell => tell.Victim));
        Assert.All(seen.Tells, tell => Assert.Null(tell.Sender));

        TestBuyouts.Hold(match, TestPartners.Rival, TestPartners.Partner, 6);
        TestLand.RunSeconds(match, TestBuyouts.FinalCallSeconds);
        Assert.NotNull(TestDeals.Seen(match, SideId.Cyan).SideOf(TestPartners.Rival)!.Pocket);
    }

    [Fact]
    public void AKeyframeKeepsTheStallThePocketsAndWhatIsInPlay()
    {
        Match match = Staged();
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        TestLand.RunSeconds(match, TestSchemes.RefillSeconds);
        ulong expected = match.ComputeStateHash();

        Match restored = TestSchemes.OnFlatGround();
        restored.RestoreKeyframe(keyframe);
        Assert.Equal(keyframe.StateHash, restored.ComputeStateHash());
        TestLand.RunSeconds(restored, TestSchemes.RefillSeconds);

        Assert.Equal(expected, restored.ComputeStateHash());
        Assert.Contains(restored.SchemeHits, hit => hit.IsExposed);

        static Match Staged()
        {
            Match match = TestSchemes.OnFlatGround();
            EntityId factory = TestSchemes.Factory(match, SideId.Orange, _spot);
            TestSchemes.Buy(match, SideId.Lime);
            Hit(match, SideId.Cyan, factory);
            Expose(match, SideId.Orange);
            return match;
        }
    }

    private static void Hit(Match match, SideId sender, EntityId building)
    {
        TestSchemes.Give(match, sender, TestSchemes.Stop);
        Assert.Equal(OrderRejection.None, TestSchemes.Play(match, sender, TestSchemes.Stop, building));
    }

    private static OrderRejection Expose(Match match, SideId victim) =>
        TestMatches.Order(match, victim, MatchOrder.ExposeScheme(victim, Assert.Single(TestDeals.Seen(match, victim).Tells).Id)).Rejection;

    private static ProductionBlock BlockOf(Match match, EntityId factory) => match.GetBuilding(factory).AutomaticFactory!.Block;
}

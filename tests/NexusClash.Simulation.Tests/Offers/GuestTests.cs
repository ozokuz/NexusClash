using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Offers;

/// <summary>People of one Side in the Shelter of another: Cyan's four Workers have no room at home, and Orange has a Shelter in the middle.</summary>
public sealed class GuestTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    [Fact]
    public void GuestsTakeRealPlacesAreLeftInPeaceAndGoHomeAtTheAllClear()
    {
        (Match match, EntityId shelter) = Begin();
        int free = PlacesIn(match, shelter);
        Assert.Equal(OrderRejection.OnlyInOmen, Ask(match, 4).Rejection);
        match.StageWeather(WeatherPhase.Omen);
        Assert.Equal(OrderRejection.TooFewPlaces, Answer(match, Ask(match, free + 1).Created).Rejection);
        Agree(match, 4);
        Assert.Equal((4, free - 4), (PlacesIn(match, shelter, Cyan), PlacesIn(match, shelter)));

        EntityId guard = TestCaster.Shooter(match, Orange, match.GetBuilding(shelter).Position + new Vector3(-4f, 0f, 2f));
        TestWeather.RingAndWait(match);

        Assert.Equal(4, match.UnitsInsideOf(shelter).Count(unit => unit.Side == Cyan));
        Assert.Equal(4, OffersOf(match, Cyan).Lodgings.Single().Used);
        Assert.Equal(OrderRejection.HasGuests, TestMatches.Order(match, Orange, MatchOrder.ForBuilding(MatchOrderKind.Deconstruct, Orange, shelter)).Rejection);
        TestMatches.Order(match, Orange, MatchOrder.ForBuilding(MatchOrderKind.ReleaseCrew, Orange, shelter));
        Assert.Equal(4, match.UnitsInsideOf(shelter).Count(unit => unit.Side == Cyan));
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 5f);
        Assert.Equal(OrderRejection.HasGuests, TestMatches.Order(match, Orange, MatchOrder.EndDeal(Orange, OffersOf(match, Orange).Lodgings.Single().Id)).Rejection);
        Assert.True(TestMatches.RunUntil(match, () => TestWeather.Outside(match).Length == 4, 10f), "They never came out.");

        TestMatches.RunTicks(match, 20 * TickRate.TicksPerSecond);
        Assert.All(TestWeather.Outside(match), unit => Assert.Equal(unit.MaxHp, unit.Hp));
        Assert.All(TestWeather.Outside(match), unit => Assert.True(unit.Position.X < match.GetUnit(guard).Position.X - 7f, $"One is still at {unit.Position}."));
        Assert.Equal(1, OffersOf(match, Cyan).Partners.Single().Kept);
    }

    /// <summary>A Storm goes on when the Shelter breaks: its guests are outside, and nobody shoots at them on the way to another place, neither when it lets them out nor once it is gone.</summary>
    [Fact]
    public void WhenTheHostLosesTheShelterItsGuestsAreOut()
    {
        (Match match, EntityId shelter) = Begin();
        match.StageWeather(WeatherPhase.Omen);
        Agree(match, 4);
        TestCaster.Shooter(match, Orange, match.GetBuilding(shelter).Position + new Vector3(6f, 0f, 6f));
        TestWeather.RingAndWait(match);
        match.StageWeather(WeatherPhase.Storm);

        BuildingState building = match.GetBuilding(shelter);
        building.TakeDamage(building.Hp - (int)(building.MaxHp * match.Definitions.Rules.EvacuateBelowHpShare) - 1, 0f);
        EntityId[] guests = [.. match.UnitsInsideOf(shelter).Select(unit => unit.Id)];
        EntityId raider = TestCaster.Shooter(match, Cyan, new Vector3(-8f, 0f, -2f));
        TestMatches.Order(match, Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, Cyan, [raider], shelter));
        Assert.True(TestMatches.RunUntil(match, () => building.IsClosedToUnits, 5f), "Nothing drove them out.");
        List<DealEnded> heard = [];
        for (int i = 0; i < 3 * TickRate.TicksPerSecond; i++)
        {
            if (i == 2 * TickRate.TicksPerSecond)
            {
                match.Submit(Orange, MatchOrder.DebugDestroy(Orange, shelter));
            }

            TickResult tick = match.Step();
            heard.AddRange(tick.Events.OfType<DealEnded>());
            Assert.DoesNotContain(tick.Events.OfType<ShotFired>(), shot => guests.Contains(shot.Target));
        }

        Assert.All(guests, guest => Assert.False(match.IsHostile(match.GetUnit(guest), Orange)));
        Assert.Equal([(Orange, DealEnd.PlaceLost), (Cyan, DealEnd.PlaceLost)], heard.Select(ended => (ended.Side, ended.End)));
    }

    /// <summary>A Host can't call people in to have them shot: also those who are only on their way are left in peace when it sends them off. But a guest who fights its Host is a guest no more.</summary>
    [Fact]
    public void WhoeverIsSentAwayIsLeftInPeaceUntilItFights()
    {
        (Match match, EntityId shelter) = Begin();
        match.StageWeather(WeatherPhase.Omen);
        Agree(match, 4);
        EntityId fighter = TestCaster.Shooter(match, Cyan, new Vector3(-12f, 0f, 2f));
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.TakeShelter(Cyan, [fighter], shelter)).Succeeded);
        TestMatches.RunTicks(match, 1);
        match.Submit(Orange, MatchOrder.DebugDestroy(Orange, shelter));
        match.Submit(Orange, MatchOrder.EndDeal(Orange, OffersOf(match, Orange).Lodgings.Single().Id));
        TestMatches.RunTicks(match, 1);
        Assert.False(match.IsHostile(match.GetUnit(fighter), Orange));

        BuildingState hq = match.Buildings.First(building => building.Side == Orange);
        TestMatches.Order(match, Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, Cyan, [fighter], hq.Id));
        Assert.True(TestMatches.RunUntil(match, () => hq.Hp < hq.MaxHp, 30f));
        TestMatches.Order(match, Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, Cyan, [fighter], new Vector3(-12f, 0f, 2f), 0f, 0.5f));
        TestMatches.RunTicks(match, 1);
        Assert.True(match.IsHostile(match.GetUnit(fighter), Orange));
    }

    /// <summary>Places paid for with Goods are one deal: whoever calls off either part before the Storm calls off both, and is remembered for it once.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CallingOffPlacesForGoodsBeforeTheStormEndsBothParts(bool byPlaces)
    {
        var trade = TestOffers.Begin();
        trade.Match.StageWeather(WeatherPhase.Omen);
        EntityId goods = trade.Agree(WoodForPlaces);
        EntityId places = trade.OffersOf(Cyan).Lodgings.Single().Id;

        Assert.Equal(OrderRejection.None, TestMatches.Order(trade.Match, Orange, MatchOrder.EndDeal(Orange, byPlaces ? places : goods)).Rejection);

        OffersView left = trade.OffersOf(Cyan);
        Assert.DoesNotContain(left.Deals, deal => deal.End == null);
        Assert.Empty(left.Lodgings);
        Assert.Equal((0, 1), (left.Partners.Single().Kept, left.Partners.Single().Broken));
    }

    /// <summary>Once the Storm is on the places are used, so nobody gets out of the deal by then, and what was promised for them is brought when Carts drive again.</summary>
    [Fact]
    public void FromTheStormOnThePlacesAreKeptAndTheGoodsAreOwed()
    {
        var trade = TestOffers.Begin();
        Match match = trade.Match;
        match.StageWeather(WeatherPhase.Omen);
        EntityId goods = trade.Agree(WoodForPlaces);
        EntityId places = trade.OffersOf(Cyan).Lodgings.Single().Id;
        int theirs = trade.Has(Orange, TestCarts.Wood);
        match.StageWeather(WeatherPhase.Storm, secondsLeft: 2f);

        Assert.False(trade.OffersOf(Cyan).Deals.Single().CanCallOff);
        Assert.All(new[] { Cyan, Orange }, side => Assert.All(new[] { goods, places }, part => Assert.Equal(OrderRejection.PaysForPlaces, CallOff(side, part))));
        Assert.True(TestMatches.RunUntil(match, () => !match.IsStormOn, 5f));
        Assert.Equal(OrderRejection.PaysForPlaces, CallOff(Cyan, goods));

        trade.RunUntil(() => trade.OffersOf(Cyan).Deals.Count == 0, 200f);
        Assert.Equal(theirs + 10, trade.Has(Orange, TestCarts.Wood));

        OrderRejection CallOff(SideId side, EntityId part) => TestMatches.Order(match, side, MatchOrder.EndDeal(side, part)).Rejection;
    }

    /// <summary>A host can't take the Goods and then the places.</summary>
    [Fact]
    public void AHostThatWasPaidCannotTakeThePlacesBack()
    {
        var trade = TestOffers.Begin();
        trade.Match.StageWeather(WeatherPhase.Omen);
        trade.Agree(WoodForPlaces);
        trade.RunUntil(() => trade.OffersOf(Cyan).Deals.Count == 0, 80f);
        EntityId places = trade.OffersOf(Cyan).Lodgings.Single().Id;

        Assert.Equal(OrderRejection.PaysForPlaces, TestMatches.Order(trade.Match, Orange, MatchOrder.EndDeal(Orange, places)).Rejection);
        Assert.Equal(OrderRejection.None, TestMatches.Order(trade.Match, Cyan, MatchOrder.EndDeal(Cyan, places)).Rejection);
    }

    private static OfferTerms WoodForPlaces => new(Orange, [OfferItem.Of(TestCarts.Wood, 10)], [OfferItem.Places(2)], 1, OfferRisk.Sender);

    /// <summary>A Side sees its own people inside, and nobody else there, and calls out whom it wants.</summary>
    [Fact]
    public void AGuestCallsItsPeopleOutOneByOne()
    {
        (Match match, EntityId shelter) = Begin();
        match.StageWeather(WeatherPhase.Omen);
        Agree(match, 4);
        TestWeather.RingAndWait(match);
        LodgerView[] inside = [.. OffersOf(match, Cyan).Lodgings.Single().Lodgers];
        Assert.Equal(match.UnitsInsideOf(shelter).Where(unit => unit.Side == Cyan).Select(unit => unit.Id), inside.Select(lodger => lodger.Unit.Id));
        Assert.Empty(OffersOf(match, Orange).Lodgings.Single().Lodgers);
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(Cyan)));
        Assert.Equal(inside, MatchViewCodec.Read(new PacketReader(writer.ToArray())).SideOf(Cyan)!.Offers!.Lodgings.Single().Lodgers);

        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ReleaseCrew(Cyan, shelter, [inside[0].Unit.Id])).Succeeded);

        Assert.Equal(3, OffersOf(match, Cyan).Lodgings.Single().Lodgers.Count);
        Assert.False(match.IsHostile(match.GetUnit(inside[0].Unit.Id), Orange));

        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ReleaseCrew(Cyan, shelter, [])).Succeeded);
        Assert.Empty(OffersOf(match, Cyan).Lodgings.Single().Lodgers);
        Assert.Equal(OrderRejection.NotInCrew, TestMatches.Order(match, Cyan, MatchOrder.ReleaseCrew(Cyan, shelter, [])).Rejection);
    }

    /// <summary>A hurt guest whose Side sounds the all-clear early rests at home, and takes no bed of its rival.</summary>
    [Fact]
    public void AHurtGuestGoesHomeAtAnEarlyAllClear()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers);
        EntityId theirs = match.AddBuilding(Orange, match.FactionOf(Orange).Hq, new Vector3(6f, 0f, 0f));
        match.StageWeather(WeatherPhase.Omen);
        Agree(match, 2);
        EntityId guest = TestColonies.WorkersOf(match)[0];
        Assert.True(TestMatches.Order(match, Cyan, MatchOrder.TakeShelter(Cyan, [guest], theirs)).Succeeded);
        TestInfirmaries.Wound(match, guest);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, theirs, [guest]), 40f), "It never came.");
        TestMatches.Order(match, Cyan, MatchOrder.Bell(Cyan, rings: true));

        TestWeather.AllClear(match);

        Assert.Empty(match.UnitsInsideOf(theirs));
        Assert.True(TestMatches.RunUntil(match, () => TestInfirmaries.LiesIn(match, TestColonies.HqOf(match), guest), 60f), "It never got to a bed of its own.");
    }

    /// <summary>A few places are no way through for an army: once others come out, those who left before them are left in peace no longer.</summary>
    [Fact]
    public void NoMorePeopleAreLeftInPeaceThanHavePlaces()
    {
        (Match match, EntityId shelter) = Begin();
        match.StageWeather(WeatherPhase.Omen);
        Agree(match, 2);
        EntityId[] people = TestColonies.WorkersOf(match);

        foreach (EntityId[] pair in people.Chunk(2))
        {
            Assert.True(TestMatches.Order(match, Cyan, MatchOrder.TakeShelter(Cyan, pair, shelter)).Succeeded);
            Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, shelter, pair), 40f), "They never came.");
            Assert.True(TestMatches.Order(match, Cyan, MatchOrder.ReleaseCrew(Cyan, shelter, [])).Succeeded);
            Assert.All(pair, id => Assert.False(match.IsHostile(match.GetUnit(id), Orange)));
        }

        Assert.Equal(people[..2], people.Where(id => match.IsHostile(match.GetUnit(id), Orange)));
    }

    /// <summary>An offer of places is for the Omen: when the Storm breaks, it is gone.</summary>
    [Fact]
    public void TheStormEndsAnOfferOfPlaces()
    {
        (Match match, _) = Begin();
        match.StageWeather(WeatherPhase.Omen);
        Ask(match, 2);
        match.StageWeather(WeatherPhase.Storm);

        TestMatches.RunTicks(match, TickRate.TicksPerSecond);

        Assert.Empty(OffersOf(match, Orange).Open);
    }

    private static (Match, EntityId Shelter) Begin()
    {
        Match match = TestColonies.Begin(TestFactions.Clankers, changes: "modes.long_combined.Weather.HqPlaces=0");
        match.AddBuilding(Orange, match.FactionOf(Orange).Hq, new Vector3(22f, 0f, -14f));
        return (match, match.AddBuilding(Orange, TestWeather.Shelter, Vector3.Zero));
    }

    private static int PlacesIn(Match match, EntityId shelter, SideId side = Orange) => match.FreeShelterIn(match.GetBuilding(shelter), side);

    private static OrderOutcome Ask(Match match, int places) =>
        TestMatches.Order(match, Cyan, MatchOrder.MakeOffer(Cyan, new OfferTerms(Orange, [], [OfferItem.Places(places)], 1, OfferRisk.Sender)));

    private static OrderOutcome Answer(Match match, EntityId offer) => TestMatches.Order(match, Orange, MatchOrder.AnswerOffer(Orange, offer, true));

    private static void Agree(Match match, int places)
    {
        foreach (OfferCardView open in OffersOf(match, Cyan).Open)
        {
            TestMatches.Order(match, Cyan, MatchOrder.WithdrawOffer(Cyan, open.Id));
        }

        OrderOutcome yes = Answer(match, Ask(match, places).Created);
        Assert.True(yes.Succeeded, $"No places: {yes.Rejection}.");
    }

    private static OffersView OffersOf(Match match, SideId side) => TestTiers.SideAsSeenBy(match, side, side).Offers!;
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>What a Bot is given to decide by. What it isn't given it can't use, so this holds whatever it decides.</summary>
public sealed class BotSightTests
{
    /// <summary>Two matches that differ in nothing but who sent the Schemes look the same to the Bot that has to find out.</summary>
    [Fact]
    public void ABotIsGivenTheSameWhoeverSentTheSchemes()
    {
        BusinessWorld[] desks = [.. new[] { SideId.Orange, SideId.Lime }.Select(sender =>
        {
            Match match = TestMarketSchemes.OnFlatGround();
            TestBuyouts.Hold(match, SideId.Orange, SideId.Cyan, 1);
            TestBuyouts.Hold(match, SideId.Lime, SideId.Cyan, 1);
            Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, sender, TestMarketSchemes.Dearer, ShippedGoods.Ore));
            Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, sender, TestMarketSchemes.Cheaper, ShippedGoods.Wood));
            Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, sender, TestMarketSchemes.Rumour, SideId.Cyan));
            return TestBots.DeskOf(match, SideId.Cyan);
        })];

        Assert.NotEmpty(desks[0].Sight.View!.Tells);
        AssertAlike(desks[0], desks[1]);
    }

    /// <summary>The Shares a gentleman bought: neither the ticker nor the list of holders has his name for anybody but whoever sent him.</summary>
    [Fact]
    public void ABotIsGivenTheSameWhoeverTheGentlemanBuysFor()
    {
        BusinessWorld[] desks = [.. new[] { SideId.Orange, SideId.Lime }.Select(sender =>
        {
            Match match = TestMarketSchemes.OnFlatGround();
            Assert.Equal(OrderRejection.None, TestMarketSchemes.PlayOn(match, sender, TestMarketSchemes.Gentleman, sender));
            Assert.Equal(OrderRejection.None, TestShares.Buy(match, sender, SideId.Cyan));
            return TestBots.DeskOf(match, SideId.Cyan);
        })];

        SideId?[][] holders = [.. desks.Select(desk => desk.KnownHoldersOf(desk.Match.SharesOf(SideId.Cyan)!))];
        Assert.Contains(SideId.Neutral, holders[0]);
        Assert.Equal(holders[0], holders[1]);
        AssertAlike(desks[0], desks[1]);
    }

    [Fact]
    public void ABotIsGivenTheSameHoweverStrongTheShockWillBe()
    {
        BusinessWorld[] desks = [.. new[] { true, false }.Select(isHard =>
        {
            Match match = TestShocks.OnFlatGround(isHard);
            TestShocks.RunTo(match, TestShocks.FirstAt - 2);
            return TestBots.DeskOf(match, SideId.Cyan);
        })];

        Assert.Null(desks[0].Sight.View!.Shocks!.Forecast!.IsHard);
        AssertAlike(desks[0], desks[1]);
    }

    /// <summary>No property or method of the desk, nor of anything it hands out, leads to a type that holds what is secret.</summary>
    [Fact]
    public void NothingADirectorIsHandedLeadsToTheMatch()
    {
        Type[] secret = [typeof(Match), typeof(Market), typeof(MarketTicker), typeof(BackMarket), typeof(AuctionHouse), typeof(SchemeHit), typeof(Forecast), typeof(SideShares), typeof(CardInPlay), typeof(MatchStartSettings), typeof(MatchRandom)];
        HashSet<Type> reached = [];
        Queue<Type> open = new([typeof(IDesk)]);
        while (open.TryDequeue(out Type? type))
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (Type next in type.GetProperties(Any).Select(property => property.PropertyType).Concat(type.GetMethods(BindingFlags.Instance | BindingFlags.Public).Select(method => method.ReturnType)).SelectMany(Parts))
            {
                if (next.Assembly == typeof(Match).Assembly && reached.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        Assert.Contains(typeof(MatchView), reached);
        Assert.Empty(reached.Intersect(secret));
    }

    private static IEnumerable<Type> Parts(Type type) => type.IsGenericType ? type.GetGenericArguments().SelectMany(Parts).Append(type) : type.HasElementType ? Parts(type.GetElementType()!) : [type];

    private static void AssertAlike(BusinessWorld one, BusinessWorld other)
    {
        Assert.Equal(one.Sight.View! with { Fog = null }, other.Sight.View! with { Fog = null });
        Assert.Equal(one.News, other.News);
        Assert.Equal(one.Cash, other.Cash);
    }
}

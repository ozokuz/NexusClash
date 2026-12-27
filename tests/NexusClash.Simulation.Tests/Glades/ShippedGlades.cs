using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Glades.Perils;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>The Glades as they are shipped, in both modes, and what has to hold for each: Goods add up, Guests are told what the Host knows for them, and a Keyframe has all of it.</summary>
internal static class ShippedGlades
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;
    public static readonly DefinitionId ShortEconomy = new("short_economy");

    public static GladesRecord Of(DefinitionId mode) => ShippedDefinitions.Create().ModeOrDefault(mode).Glades!;

    public static TheoryData<string> IdsIn(DefinitionId mode) => [.. Of(mode).Catalogue.Select(glade => glade.Id.Value)];

    public static void Check(Match match, System.Func<Match> create, DefinitionId choice)
    {
        Assert.True(match.FindGoodsError() == null, $"\"{choice}\": {match.FindGoodsError()}");

        // Moods are looked at once a second, and a match from a Keyframe looks at once.
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        foreach (SideId? seat in new SideId?[] { Cyan, Orange, null })
        {
            MatchView seen = TestDeals.Seen(match, seat);
            using PacketWriter writer = new();
            MatchViewCodec.Write(writer, seen);
            MatchView sent = MatchViewCodec.Read(new PacketReader(writer.ToArray()));
            Assert.Equal(seen.Glades, sent.Glades);
            Assert.Equal(seen.Units, sent.Units);
        }

        TestKeyframes.AssertPlaysOn(match, create, each => TestMatches.RunTicks(each, 5 * TickRate.TicksPerSecond));
        Assert.True(match.FindGoodsError() == null, $"\"{choice}\" later: {match.FindGoodsError()}");
    }
}

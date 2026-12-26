using System;
using System.Linq;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Bot.Business;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Short Economy with one kind of Bot for tests of what Bots do with Schemes, shocks and Patents, and the desk such a Bot sits at.</summary>
internal static class TestBots
{
    public static readonly DefinitionId Mode = new("short_economy");
    public static readonly DefinitionId Schemer = new("test_schemer");

    /// <summary>The shipped rules, with a character that is a Miller but for <paramref name="character"/>, in an economy changed by <paramref name="economy"/>.</summary>
    public static MatchDefinitions Definitions(Func<BotCharacterRecord, BotCharacterRecord>? character = null, Func<EconomyRecord, EconomyRecord>? economy = null)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        return shipped.With(modes: [.. shipped.Modes.Select(mode => mode.Id != Mode ? mode : mode with
        {
            Economy = economy == null ? mode.Economy : economy(mode.Economy!),
            BusinessBot = mode.BusinessBot! with { Characters = [(character ?? (same => same))(mode.BusinessBot.Characters[0] with { Id = Schemer })] },
        })]);
    }

    public static MatchBot Bot(SideId side) => new(side, character: Schemer);

    /// <summary>A match with Bots of <see cref="Definitions"/> in the Seats of <paramref name="bots"/>, and nobody in the others.</summary>
    public static (Match Match, MatchRunner Runner) Start(
        Func<BotCharacterRecord, BotCharacterRecord>? character = null, Func<EconomyRecord, EconomyRecord>? economy = null, params SideId[] bots)
    {
        Match match = BotMatches.CreateMatch(5, catalogue: Definitions(character, economy), mode: Mode);
        return (match, new MatchRunner(match, [.. bots.Select(Bot)], record: false));
    }

    /// <summary>What a Bot in the Seat of <paramref name="side"/> is given to decide by.</summary>
    public static BusinessWorld DeskOf(Match match, SideId side, MarketOutlook? outlook = null)
    {
        BusinessBotRecord rules = ShippedDefinitions.Create().ModeOrDefault(Mode).BusinessBot!;
        BusinessWorld desk = new(match, side, new Silent(), rules, rules.Characters[0], outlook ?? new MarketOutlook(match.Market!, match.Mode.Economy!, rules), new BotGroundPaths(), [], new Sight());
        desk.Sight.Look(desk);
        return desk;
    }

    private sealed class Silent : IOrderSink
    {
        public OrderOutcome Submit(SideId issuer, MatchOrder order) => OrderOutcome.Refuse(OrderTag.None, order.Kind, OrderRejection.InvalidOrder, 0);
    }
}

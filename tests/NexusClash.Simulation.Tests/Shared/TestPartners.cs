using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>2v2 matches in <see cref="TestBuyouts"/>'s Match mode in which partners may send each other things: Cyan and <see cref="Partner"/> against <see cref="Rival"/> and the fourth Side.</summary>
internal static class TestPartners
{
    public const int FeePerMille = 100;

    public static SideId Partner { get; } = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan).Single(side => side != SideId.Cyan);

    public static SideId Rival { get; } = MatchFormats.Sides(MatchFormat.TwoVsTwo).First(side => side != SideId.Cyan && side != Partner);

    public static SideId OtherRival { get; } = MatchFormats.Sides(MatchFormat.TwoVsTwo).Last(side => side != SideId.Cyan && side != Partner && side != Rival);

    public static EconomyRecord Economy { get; } = TestBuyouts.Economy with { Partners = new PartnersRecord { SendFeePerMille = FeePerMille } };

    /// <summary>Every Side has 5000 Credits and nothing else.</summary>
    public static Match OnFlatGround(bool fogOfWar = false) => TestBuyouts.OnFlatGround(MatchFormat.TwoVsTwo, fogOfWar, Economy);

    public static OrderRejection SendGoods(Match match, SideId from, SideId to, DefinitionId good, int amount) =>
        TestMatches.Order(match, from, MatchOrder.SendGoods(from, to, good, amount)).Rejection;

    public static OrderRejection SendCredits(Match match, SideId from, SideId to, int amount) =>
        TestMatches.Order(match, from, MatchOrder.SendCredits(from, to, Credits.Of(amount))).Rejection;
}

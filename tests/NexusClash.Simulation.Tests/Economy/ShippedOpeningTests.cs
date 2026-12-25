using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What the opening base of each shipped Faction lets it borrow.</summary>
public sealed class ShippedOpeningTests
{
    /// <summary>
    /// An HQ carries a Debt from the first second on, which is meant for a quicker start. It must not pay for enough Shares of a rival that has done nothing yet, or a match could
    /// end before it began.
    /// </summary>
    [Fact]
    public void NobodyCanBorrowABuyoutOnItsOpeningBase()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchModeRecord mode = shipped.Modes.Single(each => each.Economy != null);
        ShareRecord shares = mode.Economy!.Shares!;
        int needed = mode.Economy.Buyouts!.SharesNeeded;
        (string Faction, long Purse, long Price)[] openings = [.. shipped.Factions.Select(faction =>
        {
            Match match = StandardMatches.Create(7, MatchFormat.OneVsOne, [faction.Id, faction.Id], mode: mode.Id);
            long plain = match.SharePricesOf(SideId.Cyan)!.Value.Open.Hundredths;
            Credits purse = match.BooksOf(SideId.Cyan)!.Credits + match.DebtLimitOf(SideId.Cyan);
            return (faction.Id.Value, purse.Whole, Enumerable.Range(0, needed).Sum(sold => plain * (1000 + (shares.StepPerMille * sold)) / 100_000));
        })];

        (string Faction, long Purse, long Price) buyer = openings.MaxBy(opening => opening.Purse);
        (string Faction, long Purse, long Price) target = openings.MinBy(opening => opening.Price);

        Assert.True(buyer.Purse < target.Price, $"{buyer.Faction} has {buyer.Purse} Credits at the start, and {target.Faction} costs {target.Price}.");
    }
}

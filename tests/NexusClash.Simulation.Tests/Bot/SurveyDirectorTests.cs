using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>The Survey parties of Bots in Short Economy.</summary>
public sealed class SurveyDirectorTests
{
    /// <summary>A Glade behind five stones is called. The Gambler goes there and chooses; the Miller, who plays it safe, stays at home.</summary>
    [Theory]
    [InlineData("gambler", true)]
    [InlineData("miller", false)]
    public void WhoGoesToAForbiddenGladeGoesByItsCharacter(string character, bool goes)
    {
        Match match = TestGlades.BeginShort(new("lost_colony"));
        for (int i = 0; i < 6; i++)
        {
            match.SpawnUnit(SideId.Cyan, match.Definitions.Units.First(unit => unit.Gathering != null && unit.Hero == null).Id, new Vector3(-16f, 0f, i - 3f));
        }

        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, [.. match.Definitions.Goods.Select(good => new GoodAmount(good.Id, 30))]);
        ListeningBot bot = new(new MatchBot(SideId.Cyan, character: new(character)));

        new MatchRunner(match, [bot], record: false).Run(70 * TickRate.TicksPerSecond);

        Assert.Equal((goes, goes), (bot.Gave(MatchOrderKind.SendSurvey), bot.Gave(MatchOrderKind.ChooseInGlade)));
    }
}

using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Goods;

/// <summary>The Goods that belong to no Faction, on the definitions the game ships.</summary>
public sealed class SharedGoodsTests
{
    private static readonly DefinitionId[] _rawResources =
        [.. new[] { "stone", "clay", "coal", "berries", "herbs", "water", "ice", "salt", "sulphur", "gas", "petrified_wood" }.Select(id => new DefinitionId(id))];

    [Fact]
    public void WorkersGatherEveryNewRawResourceFromItsDeposit()
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        FactionRecord clankers = shipped.GetFaction(TestFactions.Clankers);
        DefinitionId[] stations = [.. _rawResources.Select(good => shipped.Buildings.Single(building => building.StationGood == good).Id)];
        MatchDefinitions definitions = shipped
            .With(factions: [clankers with { Buildings = [.. clankers.Buildings, .. stations] }])
            .ReachableBy([clankers.Id], []);
        Match match = TestMatches.OnFlatGround(definitions: definitions);
        for (int i = 0; i < stations.Length; i++)
        {
            Vector3 at = new(-11f + (i % 4 * 7f), 0f, -10f + (i / 4 * 8f));
            EntityId station = match.AddBuilding(SideId.Cyan, stations[i], at);
            match.AddDeposit(_rawResources[i], at + new Vector3(0f, 0f, 4f), 50);
            EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, at + new Vector3(3f, 0f, 2f));
            Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded, $"No Worker can gather {_rawResources[i]}.");
        }

        TestMatches.RunUntil(match, () => Missing(match).Length == 0, 30f);

        Assert.Empty(Missing(match));
    }

    private static DefinitionId[] Missing(Match match)
    {
        GoodAmounts goods = TestMatches.GoodsOf(match, SideId.Cyan);
        return [.. _rawResources.Where(good => goods[good] == 0)];
    }
}

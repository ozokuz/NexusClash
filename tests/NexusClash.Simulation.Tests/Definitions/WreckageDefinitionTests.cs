using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>The definitions of Scrap, Crank and half places: which Goods they bring into a match, and which mistakes are refused.</summary>
public sealed class WreckageDefinitionTests
{
    private static readonly DefinitionId _junk = new("test_junk");

    private static MatchDefinitions WithJunk(Func<FactionRecord, FactionRecord> faction, Func<BuildingRecord, BuildingRecord>? hq = null)
    {
        MatchDefinitions definitions = TestMatches.Definitions();
        return definitions.With(
            goods: [.. definitions.Goods, new GoodRecord { Id = _junk }],
            buildings: [.. definitions.Buildings.Select(building => building.IsHq && hq != null ? hq(building) : building)]).WithFaction(faction);
    }

    private static WreckageRecord Rule(DefinitionId good) => new() { Good = good, Range = 10f, BuildingShare = 0.25f, UnitShare = 0.5f, UnitMinimum = 2, Seconds = 120f };

    [Fact]
    public void AFactionDealsInTheGoodItsWreckageLeaves()
    {
        MatchDefinitions definitions = WithJunk(faction => faction with { Wreckage = Rule(_junk) });

        Assert.Contains(_junk, definitions.GoodsUsedBy(definitions.Factions[0]));
        Assert.Contains(definitions.ReachableBy([], []).Goods, good => good.Id == _junk);
    }

    [Fact]
    public void AFactionDealsInTheGoodItsBuildingsTakeFromPiles()
    {
        MatchDefinitions definitions = WithJunk(faction => faction, hq => hq with { DeliveryGood = _junk });

        Assert.Contains(_junk, definitions.GoodsUsedBy(definitions.Factions[0]));
        Assert.Contains(definitions.ReachableBy([], []).Goods, good => good.Id == _junk);
    }

    [Fact]
    public void UnknownGoodsAndSenselessNumbersAreRefused()
    {
        DefinitionId unknown = new("nothing");
        Assert.Throws<ArgumentException>(() => WithJunk(faction => faction with { Wreckage = Rule(unknown) }));
        Assert.Throws<ArgumentException>(() => WithJunk(faction => faction with { Wreckage = Rule(_junk) with { Seconds = 0f } }));
        Assert.Throws<ArgumentException>(() => WithJunk(faction => faction, hq => hq with { DeliveryGood = unknown }));
        Assert.Throws<ArgumentException>(() => WithJunk(faction => faction, hq => hq with { Crank = TestTinkers.Crank with { WorkFactor = 0f } }));
        Assert.Throws<ArgumentException>(() => WithJunk(faction => faction, hq => hq with { Crank = TestTinkers.Crank with { HpShareLostPerSecond = 0f } }));

        MatchDefinitions definitions = TestMatches.Definitions();
        Assert.Throws<ArgumentException>(() => definitions.With(units: [definitions.Units[0] with { HalfPlaces = 0 }, .. definitions.Units.Skip(1)]));
    }
}

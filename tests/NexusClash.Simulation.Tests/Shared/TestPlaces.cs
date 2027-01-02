using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Colonies of <see cref="TestColonies"/> in a world with one special place, made of Ore that turns to Crystal when somebody breaks it up.</summary>
internal static class TestPlaces
{
    public const int Amount = 10;

    public static readonly FillRecord Trunk = new()
    {
        Id = new DefinitionId("test_trunk"),
        Good = ShippedGoods.Ore,
        FootprintCells = 2,
        Light = new(0, Amount),
        Medium = new(0, Amount),
        Dense = new(0, Amount),
        UsualDensity = FillDensity.Dense,
        SecondsToRemove = 10f,
        IsGathered = true,
        Rough = new RoughYieldRecord(ShippedGoods.Crystal, 300, 4f),
    };

    public static readonly SpecialPlaceRecord Place = new() { Id = new DefinitionId("test_place"), Fill = Trunk.Id, Pieces = 2, PerTwoSides = 1, ClearOfHq = 20f, FindSeconds = 60f };

    /// <summary>A match of two Elaran colonies, Cyan's HQ in the west, whose world has <paramref name="place"/>, of <paramref name="fill"/>.</summary>
    public static Match Begin(FillRecord fill, SpecialPlaceRecord place, params string[] changes) => TestColonies.BeginWith(whole => With(whole, fill, place), changes: changes);

    public static MatchDefinitions With(MatchDefinitions whole, FillRecord fill, SpecialPlaceRecord place) => whole.With(
        units: [.. whole.Units, TestWildlife.Strong],
        environments: [.. whole.Environments.Select(world => world with { Modes = [.. world.Modes.Select(mode => mode.Mode == TestColonies.Mode && mode.Fills.Count > 0 ? mode with { Fills = [.. mode.Fills, fill], Places = [place], Wildlife = [] } : mode)] })]);

    /// <summary>A Station for Ore beside <paramref name="place"/>, and two Workers beside that.</summary>
    public static (EntityId Station, EntityId[] Workers) Station(Match match, Vector3 place)
    {
        EntityId station = match.AddBuilding(SideId.Cyan, new DefinitionId("ore_station"), place + new Vector3(-7f, 0f, 0f));
        return (station, [.. Enumerable.Range(0, 2).Select(i => TestColonies.WorkerBeside(match, station, new Vector3(0f, 0f, 3f + i)))]);
    }
}

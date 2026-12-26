using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Colonies of <see cref="TestColonies"/> on the Forest World with the clock of the Weather put where a test needs it.</summary>
internal static class TestWeather
{
    public static readonly DefinitionId Shelter = new("shelter");
    public static readonly DefinitionId Rod = new("lightning_rod");
    public static readonly DefinitionId Vane = new("weather_vane");

    public static EntityId AddShelter(Match match, Vector3 at) => match.AddBuilding(SideId.Cyan, Shelter, at);

    public static OrderOutcome Ring(Match match, SideId side = SideId.Cyan) => TestMatches.Order(match, side, MatchOrder.Bell(side, rings: true));

    public static OrderOutcome AllClear(Match match) => TestMatches.Order(match, SideId.Cyan, MatchOrder.Bell(SideId.Cyan, rings: false));

    /// <summary>Rings the bell in the Omen and runs until everyone who found a place is in.</summary>
    public static void RingAndWait(Match match)
    {
        Assert.True(Ring(match).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.Units.Any(unit => unit.Refuge is { Building.IsNone: false }), 30f), "Somebody never got in.");
    }

    public static UnitState[] Outside(Match match) => [.. match.Units.Where(unit => unit.Side == SideId.Cyan)];
}

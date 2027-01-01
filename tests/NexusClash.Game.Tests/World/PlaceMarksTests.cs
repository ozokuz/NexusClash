using System.Linq;
using System.Numerics;
using GdUnit4;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using NexusClash.World.Places;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World;

/// <summary>The marks of special places on the Minimap.</summary>
[TestSuite]
public sealed class PlaceMarksTests
{
    /// <summary>Two places with two pieces each, and another where nothing is left. Other Deposits near them don't count.</summary>
    [TestCase]
    [RequireGodotRuntime]
    public void EachPlaceWithSomethingLeftHasOneMarkInItsMiddle()
    {
        MatchConfig config = MatchConfig.LoadDefault();
        config.Environment = new DefinitionId("mineral_planet");
        config.Mode = new DefinitionId("long_combined");
        string fill = config.PlayedPlaces.Single().Fill;
        DepositView[] deposits =
        [
            Piece(1, fill, 10f, 4),
            Piece(2, fill, 14f, 4),
            Piece(3, fill, 16f, 0),
            Piece(4, null, 12f, 4),
            Piece(5, fill, 60f, 4),
            Piece(6, fill, 62f, 4),
            Piece(7, fill, -60f, 0),
        ];
        MatchView view = new(1, 0, Viewer.Of(SideId.Cyan), [], [], [], [.. deposits], null, MatchOutcome.Ongoing);

        AssertThat(PlaceMarks.Of(view, config).Select(mark => mark.Middle.X).ToArray()).ContainsExactly(12f, 61f);
    }

    private static DepositView Piece(int id, string? fill, float x, int yield) => new(new EntityId(id), new DefinitionId("petrified_wood"), new Vector3(x, 0f, 0f), 4, yield, true)
    {
        Footprint = new Vector2(2f, 2f),
        Fill = fill == null ? null : new DefinitionId(fill),
    };
}

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Wildlife;

/// <summary>Where special places lie on generated Maps: about as far from every Side, in nobody's way, and nowhere in Short Combat. A world that ships with none gets one of the test.</summary>
public sealed class PlaceMapTests(ITestOutputHelper output)
{
    /// <summary>The longest of the Sides' ways to the nearest place may be so many times the shortest.</summary>
    private const float MostUneven = 2f;

    [Theory]
    [MemberData(nameof(WildlifeMapTests.Worlds), MemberType = typeof(WildlifeMapTests))]
    public void EverySideIsAboutAsFarFromOne(string world, MatchFormat format) => Check(world, format, seeds: 2);

    /// <summary>The same over many seeds, for a change to how Maps or places are laid.</summary>
    [Theory]
    [Trait("Category", "Soak")]
    [MemberData(nameof(WildlifeMapTests.Worlds), MemberType = typeof(WildlifeMapTests))]
    public void OverManySeeds(string world, MatchFormat format) => Check(world, format, seeds: 30);

    /// <summary>One that clears the ground round it, such as a hot spring, leaves the Covers of Glades and the grounds of Map events alone. On Maps as a match has them: those of the other tests keep no such ground.</summary>
    [Fact]
    public void WhatClearsItsGroundReachesNoGladeAndNoGroundOfAnEvent()
    {
        MatchDefinitions whole = ShippedDefinitions.Create();
        string[] problems = ParallelWork.Run([.. FilledMaps.Sample(2).Where(c => c.Played.Places.Any(place => place.ClearsWithin > 0f))], c =>
        {
            if (c.Make(out string problem) is not GeneratedMap map)
            {
                return problem;
            }

            MatchStartSettings settings = new(c.Format, c.Seed) { Mode = c.Mode, Environment = c.World.Id, Factions = [.. MatchFormats.Sides(c.Format).Select(_ => ShippedElarans.Id)], FogOfWar = false, Map = map };
            Match match = new(settings, whole.ReachableBy([ShippedElarans.Id], c.Played.RawResources.Select(raw => raw.Good), c.Mode, c.Played), TestMaps.Pathfinder(map.Terrain));
            (Vector3 At, Vector2 Size)[] kept = [.. match.GroundsForEvents.Select(ground => (ground.Position, ground.Size)), .. match.Glades.Select(glade => (glade.Position, new Vector2(glade.Screen.Cells)))];
            Vector3[] reaching = [.. match.SpecialPlaces.Where(place => kept.Any(ground => DistanceTo(ground, place.Position) < match.Environment.Places[place.Kind].ClearsWithin
                || place.Pieces.Select(match.GetDeposit).Any(piece => DistanceTo((ground.At, ground.Size + piece.Footprint), piece.Position) <= 0f))).Select(place => place.Position)];
            return kept.Length > 0 && match.SpecialPlaces.Count > 0 && reaching.Length == 0 ? "" : $"{c}: {kept.Length} grounds, {match.SpecialPlaces.Count} places, too near at {string.Join(", ", reaching)}";
        });

        Assert.True(problems.All(problem => problem.Length == 0), string.Join('\n', problems.Where(problem => problem.Length > 0)));

        static float DistanceTo((Vector3 At, Vector2 Size) ground, Vector3 at) => Vector2.Max(Vector2.Zero, Vector2.Abs(new Vector2(at.X - ground.At.X, at.Z - ground.At.Z)) - (ground.Size * 0.5f)).Length();
    }

    private void Check(string world, MatchFormat format, int seeds)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        EnvironmentRecord environment = shipped.EnvironmentOrDefault(new DefinitionId(world));
        Assert.Empty(environment.PlayedIn(TestMatches.ShortCombat.Id).Places);
        MatchDefinitions whole = environment.PlayedIn(TestColonies.Mode).Places.Count > 0 ? shipped : TestPlaces.With(shipped, TestPlaces.Trunk, TestPlaces.Place with { Pieces = 5 });

        List<string> problems = [];
        int without = 0;
        for (int seed = 1; seed <= seeds; seed++)
        {
            Match match = WildlifeMapTests.Begin(environment.Id, format, seed * 7919, whole);
            Vector3[] hqs = [.. MatchFormats.Sides(format).Select(side => match.GetBuilding(match.StartingHqOf(side)).Position)];
            without += match.SpecialPlaces.Count == 0 ? 1 : 0;
            float[] ways = [.. hqs.Select(hq => match.SpecialPlaces.Select(place => WildlifeMapTests.WayTo(match, hq, place.Position)).DefaultIfEmpty(1f).Min())];
            output.WriteLine($"{world} {format} seed {seed}: {match.SpecialPlaces.Count} at {string.Join("/", ways.Select(way => $"{way:0}"))} m");
            if (ways.Max() > ways.Min() * MostUneven)
            {
                problems.Add($"seed {seed}: {string.Join(", ", ways.Select(way => $"{way:0}"))} m");
            }

            foreach (DepositState piece in match.SpecialPlaces.SelectMany(place => place.Pieces).Select(match.GetDeposit))
            {
                Vector3 end = match.Pathfinder.FindPath(hqs[0], piece.Position).Corners[^1];
                if (Vector3.Distance(end, piece.Position) > piece.Footprint.X + 1f)
                {
                    problems.Add($"seed {seed}: nobody gets to the piece at {piece.Position}");
                }

                if (match.Deposits.Any(other => other.Id != piece.Id && !other.IsDepleted && Overlap(other, piece)))
                {
                    problems.Add($"seed {seed}: the piece at {piece.Position} lies on another Deposit");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
        Assert.True(without * 4 <= seeds, $"{without} of {seeds} Maps have no place.");
    }

    private static bool Overlap(DepositState a, DepositState b) =>
        System.Math.Abs(a.Position.X - b.Position.X) < ((a.Footprint.X + b.Footprint.X) * 0.5f) - 0.01f && System.Math.Abs(a.Position.Z - b.Position.Z) < ((a.Footprint.Y + b.Footprint.Y) * 0.5f) - 0.01f;
}

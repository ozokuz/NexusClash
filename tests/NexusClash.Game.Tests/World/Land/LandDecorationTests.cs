using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.World;
using NexusClash.World.Environments;
using NexusClash.World.Land;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Land;

[TestSuite]
[RequireGodotRuntime]
public sealed class LandDecorationTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheSameMapSeedGivesTheSameLandAndAnotherSeedAnother()
    {
        // A mode without neutral peoples: where those live is drawn anew for each match.
        string first = Describe(StartMatch(4242, mode: "short_combat"));
        TearDown();
        string again = Describe(StartMatch(4242, mode: "short_combat"));
        TearDown();
        string other = Describe(StartMatch(4243, mode: "short_combat"));

        AssertThat(again).IsEqual(first);
        AssertThat(other).IsNotEqual(first);
    }

    [TestCase("forest_world")]
    [TestCase("mineral_planet")]
    public void NothingLiesWhereSomethingStandsAlsoWhenItIsBuiltLater(string world)
    {
        LandDecoration land = StartMatch(4242, world);
        MatchController match = LandMatch.Find<MatchController>(_host!);
        AssertClear(land, match);

        PeoplesStaging.Live(match, new DefinitionId("dry_ferry"));
        AssertThat(match.LastView!.Peoples.Any(people => people.River != null)).IsTrue();
        AssertClear(land, match);

        Vector3 hq = match.PlayerHq!.GlobalPosition;
        LandPiece[] byHq = [.. land.Shown.Where(piece => piece.Position.DistanceTo(hq) is > 7f and < 14f).OrderBy(piece => piece.Position.DistanceTo(hq))];
        LandPiece underRoad = byHq[0];
        LandPiece underBuilding = byHq.First(piece => piece.Position.DistanceTo(underRoad.Position) > 5f);
        EntityId tower = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("watchtower"), underBuilding.Position);
        BuildGrid.For(match.StartSettings()).TryCellAt(underRoad.Position.ToNumerics(), out int x, out int z);
        MatchStaging.AddRoad(match, RoadKind.Dirt, (x, z), (x, z));
        // A Team notices a new road within a second.
        match.RunTicks(30);

        AssertThat(match.LastView!.Roads!.At(x, z).Kind).IsEqual(RoadKind.Dirt);
        AssertClear(land, match);
        AssertThat(land.Shown.Contains(underRoad)).IsFalse();
        AssertThat(land.Shown.Contains(underBuilding)).IsFalse();

        MatchStaging.Damage(match, tower, 100000);
        match.RunTicks(2);

        AssertThat(land.Shown.Contains(underBuilding)).IsTrue();
        AssertThat(land.Shown.Contains(underRoad)).IsFalse();
    }

    [TestCase]
    public void WhatGrowsUnderAMarkLiesFlatUntilTheMarkGoes()
    {
        LandDecoration land = StartMatch(4242);
        LandPiece[] before = [.. land.Shown];
        LandPiece marked = before[0];
        GroundMark mark = new() { Ground = [new TakenGround(new Vector2(marked.Position.X, marked.Position.Z), Vector2.One)] };
        Node3D shown = new();
        shown.AddChild(mark);
        _host!.AddChild(shown);

        land._Process(0);
        AssertThat(land.Flattened.Contains(marked)).IsTrue();
        AssertThat(land.Flattened.All(piece => piece.Position.DistanceTo(marked.Position) < 3f)).IsTrue();
        AssertThat(land.Shown.SequenceEqual(before)).IsTrue();

        shown.Visible = false;
        land._Process(0);
        AssertThat(land.Flattened.Any()).IsFalse();
    }

    [TestCase]
    public void LowerQualityDrawsLessOfTheLandButKeepsTheRidgeClosed()
    {
        GameSettings settings = GameSettings.From(null)!;
        string before = settings.SettingsPath;
        string own = Path.Combine(Path.GetTempPath(), $"nexusclash_land_{Guid.NewGuid():N}.cfg");
        try
        {
            settings.UseSettingsPath(own);
            settings.Reload();
            LandDecoration land = StartMatch(4242, "mineral_planet");
            MultiMeshInstance3D[] batches = [.. land.GetChildren().OfType<MultiMeshInstance3D>()];
            List<int> drawn = [];
            foreach (QualityPreset quality in (QualityPreset[])[QualityPreset.High, QualityPreset.Medium, QualityPreset.Low])
            {
                settings.Quality.Value = quality;
                drawn.Add(batches.Sum(Drawn));
                AssertThat(batches.Where(batch => batch.Multimesh.Mesh.GetAabb().Size.Y > 1.5f).All(batch => Drawn(batch) == batch.Multimesh.InstanceCount)).IsTrue();
            }

            AssertThat(drawn[0] > drawn[1] && drawn[1] > drawn[2]).IsTrue();
        }
        finally
        {
            settings.UseSettingsPath(before);
            settings.Reload();
            File.Delete(own);
        }

        static int Drawn(MultiMeshInstance3D batch) => batch.Multimesh.VisibleInstanceCount < 0 ? batch.Multimesh.InstanceCount : batch.Multimesh.VisibleInstanceCount;
    }

    private LandDecoration StartMatch(int seed, string world = "forest_world", string mode = "long_combined")
    {
        LandMatch.Start(out _host, seed, world, mode);
        return LandMatch.Find<LandDecoration>(_host);
    }

    private static string Describe(LandDecoration land) => string.Join('\n', land.Shown.Select(piece => $"{piece.Definition.Piece} {piece.Position} {piece.Yaw} {piece.Scale}"));

    /// <summary>Asks the match itself what stands where, not the decoration.</summary>
    private static void AssertClear(LandDecoration land, MatchController match)
    {
        MatchView view = match.LastView!;
        List<(string What, Vector2 Middle, Vector2 Half)> standing =
        [
            .. view.Buildings.Select(building => (building.Definition.Value, LandMatch.Flat(building.Position), building.Footprint.ToGodot() * 0.5f)),
            .. match.Simulation!.Deposits.Select(deposit => (deposit.Good.Value, LandMatch.Flat(deposit.Position), Vector2.One)),
            .. view.Events!.Grounds.Select(place => ("a place of events", LandMatch.Flat(place.Position), new Vector2(place.CellsX, place.CellsZ) * BuildGrid.CellSize * 0.5f)),
            .. match.Map!.Obstacles.Select(rock => ("rock", LandMatch.Flat(rock.GroundCenter), new Vector2(rock.Size.X, rock.Size.Z) * 0.5f)),
        ];
        var grid = BuildGrid.For(match.StartSettings());
        LandPiece[] shown = [.. land.Shown];
        AssertThat(shown).IsNotEmpty();
        foreach (LandPiece piece in shown)
        {
            Vector2 at = new(piece.Position.X, piece.Position.Z);
            (string What, Vector2 Middle, Vector2 Half) under = standing.FirstOrDefault(thing => Mathf.Abs(at.X - thing.Middle.X) < thing.Half.X && Mathf.Abs(at.Y - thing.Middle.Y) < thing.Half.Y);
            grid.TryCellAt(piece.Position.ToNumerics(), out int x, out int z);
            string? found = under.What ?? (view.Peoples.Any(people => people.River is RiverView river && IsIn(river, at)) ? "a dry river" : null) ?? (view.Roads!.At(x, z).Kind != RoadKind.None ? "road" : null);
            AssertThat(found).OverrideFailureMessage($"{piece.Definition.Piece} stands on {found} at {piece.Position}.").IsNull();
        }
    }

    private static bool IsIn(RiverView river, Vector2 at) => Geometry2D.GetClosestPointToSegment(at, LandMatch.Flat(river.From), LandMatch.Flat(river.To)) is Vector2 middle
        && middle != LandMatch.Flat(river.From) && middle != LandMatch.Flat(river.To) && middle.DistanceTo(at) < river.Width * 0.5f;
}

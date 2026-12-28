using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.World;
using NexusClash.World.Cover;
using NexusClash.World.Storm;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Storm;

/// <summary>What the player sees of a Storm in a wood: the lee beside it, and what burns.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class WoodStormTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [BeforeTest]
    public void SetUp()
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with { MapSeed = 42 };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        Vector3[] woods = [.. _match.Deposits.Where(deposit => deposit.IsPartOfFill).Select(deposit => deposit.GlobalPosition)];
        for (int i = 0; i < woods.Length; i += woods.Length / 20)
        {
            _match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, woods[i]);
        }

        _match.RunTicks(10);
        MatchStaging.SetWeather(_match, WeatherPhase.Omen, 60f);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheLeeIsMarkedBesideTheTreesAndNotUnderThem()
    {
        LeeOverlay overlay = _nav.GetNode<LeeOverlay>("%LeeOverlay");
        KnownCover cover = _match.Cover!;
        DepositView[] trees = [.. _match.LastView!.Deposits.Where(deposit => deposit.Fill != null && !deposit.IsDepleted)];
        int[] Under(DepositView tree) => [.. Enumerable.Range(0, cover.Map.CellsX * cover.Map.CellsZ).Where(cell => IsUnder(cover.Map.CenterOf(cell), tree))];
        AssertThat(overlay.Ground.Cells.Count).IsGreater(0);
        AssertThat(overlay.Ground.Cells.Any(cell => trees.Any(tree => IsUnder(cover.Map.CenterOf(cell), tree)))).IsFalse();

        // Once one is felled that stood in the lee of others, that ground is open.
        int[] InLee(DepositView tree) => [.. Under(tree).Where(cell => cover.ShareAt(cell) >= CoverMap.Full)];
        DepositView felled = trees.Where(tree => tree.IsVisible).MaxBy(tree => InLee(tree).Length)!;
        // A piece may stand on the edge of another.
        int[] ground = [.. InLee(felled).Where(cell => !trees.Any(other => other.Id != felled.Id && IsUnder(cover.Map.CenterOf(cell), other)))];
        AssertThat(ground.Length).IsGreater(0);
        AssertThat(ground.Any(cover.IsOpen)).IsFalse();
        _match.Simulation!.ExtractFromDeposit(felled.Id, 100000);
        _match.RunTicks(2);
        AssertThat(ground.All(overlay.Ground.Cells.Contains)).IsTrue();
    }

    [TestCase]
    public void FlamesStandOnTreesThatAreSeenToBurnUpToALimit()
    {
        TreeFires fires = _nav.GetNode<TreeFires>("%TreeFires");
        MatchView view = _match.LastView!;
        EntityId[] trees = [.. view.Deposits.Where(deposit => deposit.Fill != null && !deposit.IsDepleted).Select(deposit => deposit.Id)];
        MatchView With(IReadOnlyCollection<EntityId> burning) => view with { Deposits = [.. view.Deposits.Select(deposit => deposit with { IsBurning = burning.Contains(deposit.Id) })] };

        fires.Show(With([trees[0], trees[1]]));
        fires._Process(1.0);
        AssertThat(fires.Burning.SequenceEqual([trees[0], trees[1]])).IsTrue();
        AssertThat(fires.Multimesh.VisibleInstanceCount).IsEqual(2);

        AssertThat(trees.Length).IsGreater(fires.Most);
        fires.Show(With(trees));
        fires._Process(1.0);
        AssertThat(fires.Multimesh.VisibleInstanceCount).IsEqual(fires.Most);

        fires.Show(With([]));
        AssertThat(fires.Burning.Any()).IsFalse();
        fires._Process(10.0);
        AssertThat(fires.Multimesh.VisibleInstanceCount).IsEqual(0);
    }

    private static bool IsUnder(System.Numerics.Vector3 place, DepositView tree) =>
        Mathf.Abs(place.X - tree.Position.X) < tree.Footprint.X * 0.5f && Mathf.Abs(place.Z - tree.Position.Z) < tree.Footprint.Y * 0.5f;
}

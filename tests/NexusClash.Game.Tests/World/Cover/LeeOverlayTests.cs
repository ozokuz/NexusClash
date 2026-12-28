using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Deposits.Growth;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.World;
using NexusClash.World.Cover;
using NexusClash.World.Growth;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Cover;

/// <summary>What the player sees of the lee: the covered ground, the trees that make it, and trees that grow.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LeeOverlayTests
{
    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _rod = new("lightning_rod");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private Vector3 _middle;

    [BeforeTest]
    public void SetUp()
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("long_combined")) with { MapSeed = 42 };
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.Arena!.MatchController;
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        Vector3 ahead = (Vector3.Zero - hq).Normalized() * 13f;
        _middle = Enumerable.Range(0, 24).Select(step => hq + ahead.Rotated(Vector3.Up, step * Mathf.Tau / 24f)).First(HasRoom);
    }

    /// <summary>True where a rod can stand, whatever it costs.</summary>
    private bool HasRoom(Vector3 place) =>
        _match.Simulation!.CheckPlacement(SideId.Cyan, _rod, place.ToNumerics()).Rejection is PlacementRejection.None or PlacementRejection.InsufficientResources;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void TheOmenMarksTheLeeAndPlacingShowsWhoGivesItAndWhatItSpares()
    {
        MatchStaging.SetWeather(_match, WeatherPhase.Omen, 60f);
        float yaw = _match.LastView!.Weather!.WindYaw!.Value;
        Vector3 wind = new(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        Vector3 aside = new(wind.Z, 0f, -wind.X);
        EntityId[] trees = [.. new[] { -2f, 0f, 2f }.Select(step => _match.Simulation!.AddDeposit(_wood, (_middle - (wind * 5f) + (aside * step)).ToNumerics(), 200))];
        LeeOverlay overlay = _nav.GetNode<LeeOverlay>("%LeeOverlay");
        _match.RunTicks(2);
        int marked = overlay.Ground.Cells.Count;
        AssertThat(marked).IsGreater(0);

        BuildingPlacementController placement = _nav.PlacementController!;
        placement.SetProcess(false);
        placement.BeginPlacement(_rod);
        placement.UpdatePreviewAt(_middle, Vector2.Zero);
        _match.RunTicks(1);
        AssertThat(placement.LeeText).StartsWith("In the lee");
        AssertThat(trees.All(overlay.Outlined.Contains)).IsTrue();
        AssertThat(_match.TryGetDeposit(trees[0], out Deposit? node) && node.Outline != null).IsTrue();

        // Trees of the Map may stand in the wind too.
        EntityId[] felled = [.. overlay.Outlined];
        foreach (EntityId tree in felled)
        {
            _match.Simulation!.ExtractFromDeposit(tree, 1000);
        }

        _match.RunTicks(2);
        placement.UpdatePreviewAt(_middle, Vector2.Zero);
        AssertThat(placement.LeeText).StartsWith("Not in the lee");
        AssertThat(overlay.Ground.Cells.Count).IsLess(marked);
        AssertThat(_nav.GetNode<TreeStumps>("%TreeStumps").Shown.Count).IsEqual(felled.Length);

        placement.CancelPlacement();
        _match.RunTicks(1);
        AssertThat(overlay.Outlined.Count).IsEqual(0);
    }

    [TestCase]
    public void APlantedTreeIsDrawnAsASaplingAndSaysSo()
    {
        int before = _match.Deposits.Count;
        MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("sapling"), _middle);
        _match.RunTicks(2);

        AssertThat(_match.Deposits.Count).IsEqual(before + 1);
        Deposit planted = _match.Deposits[^1];
        AssertThat(planted.GrowthStep).IsEqual(TreeStep.SaplingPlanted);
        AssertThat(_match.LastView!.TryGetDeposit(planted.Id, out DepositView? shown)).IsTrue();
        AssertThat(_nav.PlayerInput.DepositHintFor(shown)).StartsWith("Planted wood");

        // A paused Replay that jumps to a keyframe draws it again without another tick.
        _match.RestoreKeyframe(_match.CaptureKeyframe());
        AssertThat(_match.Deposits.Count).IsEqual(before + 1);
        AssertThat(_match.TryGetDeposit(planted.Id, out Deposit? again)).IsTrue();
        AssertThat(_match.DepositsContainer!.Shown.Contains(again!)).IsTrue();
    }
}

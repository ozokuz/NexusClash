using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.ArchiveVault;
using NexusClash.Entities.Buildings.Observatory;
using NexusClash.Entities.Buildings.StudyHall;
using NexusClash.Entities.Buildings.TestingRange;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using NexusClash.World.Expeditions;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Research;

/// <summary>The player does with each building to learn in what it is for, from its panel, and sees at the building what goes on there.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LearningHudTests
{
    private static readonly DefinitionId _waystations = new("waystations");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    private LearningBar Bar => _nav.Hud!.SelectionView.LearningBar;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void AHallWritesAPaperThatFillsTheArchiveVault()
    {
        Begin();
        Building hall = AddCrewed("study_hall", 12f);
        Building vault = Add("archive_vault", 20f);
        ArchiveVisuals shelves = vault.GetNode<ArchiveVisuals>("ArchiveVisuals");
        Select(hall);
        AssertThat(Bar.Paper.Visible).IsFalse();

        _match.Simulation!.StageTechnologies(SideId.Cyan, _waystations);
        Run(1);
        Select(hall);
        AssertThat(Bar.Paper.GetItemText(1)).IsEqual("Paper on Waystations");
        Bar.OnPaperSelected(1);
        Run(2);
        Select(hall);
        AssertThat(Bar.StatusText).StartsWith("Copies a paper on Waystations");
        AssertThat(Bar.Paper.Selected).IsEqual(1);
        AssertThat(shelves.IsOpen).IsFalse();

        MatchStaging.AddGoods(_match, vault.Id, StoreRole.InTray, [new GoodAmount(MatchDefinitions.PaperOn(_waystations), 1)]);
        Run(1);
        AssertThat((shelves.IsOpen, shelves.ShownBoards)).IsEqual((true, 1));
        Select(vault);
        AssertThat(Bar.StatusText).StartsWith("1 paper in it");
    }

    [TestCase]
    public void TheGreatHallIsAnotherModelAndShowsBothItsStudies()
    {
        Begin();
        Building hall = AddCrewed("study_hall", 9f);
        MatchStaging.SetTier(_match, SideId.Cyan, 3);
        GreatStudyRecord great = _match.Definitions!.GetBuilding(hall.Type).Study!.Greater!;
        _match.Simulation!.StageGoods(_match.PlayerHq!.Id, StoreRole.Depot, great.Cost);
        Run(1);
        WorkshopBar workshop = Select(hall).WorkshopBar;
        AssertThat(workshop.ButtonOf(UpgradeKind.Bigger).Text).IsEqual("Great Study Hall");
        AssertThat(workshop.ButtonOf(UpgradeKind.Bigger).Interactable).IsTrue();
        workshop.ButtonOf(UpgradeKind.Bigger).InvokeClick();
        Run(great.Seconds + 2);
        AssertThat(hall.GetNode<StudyVisuals>("StudyVisuals").IsGreat).IsTrue();

        Give(MatchOrder.Study(SideId.Cyan, hall.Id, _waystations));
        Give(MatchOrder.Study(SideId.Cyan, hall.Id, new DefinitionId("swing_crews")));
        Run(1);

        SelectionPanelView panel = Select(hall);
        AssertThat(panel.TitleLabel.Text).IsEqual("Great Study Hall");
        AssertThat(panel.StudyBar.TitleText.Split('\n').Length).IsEqual(2);
    }

    [TestCase]
    public void TheDomeShutsAndTheBedCarriesWhatIsTested()
    {
        Begin();
        Building sky = AddCrewed("observatory", 12f);
        ObservatoryVisuals dome = sky.GetNode<ObservatoryVisuals>("ObservatoryVisuals");
        bool wasOpen = dome.IsOpen;
        Select(sky);
        Bar.DomeButton.InvokeClick();
        Run(1);
        AssertThat(dome.IsOpen).IsEqual(!wasOpen);

        Building range = AddCrewed("testing_range", 21f);
        TestingVisuals bed = range.GetNode<TestingVisuals>("TestingVisuals");
        ValueList<TestRecord> tests = _match.Definitions!.GetBuilding(range.Type).Study!.Tests;
        int last = tests.Count - 1;
        Select(range);
        Bar.OnTestSelected(last);
        Give(MatchOrder.Study(SideId.Cyan, range.Id, _waystations));
        MatchStaging.AddGoods(_match, range.Id, StoreRole.InTray, [new GoodAmount(tests[last].Good, tests[last].Amount)]);
        Run(3);

        AssertThat((bed.IsTesting, bed.Shown, bed.ShownCrew)).IsEqual((true, last, 2));
        AssertThat(_nav.Hud!.Minimap.PingAt).IsNull();
        Select(range);
        AssertThat(Bar.StatusText).StartsWith("Tests ");
    }

    [TestCase]
    public void ALaboratoryIsCarriedToAStrangePlaceWhereThePlayerClicks()
    {
        Begin();
        Vector3 spot = _match.BesideHq(16f, -3f);
        _match.Simulation!.StageStrangePlace(StrangePlaceKind.EmptyDeposit, spot.ToNumerics());
        Building laboratory = AddCrewed("field_laboratory", 12f);
        StrangePlaceMark mark = Marks.Marks.Values.OrderBy(each => each.GlobalPosition.DistanceTo(spot)).First();
        AssertThat(mark.NameText).IsEmpty();

        Select(laboratory);
        Run(1);
        AssertThat(mark.NameText).IsNotEmpty();
        Bar.MoveButton.InvokeClick();
        AssertThat(_nav.PlacementController.IsCarried).IsTrue();
        _nav.PlacementController.CancelPlacement();

        // What stands near the HQ depends on the Map, so take the first free place beside the strange one.
        PlacementValidationResult there = new[] { 4f, 7f, -6f, -9f, 10f }
            .Select(z => BuildingPlacementService.ValidatePlacement(SideId.Cyan, laboratory.Type, _match.BesideHq(18f, z), _match, purpose: PlacementPurpose.Carry))
            .OrderBy(each => each.Message.Length > 0)
            .First();
        AssertThat(there.Message).IsEmpty();
        Give(MatchOrder.MoveLaboratory(SideId.Cyan, laboratory.Id, there.Placement));
        Run(_match.Definitions!.GetBuilding(laboratory.Type).Expedition!.PackSeconds + 1);
        CarriedBuildings carried = _nav.GetNode<CarriedBuildings>("%CarriedBuildings");
        carried.Refresh();
        AssertThat(carried.Count).IsEqual(1);
    }

    private StrangePlaceMarks Marks => _nav.GetNode<StrangePlaceMarks>("%StrangePlaceMarks");

    private void Begin()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Factions = [new DefinitionId("elarans"), new DefinitionId("clankers")] }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    private Building Add(string building, float x)
    {
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId(building), _match.BesideHq(x));
        _match.RunTicks(1);
        return _match.GetBuildings(SideId.Cyan).First(each => each.Id == id);
    }

    private Building AddCrewed(string building, float x)
    {
        Building added = Add(building, x);
        DefinitionId worker = _match.Config!.UnitsOf(SideId.Cyan).First(unit => unit.CanGather).DefinitionId;
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => MatchStaging.SpawnUnit(_match, SideId.Cyan, worker, _match.BesideHq(x + i, 4f)))];
        Give(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Cyan, crew, added.Id));
        Run(8);
        return added;
    }

    private void Run(int seconds) => _match.RunTicks(seconds * TickRate.TicksPerSecond);

    private void Give(MatchOrder order) => _match.Submit(order, outcome => AssertThat(outcome.Succeeded).OverrideFailureMessage($"{order.Kind}: {outcome.Rejection}").IsTrue());

    private SelectionPanelView Select(Building building)
    {
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel;
    }
}

using System.Linq;
using System;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.BuildBar;
using ShippedDefinitions = NexusClash.Simulation.Tests.Shared.ShippedDefinitions;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Data;

/// <summary>
/// A building is authored in its Resource, scene and catalogue alone: one added to a test catalogue
/// reaches the Build bar, its hotkey-less card places it, and a catalogue with bad ids does not load.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class BuildingCatalogTests
{
    private static readonly DefinitionId _watchtower = new("watchtower");

    [TestCase]
    public void TheShippedBuildingsKeepTheirIdsAndOrder()
    {
        AssertThat(string.Join(" ", BuildingCatalog.Default.Buildable))
            .IsEqual(string.Join(" ", ShippedDefinitions.Create().Buildings.Where(building => building.Buildable).Select(building => building.Id)));
    }

    [TestCase]
    public void ABuildingAddedToTheCatalogueShowsInTheBuildBarAndCanBePlaced()
    {
        BuildingDefinition watchtower = TestCatalogs.CopyBuilding(BuildingIds.Turret, b =>
        {
            b.Id = "watchtower";
            b.DisplayName = "Watchtower";
            b.Cost = new() { ["wood"] = 7 };
            b.MaxHp = 77;
            b.WeaponDamage = 0;
            b.WeaponGood = string.Empty;
        });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host, TestCatalogs.RulesWithAdded(watchtower));
        try
        {
            MatchController match = nav.Arena!.MatchController;
            match.SetGoods(SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
            nav.Hud!.RefreshBuildMenuVisuals();

            BuildBarView bar = nav.Hud.BuildBar;
            AssertThat(bar.Cards.Count).IsEqual(11);
            BuildCard card = bar.Cards[10];
            AssertThat(card.Type).IsEqual(_watchtower);
            AssertThat(card.Preview.Texture).IsSame(watchtower.PreviewIcon);
            AssertThat(card.Tooltip.GetContent()!.Title).IsEqual("Watchtower");
            AssertThat(card.Tooltip.GetContent()!.Cost!.Value.Wood).IsEqual(7);

            card.Button.InvokeClick();
            AssertThat(nav.Arena.PlacementController.ActiveBuildingType).IsEqual(_watchtower);
            AssertThat(nav.Hud.PlacementHint.BuildingName).IsEqual("Watchtower");
            Vector3 spot = UiTestHelper.FindSpot(match, _watchtower, Vector3.Zero);
            AssertThat(nav.Arena.PlacementController.TryConfirmPlacementAt(spot, new Vector2(500f, 300f))).IsTrue();
            match.RunTicks(1);

            Building? placed = null;
            foreach (Building building in match.GetBuildings(SideId.Cyan))
            {
                placed = building.Type == _watchtower ? building : placed;
            }

            AssertThat(placed).IsNotNull();
            AssertThat(placed!.DisplayName).IsEqual("Watchtower");
            AssertThat(placed.MaxHp).IsEqual(77);
            AssertThat(placed.IsUnderConstruction).IsTrue();
            AssertThat(match.LastView!.TryGetBuilding(placed.Id, out _)).IsTrue();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    public void ACatalogueWithARepeatedIdDoesNotLoad()
    {
        BuildingDefinition second = TestCatalogs.CopyBuilding(BuildingIds.Turret, b => b.DisplayName = "Second Turret");

        AssertThat(LoadFailure(second)).Contains("\"Second Turret\"").Contains("repeats the id \"turret\"");
    }

    [TestCase]
    public void ACatalogueWithAMissingIdDoesNotLoad()
    {
        BuildingDefinition nameless = TestCatalogs.CopyBuilding(BuildingIds.Turret, b => (b.Id, b.DisplayName) = ("", "Nameless Tower"));

        AssertThat(LoadFailure(nameless)).Contains("\"Nameless Tower\"").Contains("has no id");
    }

    [TestCase]
    public void ACatalogueWithAMalformedIdDoesNotLoad()
    {
        BuildingDefinition malformed = TestCatalogs.CopyBuilding(BuildingIds.Turret, b => b.Id = "Big Tower");

        AssertThat(LoadFailure(malformed)).Contains("\"Big Tower\" is not lowercase snake_case");
    }

    private static string LoadFailure(BuildingDefinition added)
    {
        try
        {
            MatchConfig.FromRules(TestCatalogs.RulesWithAdded(added));
        }
        catch (InvalidOperationException e)
        {
            return e.Message;
        }

        return "The catalogue loaded.";
    }
}

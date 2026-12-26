using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using NexusClash.World.Links;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Links;

/// <summary>A balloon and a pipe are set up in the panel of one of their ends, and seen on the Map while there is something to see.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LinkViewsTests
{
    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _grain = new("grain");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [BeforeTest]
    public void SetUp()
    {
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined"));
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(settings.Map) with { ObstacleDensity = 0 } });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void ABalloonFliesWhereItsPlayerTiesItWithItsLoadBelowIt()
    {
        EntityId near = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("balloon_mast"), _match.BesideHq(7f));
        EntityId far = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("balloon_mast"), _match.BesideHq(22f));
        MatchStaging.AddGoods(_match, near, StoreRole.Shelf, [new GoodAmount(_wood, 12)]);
        KnowHowBar bar = Selected(near);
        AssertThat(bar.Partners).ContainsExactly(far);
        bar.OnPartnerSelected(1);
        bar.Shelf.GetPopup().EmitSignal(PopupMenu.SignalName.IndexPressed, _match.Config.Goods.All.ToList().IndexOf(_wood));
        LinkViews views = LinkViews.FindFor(_match)!;
        for (int i = 0; i < 30 * TickRate.TicksPerSecond && Link?.Share is not (> 0.4f and < 0.9f); i++)
        {
            _match.RunTicks(1);
        }

        BalloonVisual balloon = views.Balloons.Values.Single();
        AssertThat(balloon.IsFlying).IsTrue();
        AssertThat(balloon.GlobalPosition.Y).IsGreater(Link!.From.Y + 4f);
        AssertThat(balloon.FindChild("LoadPoint").GetChild<Node3D>(0).Visible).IsTrue();
        AssertThat(Selected(near).StatusText).Contains(_match.Config.Goods.GetDisplayName(_wood));
    }

    [TestCase]
    public void ARightClickOnARivalsBalloonSendsTheSelectedToShootItDown()
    {
        EntityId mast = MatchStaging.AddFinished(_match, SideId.Orange, new DefinitionId("balloon_mast"), _match.BesideHq(9f));
        EntityId other = MatchStaging.AddSite(_match, SideId.Orange, new DefinitionId("balloon_mast"), _match.BesideHq(24f));
        _match.Simulation!.FinishConstruction(other);
        MatchStaging.AddGoods(_match, mast, StoreRole.Shelf, [new GoodAmount(_wood, 12)]);
        _match.Submit(MatchOrder.StockShelf(SideId.Orange, mast, _wood, true));
        EntityId shooter = MatchStaging.SpawnUnit(_match, SideId.Cyan, _match.Definitions!.Units.First(unit => unit.IsCombatUnit && unit.Weapon != null).Id, _match.BesideHq(14f));
        for (int i = 0; i < 20 * TickRate.TicksPerSecond && Link?.InAir == null; i++)
        {
            _match.RunTicks(1);
        }

        BalloonVisual balloon = LinkViews.FindFor(_match)!.Balloons.Values.Single();
        Unit selected = _match.GetUnits(SideId.Cyan).Single(unit => unit.Id == shooter);
        MatchStaging.SetAmmo(selected, 5);
        _nav.PlayerInput.Selection.SelectSingleUnit(selected);
        _nav.PlayerInput.HandleRightClickTarget(balloon.GetNode("HitBody"), balloon.GlobalPosition, shiftHeld: false);
        _match.RunTicks(1);
        AssertThat(_match.Simulation.GetUnit(shooter).Weapon!.Order).IsEqual(CombatOrder.Attacking);
    }

    [TestCase]
    public void ATrenchLiesOpenUntilItsPipeIsLaidAndItsGoodIsPickedInThePanel()
    {
        EntityId depot = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("depot"), _match.BesideHq(14f));
        EntityId end = EndBeside(_match.PlayerHq!.Id);
        EndBeside(depot);
        LinkViews views = LinkViews.FindFor(_match)!;
        AssertThat(views.Trenches.Values.Single().GetChildCount()).IsGreater(3);

        KnowHowBar bar = Selected(end);
        AssertThat(bar.Shelf.Visible).IsTrue();
        bar.Shelf.GetPopup().EmitSignal(PopupMenu.SignalName.IndexPressed, Link!.Detail!.Choices.ToList().IndexOf(_grain));
        for (int i = 0; i < 150 && Link!.Trouble != null; i++)
        {
            _match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(views.Trenches.Count).IsEqual(0);
        AssertThat(Link!.Detail!.Good).IsEqual(_grain);
        AssertThat(Selected(end).Shelf.Visible).IsFalse();
    }

    private LinkView? Link => _match.LastView!.Links.SingleOrDefault();

    private EntityId EndBeside(EntityId host)
    {
        _match.LastView!.TryGetBuilding(host, out BuildingView shown);
        EntityId end = MatchStaging.AddSite(_match, SideId.Cyan, new DefinitionId("pipe_end"), shown.Position.ToGodot() + new Vector3(0.5f, 0f, (shown.Footprint.Y * 0.5f) + 0.5f));
        _match.Simulation!.FinishConstruction(end);
        _match.RunTicks(1);
        return end;
    }

    private KnowHowBar Selected(EntityId building)
    {
        _match.RunTicks(1);
        _nav.PlayerInput.Selection.SelectSingleBuilding(_match.GetBuildings(SideId.Cyan).First(each => each.Id == building));
        _nav.Hud!.SelectionView.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return _nav.Hud.SelectionView.KnowHowBar;
    }
}

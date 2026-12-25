using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Cards.Props;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Schemes;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Schemes;

/// <summary>Schemes from the player's side: every button and click gives its Order, and the HUD and the Map show what came of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SchemesHudTests
{
    private static readonly DefinitionId _strike = new("strike");
    private static readonly DefinitionId _watchman = new("watchman");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Seats = MatchSeats.HostVsBot }, new DefinitionId("short_economy")));
        _nav = UiTestHelper.CreateMatchScene(out Node3D created, eventSeed: 2);
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(2);
    }

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void ASchemeIsBoughtFromTheStallAndUsedOnTheBuildingClicked()
    {
        BackMarketBar bar = _nav.Hud!.Deals.BackMarket;
        _nav.Hud.Deals.Refresh();
        AssertThat(bar.PocketButtons.Count).IsEqual(0);
        bar.StallButtons.First(button => button.Scheme?.Card?.Id == _watchman.Value).Button.InvokeClick();
        _match.RunTicks(1);
        _nav.Hud.Deals.Refresh();

        SchemeButton held = bar.PocketButtons.Single();
        held.Button.InvokeClick();
        AssertThat(_nav.PlayerInput.AimedScheme).IsEqual(_watchman);
        _nav.PlayerInput.ConfirmScheme(_nav.Arena!.PlayerHq, Vector2.Zero);
        AssertThat(_nav.PlayerInput.AimedScheme).IsNull();
        _match.RunTicks(1);
        _nav.Hud.Deals.Refresh();

        AssertThat(bar.PocketButtons.Count).IsEqual(0);
        AssertThat(_match.LastView!.Cards.Single().Target.Building).IsEqual(_nav.Arena.PlayerHq.Id);
        AssertThat(Props().Props.Count).IsEqual(1);
    }

    [TestCase]
    public async Task AStrikeShowsItsBrazierFirstAndAClickOnThatExposesTheSender()
    {
        EntityId id = _match.Simulation!.AddBuilding(_match.LocalSide, BuildingIds.RobotFactory, new System.Numerics.Vector3(8f, 0f, 8f));
        MatchStaging.SpawnUnit(_match, SideId.Orange, UnitIds.Worker, new Vector3(12f, 0f, 8f));
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? factory)).IsTrue();
        StallSlot slot = _match.Simulation.BackMarket!.Slots.First(each => each.Scheme == _strike);
        _match.Submit(MatchOrder.BuyScheme(SideId.Orange, slot.Offer));
        _match.RunTicks(1);
        _match.Submit(MatchOrder.PlayScheme(SideId.Orange, _strike, id));
        _match.RunTicks(2);

        CardProp prop = Props().Props.Values.Single();
        AssertThat(prop.ShowsWorking).IsFalse();
        AssertThat(prop.SenderText).IsEmpty();
        AssertThat(_nav.PlayerInput.TryClickTell(prop)).IsTrue();
        _match.RunTicks(1);
        AssertThat(prop.Tell).IsNull();
        AssertThat(_match.LastView!.Market!.Ticker.OfType<SenderExposed>().Single().Side).IsEqual(SideId.Orange);

        // It works all the same, until the crew is paid.
        _match.RunTicks(10 * TickRate.TicksPerSecond);
        AssertThat(prop.ShowsWorking).IsTrue();
        _nav.PlayerInput.Selection.SelectSingleBuilding(factory!);
        AssertThat(_nav.Hud!.SelectionView.CardBar.StatusText).StartsWith("On strike for ");
        _nav.Hud.SelectionView.CardBar.BuyOffButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.Simulation.CardsInPlay.Count).IsEqual(0);
        SceneTree tree = _nav.GetTree();
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        AssertThat(_nav.Hud.SelectionView.CardBar.Visible).IsFalse();
    }

    private CardProps Props() => UiTestHelper.FindAllOfType<CardProps>(_nav).Single();
}

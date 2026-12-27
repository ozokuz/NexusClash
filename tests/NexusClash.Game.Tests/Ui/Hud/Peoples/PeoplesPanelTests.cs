using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.MapEvents;
using NexusClash.Ui.Hud.Peoples;
using NexusClash.Ui.Screens;
using NexusClash.World.Peoples;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Peoples;

/// <summary>Neutral peoples from the player's side: what they think is read in the panel, their flag flies on the Map, and Workers are sent to them from there.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PeoplesPanelTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    private PeoplesPanel Panel => _nav.Hud!.Peoples;

    [BeforeTest]
    public void SetUp()
    {
        PeoplesStaging.ChooseMatch(string.Empty);
        _nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void ThePanelTellsWhatTheyWantAndThinkAndSendsWorkers()
    {
        PeopleView people = Show("dry_ferry");
        AssertThat(Panel.Title).IsEqual("The Dry Ferry");
        AssertThat(Panel.Tabs.Count(tab => tab.Visible)).IsEqual(_match.LastView!.Peoples.Count);
        PeoplesRecord rules = _match.Simulation!.Mode.Events!.Peoples!;
        AssertThat(Row("Cyan").Value).IsEqual($"0/{rules.MostLiking}");

        _match.Simulation.StageLiking(people.Id, SideId.Cyan, rules.FlagLiking);
        _match.RunTicks(1);
        Panel._Process(0.0);
        AssertThat(Row("Cyan").Value).IsEqual($"{rules.FlagLiking}/{rules.MostLiking}");
        AssertThat(Row("Flag").Text).Contains("Cyan");
        PeoplePlaces places = _nav.FindChildren("PeoplePlaces", owned: false).OfType<PeoplePlaces>().Single();
        AssertThat(places.Flags[people.Id]).IsEqual(SideId.Cyan);
        AssertThat(places.Rivers.Single().Tiles).IsGreater(0);

        // They light a fire once that Side is about to win by Renown.
        AssertThat(places.Fires).IsEmpty();
        _match.Simulation.StageRenown(SideId.Cyan, rules.Victory!.Renown);
        _match.RunTicks(2);
        AssertThat(places.Fires).ContainsExactly(people.Id);

        EntityId worker = MatchStaging.SpawnUnit(_match, SideId.Cyan, _match.Definitions!.Units.First(unit => unit is { Gathering: not null, Hero: null }).Id, _match.GetHq(SideId.Cyan)!.GlobalPosition + new Vector3(6f, 0f, 6f));
        _match.RunTicks(1);
        _nav.PlayerInput.Selection.SelectSingleUnit(_match.GetUnits(SideId.Cyan).Single(unit => unit.Id == worker));
        Panel._Process(0.0);
        Row("Planks").Button.InvokeClick();
        _match.RunTicks(2);
        AssertThat(_match.LastView!.Units.Single(unit => unit.Id == worker).Detail?.Activity.Kind).IsEqual(UnitActivityKind.DeliveringToEvent);

        // Whoever knows how sends the same Worker as an envoy.
        _match.Simulation.StageTechnologies(SideId.Cyan, new DefinitionId("envoys"));
        _match.RunTicks(1);
        int gift = _match.EffectOf<SendEnvoys>(SideId.Cyan)!.Gift;
        _match.Simulation.StageGoods(_match.GetHq(SideId.Cyan)!.Id, StoreRole.Depot, [new GoodAmount(new DefinitionId("tools"), gift)]);
        _match.RunTicks(1);
        Panel._Process(0.0);
        Panel.Rows.First(row => row.Text == $"takes them {gift} Tools").Button.InvokeClick();
        _match.RunTicks(2);
        AssertThat(_match.LastView!.Units.Single(unit => unit.Id == worker).Detail?.Activity.Kind).IsEqual(UnitActivityKind.MovingAsEnvoy);
    }

    private PeopleView Show(string id)
    {
        PeopleView people = PeoplesStaging.Live(_match, new DefinitionId(id));
        _nav.Hud!._Process(0.0);
        AssertThat(_nav.Hud.PeoplesButton.Visible).IsTrue();
        _nav.Hud.PeoplesButton.InvokeClick();
        Panel.Open(_match.LastView!.Peoples.ToList().FindIndex(each => each.Id == people.Id));
        return people;
    }

    private EventRow Row(string title) => Panel.Rows.FirstOrDefault(row => row.Title == title) ?? throw new System.InvalidOperationException($"No row \"{title}\" among: {string.Join(", ", Panel.Rows.Select(row => row.Title))}");
}

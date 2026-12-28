using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Glades;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.World;
using NexusClash.World.Glades;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Glades;

/// <summary>A Glade from the player's side: its card and its place on the Map tell what the Side knows, and buttons and clicks open, share and answer it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class GladeHudTests
{
    private static readonly DefinitionId _gift = new("gift");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    private GladeCard Card => _nav.Hud!.GladeCard;

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void AButtonAndARightClickCutAGladeOpenAndTheCardTellsNoMoreThanTheSideKnows()
    {
        Begin("long_combined");
        GladeView glade = GladeStaging.NearestTo(_match, SideId.Cyan);
        string cover = _match.Config.FindGladeCover(glade.Cover)!.DisplayName;
        GladePlace place = _nav.GetNode<GladePlaces>("MatchSystems/GladePlaces").Places[glade.Id];
        int standing = place.Cover.Standing;
        Unit[] workers = Workers(GladeStaging.SpawnAtEdge(_match, SideId.Cyan, glade, 2));
        AssertThat(Card.Visible).IsFalse();

        _nav.PlayerInput.PickGlade(glade.Id);
        Play(1);
        AssertThat(Card.Title).Contains(cover);
        AssertThat(Card.StonesText).Contains("quiet");
        AssertThat(Card.SignText).IsEmpty();
        AssertThat(Card.Choices.Count()).IsEqual(0);
        AssertThat(place.Prop).IsNull();

        _nav.PlayerInput.Selection.SelectSingleUnit(workers[0]);
        Card.ListenButton.InvokeClick();
        PlayUntil(() => Card.SignText.Length > 0);
        AssertThat(Card.ListenButton.Visible).IsFalse();

        Card.OpeningButtons[0].InvokeClick();
        _nav.PlayerInput.Selection.SelectSingleUnit(workers[1]);
        Vector3 middle = glade.Position.ToGodot();
        Vector3 there = CoverNearest(middle + (workers[1].GlobalPosition - middle).Rotated(Vector3.Up, Mathf.Pi / 4f), glade);
        AssertThat(_nav.PlayerInput.GladeHintAt(there)).Contains("Right-click");
        _nav.PlayerInput.HandleRightClickTarget(place, there, false);
        PlayUntil(() => GladeStaging.Find(_match, glade).Lanes.Count == 2);

        PlayUntil(() => GladeStaging.Find(_match, glade).IsOpen);
        _match.Submit(TestUnits.Move(SideId.Cyan, [workers[1].Id], middle));
        PlayUntil(() => GladeStaging.Find(_match, glade).Content != null);
        AssertThat(place.Cover.Standing).IsLess(standing);
        AssertThat(place.Prop).IsNotNull();
        AssertThat(place.LabelText).IsEqual(Card.Title);
        AssertThat(Card.Title).NotContains(cover);
        AssertThat(Card.Choices.Count()).IsGreater(1);
        AssertThat(Card.CampHint).IsNotEmpty();
    }

    /// <summary>The card shuts the gate of an Old wall that it opened, and the leaves stand there again.</summary>
    [TestCase]
    public void AButtonShutsTheGateOfAnOldWall()
    {
        Begin("long_combined");
        GladeView glade = GladeStaging.AddNearCyan(_match, new DefinitionId("warm_stove"), new DefinitionId("old_wall"));
        MatchStaging.AddGoods(_match, _match.GetHq(SideId.Cyan)!.Id, StoreRole.Depot, [new GoodAmount(new DefinitionId("tools"), 1)]);
        Unit[] workers = Workers(GladeStaging.SpawnAtEdge(_match, SideId.Cyan, glade, 1));
        _nav.PlayerInput.PickGlade(glade.Id);
        _nav.PlayerInput.Selection.SelectSingleUnit(workers[0]);
        Play(1);
        AssertThat(Card.ShutButton.Visible).IsFalse();

        Card.OpeningButtons.Single(button => button.Text.StartsWith("Open the gate")).InvokeClick();
        PlayUntil(() => Card.ShutButton.Visible);
        Card.ShutButton.InvokeClick();
        PlayUntil(() => GladeStaging.Find(_match, glade).Gate == GladeGate.Shut);
        AssertThat(Card.ShutButton.Visible).IsFalse();
    }

    [TestCase]
    public void TheCardSharesAChoiceWithTheOtherCampAndTheOfferSaysWhich()
    {
        Begin("long_combined");
        GladeView glade = GladeStaging.AddNearCyan(_match, new DefinitionId("warm_stove"), new DefinitionId("thicket"));
        EntityId[] ours = GladeStaging.SpawnAtEdge(_match, SideId.Cyan, glade, 2);
        GladeStaging.OpenUp(_match, SideId.Cyan, glade, ours);
        GladeStaging.StageCamp(_match, SideId.Cyan, glade, ours);
        GladeStaging.StageCamp(_match, SideId.Orange, glade, GladeStaging.SpawnAtEdge(_match, SideId.Orange, glade, 2));
        _nav.PlayerInput.PickGlade(glade.Id);
        Play(1);

        GladeChoiceRow gift = Card.Choices.First(row => row.ShareButton.Visible);
        gift.ShareButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(_match.LastView!.SideOf(SideId.Cyan)!.Offers!.Open.Single().Terms.To).IsEqual(SideId.Orange);

        _match.Submit(MatchOrder.MakeOffer(SideId.Orange, new OfferTerms(SideId.Cyan, [OfferItem.Share(_gift, glade.Id)], [])));
        Play(1);
        _nav.Hud!.OfferCard.Refresh();
        AssertThat(_nav.Hud.OfferCard.GetsText).Contains(gift.ChoiceName).Contains(Card.Title);
        _nav.Hud.OfferCard.YesButton.InvokeClick();
        Play(1);
        AssertThat(gift.Bars.Single().Text).Contains($"with {SideNames.Of(SideId.Orange)}");
    }

    /// <summary>A Side whose crews learned another way has a button for it on each Choice, and Choices that take a technology are shown to it.</summary>
    [TestCase]
    public void TechnologiesAboutGladesHaveTheirButtons()
    {
        Begin("long_combined", mapSeed: 4247);
        _match.Simulation!.StageTechnologies(SideId.Cyan, new DefinitionId("careful_hands"), new DefinitionId("tame_guardians"));
        EntityId nest = OpenPerilous("lamp_mother", out EntityId[] crew);
        GladeStaging.StageCamp(_match, SideId.Cyan, GladeStaging.NearestTo(_match, SideId.Cyan, GladeDanger.Perilous), crew);
        _nav.PlayerInput.PickGlade(nest);
        Play(1);
        AssertThat(Card.Choices.Any(row => row.ChoiceName == "Lead her home")).IsTrue();
        GladeChoiceRow slow = Card.Choices.First(row => row.WayButton is { Visible: true, Disabled: false });
        slow.WayButton.InvokeClick();
        Play(1);
        AssertThat(_match.LastView!.Glades!.Find(nest)!.Camps.Single().IsByWay).IsTrue();
        AssertThat(slow.WayButton.Visible).IsFalse();
    }

    [TestCase]
    public void InShortEconomyTheCardSendsAPartyWithALoadThatChoosesWhenItsTurnComes()
    {
        // A Map whose first called Glade has a Choice that Planks pay for.
        Begin("short_economy", mapSeed: 4247);
        GladeView glade = GladeStaging.StageCall(_match, isTurn: false);
        Unit worker = Workers([.. _match.GetUnits(SideId.Cyan).Select(unit => unit.Id)])[^1];
        Play(1);
        AssertThat(Card.Glade!.Call).IsNotNull();

        // The card shows the first called one by itself. The one before may still be open when the next is called.
        _nav.PlayerInput.PickGlade(glade.Id);
        Play(1);
        AssertThat(Card.Glade!.Id).IsEqual(glade.Id);
        AssertThat(Card.OpeningButtons.Any(button => button.IsVisibleInTree())).IsFalse();

        _nav.PlayerInput.Selection.SelectSingleUnit(worker);
        Card.Survey.SendButton.InvokeClick();
        Play(1);
        AssertThat(Card.Survey.PartiesText).Contains("You: ");
        AssertThat(Card.Survey.CanSend).IsFalse();

        PlayUntil(() => Card.Choices.Any(row => row.ChooseButton.Visible));
        Card.Choices.First(row => row.ChooseButton.Visible).ChooseButton.InvokeClick();
        Play(1);
        AssertThat(GladeStaging.Find(_match, glade).Content!.Answers.Any(answer => answer.Side == SideId.Cyan)).IsTrue();
        AssertThat(Card.Choices.Count(row => row.NoteText == "Chosen by you")).IsEqual(1);
    }

    [TestCase]
    public void TheCardOfAPerilousGladeUsesWhatWasCarriedHome()
    {
        // A Map whose Glade lies near enough: from 44 m away she catches those who carry her eggs.
        Begin("long_combined", mapSeed: 4247);
        EntityId eggs = OpenPerilous("lamp_mother", out EntityId[] crew);
        GladeStaging.Choose(_match, SideId.Cyan, GladeStaging.StageCamp(_match, SideId.Cyan, GladeStaging.NearestTo(_match, SideId.Cyan, GladeDanger.Perilous), crew), new DefinitionId("take_eggs"));
        _nav.PlayerInput.PickGlade(eggs);
        PlayUntil(() => Card.Burdens.Text.Length > 0);
        PlayUntil(() => Card.Burdens.Buttons.Any(IsForUse));
        int eggsLeft = _match.LastView!.Glades!.Burdens.Count;
        Card.Burdens.Buttons.First(IsForUse).InvokeClick();
        Play(1);
        AssertThat(_match.LastView!.Glades!.Burdens.Count).IsLess(eggsLeft);

        static bool IsForUse(UiButton button) => !button.Text.StartsWith("Carry", System.StringComparison.Ordinal);
    }

    [TestCase]
    public void TheCardOfAPerilousGladeSendsFightersIn()
    {
        Begin("long_combined");
        EntityId foundry = OpenPerilous("old_foundry", out EntityId[] crew);
        Vector3 beside = _match.Simulation!.GetUnit(crew[0]).Position.ToGodot();
        EntityId spawned = MatchStaging.SpawnUnit(_match, SideId.Cyan, UnitIds.CombatRobot, beside);
        Unit fighter = _match.GetUnits(SideId.Cyan).Single(unit => unit.Id == spawned);
        _nav.PlayerInput.PickGlade(foundry);
        _nav.PlayerInput.Selection.SelectSingleUnit(fighter);
        Play(1);
        Card.Choices.Single(row => row.ChooseButton.Visible).ChooseButton.InvokeClick();
        PlayUntil(() => Card.Choices.Any(row => row.Bars.Any()));
    }

    private EntityId OpenPerilous(string content, out EntityId[] crew)
    {
        GladeView glade = GladeStaging.NearestTo(_match, SideId.Cyan, GladeDanger.Perilous);
        _match.Simulation!.StageGlade(glade.Id, new DefinitionId(content));
        crew = GladeStaging.SpawnAtEdge(_match, SideId.Cyan, glade, 3);
        GladeStaging.OpenUp(_match, SideId.Cyan, glade, crew);
        return glade.Id;
    }

    private static Vector3 CoverNearest(Vector3 from, GladeView glade)
    {
        CoverScreen screen = glade.Screen();
        return Enumerable.Range(0, screen.Count).Where(cell => screen[cell]).Select(cell => screen.CenterOf(cell).ToGodot()).MinBy(center => center.DistanceSquaredTo(from));
    }

    private Unit[] Workers(EntityId[] ids) => [.. ids.Select(id => _match.GetUnits(SideId.Cyan).Single(unit => unit.Id == id)).Where(unit => unit.Type == UnitIds.Worker)];

    [TestCase]
    public async Task ALongCardStaysAboveTheBuildBarWithItsChoicesInReach()
    {
        Begin("short_economy");
        foreach (EntityId each in _match.Simulation!.GladesWith(GladeDanger.Quiet))
        {
            _match.Simulation.StageGlade(each, new("stuck_merchant"), new() { Twist = new("moved_in"), Tenant = new("pickpockets"), Prize = new("lost_purse"), Hint = new("strange_tracks") });
        }

        _nav.PlayerInput.PickGlade(GladeStaging.StageCall(_match, isTurn: true).Id);
        await Frames(3);
        AssertThat(Card.Story).IsNotEmpty();
        AssertThat(_nav.Hud!.Panels[HudPanelTable.Glades].GetGlobalRect().End.Y).IsLess(_nav.Hud.BuildBar.Panel.GetGlobalRect().Position.Y);

        // One of its own, as the HUD would give its card the whole room again.
        GladeCard tight = GD.Load<PackedScene>("res://Game/Ui/Hud/Glades/glade_card.tscn").Instantiate<GladeCard>();
        _nav.AddChild(tight);
        tight.Room = 340f;
        tight.Bind(_match, _nav.PlayerInput);
        await Frames(6);
        AssertThat(tight.Story).IsEmpty();
        AssertThat(tight.Changes).Contains("robbers");
        AssertThat(tight.Size.Y).IsLessEqual(tight.Room);
        AssertThat(tight.Choices.Any(row => row.ChooseButton.IsVisibleInTree() && tight.GetGlobalRect().Encloses(row.ChooseButton.GetGlobalRect()))).IsTrue();
    }

    private async Task Frames(int count)
    {
        SceneTree tree = _host!.GetTree();
        for (int frame = 0; frame < count; frame++)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
    }

    private void Begin(string mode, int mapSeed = 4242)
    {
        // On a Map as small as Short Combat's: the seeds were picked for what lies on those.
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = mapSeed }, new DefinitionId(mode));
        SceneRoutes.UseMatchSettings(settings with { Map = settings.Fit(MatchSettings.Default.Map) });
        _nav = UiTestHelper.CreateMatchScene(out _host, eventSeed: 5);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    private void Play(int seconds)
    {
        _match.RunTicks(seconds * TickRate.TicksPerSecond);
        Card.Refresh();
    }

    private void PlayUntil(System.Func<bool> isThere)
    {
        for (int second = 0; second < 600 && !isThere(); second++)
        {
            Play(1);
        }

        AssertThat(isThere()).IsTrue();
    }
}

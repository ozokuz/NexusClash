using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Factions.Rules;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using Orcs = NexusClash.Simulation.Tests.Shared.ShippedGorrakai;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player has Warmother Ursha challenge an enemy, roar and change an Oath by the names the Side was offered.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class UrshaInputTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private Unit _ursha = null!;
    private Vector3 _spot;
    private readonly List<string> _refusals = [];

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [Orcs.Id, new DefinitionId("clankers")] });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = _nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = _nav.Arena.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _refusals.Clear();
        _input.OrderRefused += _refusals.Add;
        _spot = OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 14f), 7f);
        _ursha = _match.SpawnUnit(SideId.Cyan, HeroIds.Ursha, _spot);
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(_ursha);
        Refresh();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void AChallengeAndTheRoarShowOnTheUnitsAndTheirButtonsCoolDown()
    {
        Unit enemy = _match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, _spot + new Vector3(5f, 0f, 0f));
        _match.RunTicks(1);
        AssertThat(_panel.AbilityButtons.Count(button => button.IconTexture != null)).IsEqual(5);

        Press(GameActions.HeroFirstCombat);
        _input.ConfirmAim(enemy, Vector3.Zero, Vector2.Zero);
        Press(GameActions.HeroSecondCombat);
        _match.RunTicks(2);
        Refresh();

        AssertThat(ButtonOf(AbilitySlot.FirstCombat).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Ursha, AbilitySlot.FirstCombat));
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Ursha, AbilitySlot.SecondCombat));
        AssertThat(IconsOf(_ursha)).IsEqual("Challenged Undying");
        AssertThat(IconsOf(enemy)).IsEqual("Challenged");
        AssertThat(_panel.DetailsLabel.Text).Contains("In a duel: can only attack its opponent");
    }

    [TestCase]
    public async Task AStatusLineThatJustFitsNeverHidesPartOfHerAbilityButtons()
    {
        _match.SpawnUnit(SideId.Cyan, Orcs.Drummer, _spot + new Vector3(-2f, 0f, 0f));
        _match.RunTicks(1);
        await Frame();
        Press(GameActions.HeroSecondCombat);
        _match.RunTicks(1);
        await Frame();
        AssertThat(_panel.DetailsLabel.Text).Contains("Deals more damage  •  Can't fall below 1 HP");

        Control first = _panel.AbilityButtons[0].Button;
        ScrollContainer scroll = first.GetParent().GetParent().GetParent<ScrollContainer>();
        for (int i = 0; i < 6; i++)
        {
            await Frame();
            AssertThat(scroll.GetGlobalRect().Encloses(first.GetGlobalRect())).OverrideFailureMessage($"Frame {i}: {first.GetGlobalRect()} is cut off by {scroll.GetGlobalRect()}").IsTrue();
        }
    }

    [TestCase]
    public void SwearItLoudOffersTheOtherOathsByNameAndOnlyOnce()
    {
        Press(GameActions.HeroSupport);
        AssertThat(_input.ChoosingAbility).IsNull();
        AssertThat(_refusals.Single()).IsEqual("You have sworn no Oath to change");

        DefinitionId[] offers = Swear();
        RuleDefinition rule = _match.Config!.GetRule(SideId.Cyan, OathsRecord.Rule)!;
        Press(GameActions.HeroSupport);
        Refresh();
        string[] names = [.. offers.Skip(1).Select(oath => rule.SubjectOf(oath)!.DisplayName)];
        AssertThat(_panel.ChoiceButtons.Select(button => button.Text).ToArray()).IsEqual(names);
        Press(GameActions.OfChoice(3)!);
        AssertThat(_input.ChoosingAbility).IsEqual(AbilitySlot.Support);

        _panel.ChoiceButtons[1].InvokeClick();
        _match.RunTicks(2);
        Refresh();
        AssertThat(_match.Simulation!.OathsOf(SideId.Cyan)!.Sworn).IsEqual(offers[2]);
        AssertThat(ButtonOf(AbilitySlot.Support).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Ursha, AbilitySlot.Support));
        AssertThat(_panel.ChoiceButtons.Count).IsEqual(0);
    }

    [TestCase]
    public void TheChoiceClosesWhenTheOathItWouldChangeEnds()
    {
        Swear();
        Press(GameActions.HeroSupport);
        AssertThat(_input.ChoosingAbility).IsEqual(AbilitySlot.Support);

        _match.RunTicks(121 * TickRate.TicksPerSecond);
        _input._Process(0.0);

        AssertThat(_input.ChoosingAbility).IsNull();
    }

    /// <summary>Swears the first Oath the Side is offered, and returns all it was offered.</summary>
    private DefinitionId[] Swear()
    {
        _match.Simulation!.AddBuilding(SideId.Cyan, Orcs.MootStone, _match.OnGround(_spot + new Vector3(-6f, 0f, 0f)).ToNumerics());
        _match.RunTicks(2);
        SideOaths oaths = _match.Simulation.OathsOf(SideId.Cyan)!;
        DefinitionId[] offers = [.. oaths.Offers];
        _match.Submit(MatchOrder.Choose(SideId.Cyan, offers[0]));
        _match.RunTicks(1);
        AssertThat(oaths.Sworn).IsEqual(offers[0]);
        return offers;
    }

    private static async Task Frame()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }

    private static string IconsOf(Unit unit) =>
        string.Join(' ', unit.GetNode<UnitConditionIcons>("Visuals/HealthBarAnchor/ConditionIcons").GetChildren().OfType<Sprite3D>().Where(icon => icon.Visible).Select(icon => icon.Name));

    private void Press(GameAction key) => _input.HandleHotkey(key, addHeld: false, _match);

    private AbilityButton ButtonOf(AbilitySlot slot) => _panel.AbilityButtons.Single(button => button.Slot == slot);

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

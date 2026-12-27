using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using Orcs = NexusClash.Simulation.Tests.Shared.ShippedGorrakai;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player has Skarn One-Drum drum, break the enemies' beat and sound the moot.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SkarnInputTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private Unit _skarn = null!;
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
        _skarn = _match.SpawnUnit(SideId.Cyan, HeroIds.Skarn, _spot);
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(_skarn);
        Refresh();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void WarBeatStaysLitUntilTurnedOffAndTheOtherCastsShowTheirRhythm()
    {
        Unit enemy = _match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, _spot + new Vector3(4f, 0f, 0f));
        _match.SpawnUnit(SideId.Cyan, Orcs.Cleaver, _spot + new Vector3(-2f, 0f, 0f));
        _match.RunTicks(1);
        AssertThat(_panel.AbilityButtons.Count(button => button.IconTexture != null)).IsEqual(5);
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).BonusText).IsEqual("");

        float step = ShippedAbilities.Effect<Rhythm>(HeroIds.Skarn).StepBonus;
        Press(GameActions.HeroFirstCombat);
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).IsLit).IsTrue();
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).BonusText).IsEqual("");
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).BonusText).IsEqual(ShippedAbilities.Bonus(step));
        AssertThat(ButtonOf(AbilitySlot.CombatPassive).BonusText).IsEqual("");
        AssertThat(_panel.DetailsLabel.Text).Contains("Drumming");
        AssertThat(IconsOf(_skarn)).IsEqual("Drumming");
        _input.IssueAttackOrderForLocalPlayer([_skarn], enemy);
        _match.RunTicks(1);
        AssertThat(_refusals.Single()).IsEqual("Stop drumming first");

        Press(GameActions.HeroSecondCombat);
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).BonusText).IsEqual("");
        AssertThat(ButtonOf(AbilitySlot.SecondCombat).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Skarn, AbilitySlot.SecondCombat));
        AssertThat(ButtonOf(AbilitySlot.Support).BonusText).IsEqual(ShippedAbilities.Bonus(2f * step));
        AssertThat(IconsOf(enemy)).IsEqual("Silenced");

        Press(GameActions.HeroFirstCombat);
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).IsLit).IsFalse();
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Skarn, AbilitySlot.FirstCombat));
    }

    [TestCase]
    public void TheMootRaisesAHornWhereHeStands()
    {
        AbilityAreas areas = _nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas");
        Press(GameActions.HeroSupport);
        AssertThat(_refusals.Single()).IsEqual("Nothing here for that ability");

        _match.SpawnUnit(SideId.Cyan, Orcs.Cleaver, _spot + new Vector3(5f, 0f, 0f));
        _match.RunTicks(1);
        Press(GameActions.HeroSupport);

        AssertThat(ButtonOf(AbilitySlot.Support).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Skarn, AbilitySlot.Support));
        AbilityAreaVisual horn = areas.Visuals.Values.Single();
        AssertThat(new Vector2(horn.Position.X - _skarn.GlobalPosition.X, horn.Position.Z - _skarn.GlobalPosition.Z).Length()).IsLess(0.5f);
    }

    private static string IconsOf(Unit unit) =>
        string.Join(' ', unit.GetNode<UnitConditionIcons>("Visuals/HealthBarAnchor/ConditionIcons").GetChildren().OfType<Sprite3D>().Where(icon => icon.Visible).Select(icon => icon.Name));

    private void Press(GameAction key)
    {
        _input.HandleHotkey(key, addHeld: false, _match);
        _match.RunTicks(2);
        Refresh();
    }

    private AbilityButton ButtonOf(AbilitySlot slot) => _panel.AbilityButtons.Single(button => button.Slot == slot);

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

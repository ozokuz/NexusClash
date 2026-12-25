using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using Bees = NexusClash.Simulation.Tests.Shared.ShippedCombhold;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player has Sir Bumble fly at an enemy and draw enemies to himself, and sees when his plate is ready.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class BumbleInputTests
{
    private Node3D? _host;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private Unit _bumble = null!;
    private Vector3 _spot;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [Bees.Id, new DefinitionId("clankers")] });
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = nav.Arena.PlayerInput;
        _panel = nav.Hud!.SelectionView;
        _spot = OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 14f), 7f);
        _bumble = _match.SpawnUnit(SideId.Cyan, HeroIds.Bumble, _spot);
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(_bumble);
        Refresh();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void ThePassiveButtonCountsDownToHisPlateAndThePanelSaysWhenItIsReady()
    {
        AssertThat(ButtonOf(AbilitySlot.CombatPassive).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Bumble, AbilitySlot.CombatPassive));
        AssertThat(_panel.DetailsLabel.Text).NotContains("Ignores the next hit");

        _match.RunTicks(Mathf.CeilToInt(ShippedAbilities.Effect<IgnoreHit>(HeroIds.Bumble).AfterSeconds * TickRate.TicksPerSecond));
        Refresh();

        AssertThat(ButtonOf(AbilitySlot.CombatPassive).CooldownText).IsEqual("");
        AssertThat(_panel.DetailsLabel.Text).Contains("Ignores the next hit");
    }

    [TestCase]
    public void HeIsAimedAtAnEnemyAndStunsItAndHisTauntShowsOnIt()
    {
        Unit enemy = _match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, _spot + new Vector3(4f, 0f, 0f));
        MatchStaging.SetAmmo(enemy, enemy.MagazineCapacity);
        _match.RunTicks(1);
        _input.UseAbility(AbilitySlot.FirstCombat);
        AssertThat(_input.AimedAbility).IsEqual(AbilitySlot.FirstCombat);
        _input.ConfirmAim(enemy, Vector3.Zero, Vector2.Zero);
        _match.RunTicks(TickRate.TicksPerSecond / 2);
        Refresh();
        AssertThat(ConditionsOf(enemy).HasFlag(UnitConditionFlags.Stunned)).IsTrue();
        AssertThat(ButtonOf(AbilitySlot.FirstCombat).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Bumble, AbilitySlot.FirstCombat));

        _input.UseAbility(AbilitySlot.SecondCombat);
        _match.RunTicks(2);
        AssertThat(ConditionsOf(enemy).HasFlag(UnitConditionFlags.Taunted)).IsTrue();
        _input.Selection.SelectSingleUnit(enemy);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("must attack the Hero near it");
    }

    private UnitConditionFlags ConditionsOf(Unit unit) => _match.LastView!.Units.Single(view => view.Id == unit.Id).Conditions;

    private AbilityButton ButtonOf(AbilitySlot slot) => _panel.AbilityButtons.Single(button => button.Slot == slot);

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

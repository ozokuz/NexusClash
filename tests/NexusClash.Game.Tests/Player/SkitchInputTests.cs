using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using Kobolds = NexusClash.Simulation.Tests.Shared.ShippedCinderhoard;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The player has Skitch the Taxman spend the Hoard and lay traps, and sees what his hits and his Audit do.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SkitchInputTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;
    private Unit _skitch = null!;
    private Vector3 _spot;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { Seats = MatchSeats.HostVsBot, Factions = [Kobolds.Id, new DefinitionId("clankers")] });
        _nav = UiTestHelper.CreateMatchScene(out _host);
        SceneRoutes.SceneChanger = _ => { };
        _match = _nav.Arena!.MatchController;
        _match.SetBotEnabled(false);
        _input = _nav.Arena.PlayerInput;
        _panel = _nav.Hud!.SelectionView;
        _spot = OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 14f), 7f);
        _skitch = _match.SpawnUnit(SideId.Cyan, HeroIds.Skitch, _spot);
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(_skitch);
        Refresh();
    }

    [AfterTest]
    public void TearDown()
    {
        UiTestHelper.CleanupUiSingletonsAndHost(_host!);
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void EachShareSaysWhatItLeavesOfTheHoardAndFollowsTheStockpile()
    {
        int level = _match.Definitions!.GetFaction(Kobolds.Id).Hoard!.WeightPerLevel;
        SetWood(4 * level);
        _input.HandleHotkey(Key.X, shiftHeld: false, _match);
        Refresh();
        Label prompt = _panel.GetNode<Label>("../Margin/Content/Scroll/Sections/AbilityChoice/Prompt");
        AssertThat(prompt.Text).IsEqual("For the Hoard!: choose\nQuarter: Hoard drops from level 4 to 3\nHalf: Hoard drops from level 4 to 2\nAll: Hoard drops from level 4 to 0");
        AssertThat(_panel.ChoiceButtons.Select(button => button.Text).ToArray()).IsEqual(new[] { "Quarter", "Half", "All" });

        SetWood(level * 5 / 4);
        AssertThat(prompt.Text).Contains("Quarter: Hoard drops from level 1 to 0");
        SetWood(level * 5 / 2);
        AssertThat(prompt.Text).Contains("Quarter: Hoard drops from level 2 to 1");

        _input.HandleHotkey(Key.Key2, shiftHeld: false, _match);
        _match.RunTicks(2);
        AssertThat(_match.LastView!.SideOf(SideId.Cyan)!.Goods!.Value[ShippedGoods.Wood]).IsEqual(level * 5 / 4);
        AssertThat(_match.LastView.Units.Single(unit => unit.Id == _skitch.Id).Armour).IsGreater(0);
    }

    [TestCase]
    public void ATrapFillsItsRingOnceItIsReady()
    {
        AbilityAreas areas = _nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas");
        _match.Submit(MatchOrder.CastAbility(SideId.Cyan, _skitch.Id, AbilitySlot.FirstCombat, (_spot + new Vector3(4f, 0f, 0f)).ToNumerics()));
        _match.RunTicks(2);
        AbilityAreaVisual trap = areas.Visuals.Values.Single();
        AssertThat(trap.IsReady).IsFalse();
        AssertThat(trap.Radius).IsEqualApprox(1.2f, 0.001f);

        _match.RunTicks(2 * TickRate.TicksPerSecond);
        AssertThat(trap.IsReady).IsTrue();
        AssertThat(trap.GetNode<Node3D>("Disc/Glow").Visible).IsTrue();
    }

    [TestCase]
    public void HisHitsCountUpAndRetrainingNearHimShowsTheLowerPrice()
    {
        AssertThat(ButtonOf(AbilitySlot.CombatPassive).BonusText).IsEqual("");
        Unit enemy = _match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, _spot + new Vector3(1.2f, 0f, 0f));
        _input.IssueAttackOrderForLocalPlayer([_skitch], enemy);
        for (int tick = 0; tick < 60 && ButtonOf(AbilitySlot.CombatPassive).BonusText.Length == 0; tick++)
        {
            _match.RunTicks(1);
            Refresh();
        }

        AssertThat(ButtonOf(AbilitySlot.CombatPassive).BonusText).IsEqual($"+{ShippedAbilities.Effect<GrowingHits>(HeroIds.Skitch).BonusPerHit}");

        _match.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 500, ore: 500));
        Building cave = UiTestHelper.PlacePlayerBuilding(_match, Kobolds.DrillCave);
        MatchStaging.FinishConstruction(cave);
        _input.Selection.SelectSingleUnit(_match.GetUnits(SideId.Cyan).First(unit => unit.Type == Kobolds.Worker));
        GoodAmounts full = cave.Definition!.ToRecord().Retrains.Single(change => change.To == Kobolds.Spearling).Cost;
        float discount = ShippedAbilities.Effect<CheaperRetraining>(HeroIds.Skitch).Discount;
        AssertThat(PriceBeside(cave.GlobalPosition + new Vector3(0f, 0f, 60f))).IsEqual(full[ShippedGoods.Wood]);
        AssertThat(PriceBeside(cave.GlobalPosition + new Vector3(4f, 0f, 0f))).IsEqual(CheaperRetraining.CostOf(full, discount)[ShippedGoods.Wood]);
        AssertThat(_panel.RetrainTooltip(Kobolds.Spearling)!.Body).Contains($"{discount * 100f:0}% less");

        int PriceBeside(Vector3 at)
        {
            _match.Simulation!.GetUnit(_skitch.Id).Position = at.ToNumerics();
            _match.RunTicks(1);
            Refresh();
            return _panel.RetrainTooltip(Kobolds.Spearling)!.Cost!.Value[ShippedGoods.Wood];
        }
    }

    private void SetWood(int amount)
    {
        MatchStaging.SetGoods(_match, SideId.Cyan, ShippedGoods.Of(wood: amount));
        _match.RunTicks(1);
        Refresh();
    }

    private AbilityButton ButtonOf(AbilitySlot slot) => _panel.AbilityButtons.Single(button => button.Slot == slot);

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

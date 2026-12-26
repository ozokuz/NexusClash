using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.SelectionPanel;

/// <summary>In Long Combined the panel says for how long fighters are supplied, sends melee fighters to fill their Packs and sets a Depot to Front.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SupplyHudTests
{
    private Node3D? _host;
    private MatchController _match = null!;
    private HumanPlayerInput _input = null!;
    private SelectionPanelView _panel = null!;

    [BeforeTest]
    public void SetUp()
    {
        SupplyStaging.ChooseMatch();
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out _host);
        (_match, _input, _panel) = (nav.MatchController, nav.PlayerInput, nav.Hud!.SelectionView);
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void AGroupShowsWhatItsWorstSuppliedFighterHasLeftAndHowManyAreOut()
    {
        Unit[] guards = [Guard(6f), Guard(8f), Guard(10f)];
        _match.Simulation!.SetFed(guards[0].Id, 500f);
        _match.Simulation.SetFed(guards[1].Id, 190f);
        _match.Simulation.SetFed(guards[2].Id, 0f);
        _match.RunTicks(1);

        _input.Selection.ReplaceWithUnits([.. guards]);
        Refresh();
        AssertThat(_panel.DetailsLabel.Text).Contains("Supply for 3 min  •  1 hungry");
    }

    [TestCase]
    public void AMeleeFighterHasAutoRearmForItsPack()
    {
        Unit guard = Guard(6f);
        _match.RunTicks(1);
        _input.Selection.SelectSingleUnit(guard);
        Refresh();
        AssertThat(_panel.AutoRearmButton.Visible).IsTrue();

        bool before = guard.ShownDetail!.AutoRearm;
        AssertThat(_input.ToggleAutoRearmOnSelection()).IsTrue();
        _match.RunTicks(1);
        AssertThat(guard.ShownDetail!.AutoRearm).IsEqual(!before);
    }

    [TestCase]
    public void ADepotIsSetToFrontAndBackAndAnHqIsNot()
    {
        EntityId id = MatchStaging.AddFinished(_match, SideId.Cyan, new DefinitionId("depot"), Beside(9f));
        Building depot = _match.GetBuildings(SideId.Cyan).First(building => building.Id == id);
        foreach (bool expected in new[] { true, false })
        {
            Select(depot);
            _panel.HaulingBar.FrontButton.InvokeClick();
            _match.RunTicks(1);
            AssertThat(depot.ShownDetail!.IsFront).IsEqual(expected);
        }

        Select(_match.PlayerHq!);
        AssertThat(_panel.HaulingBar.FrontButton.Visible).IsFalse();
    }

    /// <summary>The numbers in texts are worked out beside the ones the match plays with, so both must say the same.</summary>
    [TestCase]
    public void TextsNameTheDamageAndHpTheMatchPlaysWith()
    {
        PaceDefinition pace = _match.Config.Pace!;
        MatchDefinitions authored = _match.Config.BuildDefinitions();
        MatchDefinitions played = authored.PlayedIn(authored.ModeOrDefault(_match.Config.Mode));
        string[] scaled = ["Damage", "PulseDamage", "WeakestDamage", "DamagePerMetre", "DamagePerSecond", "BonusPerHit", "MaxBonus", "HpPerLevel"];
        int compared = 0;
        foreach (UnitDefinition hero in _match.Config.Units.All.Where(unit => unit.Abilities.Length > 0))
        {
            for (int i = 0; i < hero.Abilities.Length; i++)
            {
                AbilityEffect effect = played.GetUnit(hero.DefinitionId).Hero!.Abilities[i].Effect;
                foreach (string name in scaled.Where(name => hero.Abilities[i].Description.Contains($"{{Effect.{name}}}")))
                {
                    if (effect.GetType().GetProperty(name)?.GetValue(effect) is not { } number)
                    {
                        continue;
                    }

                    AssertThat(pace.AsPlayed(name, hero.Abilities[i].Effect!.Get(name).AsDouble())).IsEqualApprox(System.Convert.ToDouble(number), 0.001);
                    compared++;
                }
            }
        }

        AssertThat(compared).IsGreater(8);
        foreach (UnitDefinition unit in _match.Config.Units.All.Where(unit => unit.HasWeapon))
        {
            AssertThat((int)pace.AsPlayed(nameof(UnitDefinition.WeaponDamage), unit.WeaponDamage)).IsEqual(played.GetUnit(unit.DefinitionId).Weapon!.Damage);
        }
    }

    private Unit Guard(float distance)
    {
        EntityId id = MatchStaging.SpawnUnit(_match, SideId.Cyan, new DefinitionId("guard"), Beside(distance));
        return _match.TryGetUnit(id, out Unit? unit) ? unit : throw new System.InvalidOperationException("The guard isn't there.");
    }

    private Vector3 Beside(float distance)
    {
        Vector3 hq = _match.PlayerHq!.GlobalPosition;
        return _match.OnGround(hq + new Vector3(hq.X < 0f ? distance : -distance, 0f, 0f));
    }

    private void Select(Building building)
    {
        _input.Selection.SelectSingleBuilding(building);
        Refresh();
    }

    private void Refresh() => _panel.Refresh(_input.Selection, _match.GetSide(SideId.Cyan), _match);
}

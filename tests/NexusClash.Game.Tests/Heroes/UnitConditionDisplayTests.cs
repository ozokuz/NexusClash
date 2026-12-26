using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Heroes.Effects;
using NexusClash.Heroes.Visuals;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Heroes;

/// <summary>What a player sees of a Unit's conditions, on the Unit and in the selection panel, and how their Resources convert.</summary>
[TestSuite]
public sealed class UnitConditionDisplayTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void EveryUnitShowsAnIconForEachThingDoneToIt()
    {
        foreach (UnitDefinition definition in UnitCatalog.Default.All)
        {
            Unit unit = definition.Scene!.Instantiate<Unit>();
            try
            {
                UnitConditionIcons icons = unit.GetNode<UnitConditionIcons>("Visuals/HealthBarAnchor/ConditionIcons");
                AssertThat(Shown(icons)).IsEqual("");

                unit.ShowView(View(UnitConditionFlags.Stunned | UnitConditionFlags.Silenced | UnitConditionFlags.MovesSlower));
                AssertThat(Shown(icons)).IsEqual("Stunned Silenced Slowed");
                unit.ShowView(View(UnitConditionFlags.DealsMoreDamage | UnitConditionFlags.MovesFaster | UnitConditionFlags.Armoured));
                AssertThat(Shown(icons)).IsEqual("Strengthened Armoured");
                unit.ShowView(View(UnitConditionFlags.Marked));
                AssertThat(Shown(icons)).IsEqual("Weakened");
                unit.ShowView(View(UnitConditionFlags.Challenged | UnitConditionFlags.Undying | UnitConditionFlags.Drumming));
                AssertThat(Shown(icons)).IsEqual("Challenged Undying Drumming");
                unit.ShowView(View(UnitConditionFlags.None));
                AssertThat(Shown(icons)).IsEqual("");
            }
            finally
            {
                unit.Free();
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AUnitThatComesIntoSightShowsOnlyTheIconsItHas()
    {
        Unit unit = UnitCatalog.Default.All[0].Scene!.Instantiate<Unit>();
        try
        {
            UnitConditionIcons icons = unit.GetNode<UnitConditionIcons>("Visuals/HealthBarAnchor/ConditionIcons");
            unit.ShowView(View(UnitConditionFlags.None));
            unit.SetVisibleToPlayer(true);
            unit.ShowView(View(UnitConditionFlags.None));
            AssertThat(Shown(icons)).IsEqual("");

            unit.ShowView(View(UnitConditionFlags.Stunned));
            unit.SetVisibleToPlayer(false);
            AssertThat(Shown(icons)).IsEqual("");
            unit.SetVisibleToPlayer(true);
            unit.ShowView(View(UnitConditionFlags.Stunned));
            AssertThat(Shown(icons)).IsEqual("Stunned");
        }
        finally
        {
            unit.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void IconsStandSideBySideRoundTheMiddle()
    {
        UnitConditionIcons icons = ResourceLoader.Load<PackedScene>("res://Game/Heroes/Visuals/unit_condition_icons.tscn").Instantiate<UnitConditionIcons>();
        try
        {
            icons.Show(UnitConditionFlags.Stunned | UnitConditionFlags.Silenced | UnitConditionFlags.Armoured, hasSeized: false);
            float[] at = [.. icons.GetChildren().OfType<Sprite3D>().Where(icon => icon.Visible).Select(icon => icon.Offset.X)];
            AssertThat(at.Length).IsEqual(3);
            AssertThat(at.Sum()).IsEqual(0f);
            foreach (Sprite3D icon in icons.GetChildren().OfType<Sprite3D>().Where(icon => icon.Visible))
            {
                AssertThat(at.Count(x => Mathf.Abs(x - icon.Offset.X) < icon.Texture.GetWidth())).IsEqual(1);
            }
        }
        finally
        {
            icons.Free();
        }
    }

    [TestCase]
    public void ThePanelNamesWhatIsDoneToAUnit()
    {
        AssertThat(StatusText.Conditions(View(UnitConditionFlags.None), "Guard")).IsEqual("");
        AssertThat(StatusText.Conditions(View(UnitConditionFlags.MovesFaster | UnitConditionFlags.AttacksFaster), "Guard")).IsEqual("Moves and attacks faster");
        AssertThat(StatusText.Conditions(View(UnitConditionFlags.Stunned | UnitConditionFlags.MovesSlower | UnitConditionFlags.Armoured) with { Armour = 60 }, "Guard"))
            .IsEqual("Stunned  •  Armour 60  •  Moves slower");
        AssertThat(StatusText.Conditions(View(UnitConditionFlags.Mustered), "Guard")).IsEqual("Guard for a while");
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheSharedEffectsConvertToTheirRecords()
    {
        AffectUnitsDefinition affect = new()
        {
            Affected = AffectedUnits.Enemies,
            Radius = 4f,
            Units = ["guard"],
            Conditions =
            [
                new UnitConditionDefinition { Kind = UnitConditionKind.Stunned, Seconds = 1.5f },
                new UnitConditionDefinition { Kind = UnitConditionKind.Armour, Strength = 80f },
            ],
            PushMetres = 3f,
            PushSpeed = 12f,
        };

        AssertThat(affect.Reach).IsEqual(4f);
        AssertThat(affect.ToRecord()).IsEqual(new AffectUnits(
            AffectedUnits.Enemies, 4f, [new DefinitionId("guard")],
            [new UnitCondition(UnitConditionKind.Stunned, 1.5f), new UnitCondition(UnitConditionKind.Armour, UnitCondition.Forever, 80f)], 3f, 12f));
        AssertThat(new LeapToPointDefinition { Speed = 9f, OverCliffs = true }.ToRecord()).IsEqual(new LeapToPoint(9f, OverBuildings: false, OverCliffs: true));
    }

    private static string Shown(UnitConditionIcons icons) =>
        string.Join(' ', icons.GetChildren().OfType<Sprite3D>().Where(icon => icon.Visible).Select(icon => icon.Name));

    private static UnitView View(UnitConditionFlags conditions) =>
        new(new EntityId(1), SideId.Cyan, new DefinitionId("worker"), default, 0f, 80, 80, false, null, conditions);
}

using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.World;

/// <summary>The icon above a building that stands still because nobody crews it, authored in no_crew_icon.tscn. Only viewers who see the crew see it.</summary>
public sealed partial class NoCrewIcon : Node3D
{
    [Export] private Sprite3D _figure = null!;
    [Export] private Label3D _missing = null!;

    public override void _Ready() => _missing.Modulate = UiTheme.Attention;

    /// <summary>
    /// Shows the icon while <paramref name="view"/> is a finished building that needs a crew and has none: the Unit
    /// that can crew it by <paramref name="definition"/> and that its Side opens with, or else the first.
    /// </summary>
    public void ShowFor(BuildingView view, BuildingDefinition? definition, IEnumerable<OpeningUnits> opening)
    {
        Visible = view is
        {
            IsRemembered: false, IsUnderConstruction: not true, IsDeconstructing: not true, Detail.Interior.CrewSpeed: 0f,
        };
        if (Visible && definition?.AllCrewMembers is { Length: > 0 } crew
            && (crew.FirstOrDefault(member => opening.Any(unit => unit.Unit == new DefinitionId(member.Unit))) ?? crew[0]) is CrewMemberDefinition member
            && UnitCatalog.Default.Find(new DefinitionId(member.Unit))?.Icon is Texture2D icon)
        {
            _figure.Texture = icon;
        }
    }
}

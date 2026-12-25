using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.World;

/// <summary>The icon above a building that stands still because nobody crews it, authored in no_crew_icon.tscn. Only viewers who see the crew see it.</summary>
public sealed partial class NoCrewIcon : Node3D
{
    [Export] private Sprite3D _figure = null!;

    /// <summary>
    /// Shows the icon while <paramref name="view"/> is a finished building that needs a crew and has none: the first
    /// Unit that can crew it by <paramref name="definition"/>.
    /// </summary>
    public void ShowFor(BuildingView view, BuildingDefinition? definition)
    {
        Visible = view is
        {
            IsRemembered: false, IsUnderConstruction: not true, IsDeconstructing: not true, Detail.Interior.CrewSpeed: 0f,
        };
        if (Visible && definition?.CrewMembers.FirstOrDefault() is CrewMemberDefinition member
            && UnitCatalog.Default.Find(new DefinitionId(member.Unit))?.Icon is Texture2D icon)
        {
            _figure.Texture = icon;
        }
    }
}

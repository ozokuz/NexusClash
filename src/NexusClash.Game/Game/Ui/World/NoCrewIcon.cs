using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.World;

/// <summary>The icon above a building that stands still because nobody crews it, authored in no_crew_icon.tscn. Only viewers who see the crew see it.</summary>
public sealed partial class NoCrewIcon : Node3D
{
    /// <summary>Shows the icon while <paramref name="view"/> is a finished building that needs a crew and has none.</summary>
    public void ShowFor(BuildingView view) => Visible = view is
    {
        IsRemembered: false, IsUnderConstruction: not true, IsDeconstructing: not true, Detail.Interior.CrewSpeed: 0f,
    };
}

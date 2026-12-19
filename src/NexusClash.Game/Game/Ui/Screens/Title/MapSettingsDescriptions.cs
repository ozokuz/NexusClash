using NexusClash.Simulation.MapGeneration;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>Tooltips for the Map settings in Match setup, saying what each one does to the Map.</summary>
public static class MapSettingsDescriptions
{
    public static TooltipContent Shape(MapShape shape) => shape switch
    {
        MapShape.Square => Tooltip("Square", "A square Map, Width on each side. Depth is not used."),
        MapShape.Rectangle => Tooltip("Rectangle", "A Width × Depth rectangle."),
        MapShape.Round => Tooltip("Round", "A circle, or an ellipse when Width and Depth differ."),
        MapShape.Hourglass => Tooltip("Hourglass", "Two wide ends joined by a narrow waist across the longer side."),
        _ => Tooltip("Irregular", "A blob with a wobbly edge inside Width × Depth, different for every Map seed.")
    };

    public static TooltipContent ElevationLevels(int levels) => levels == 0
        ? Tooltip("Flat", "The whole Map is one level: no Cliffs and no Ramps.")
        : Tooltip(
            levels == 1 ? "1 level" : $"{levels} levels",
            $"Up to {levels} Elevation level{(levels == 1 ? string.Empty : "s")} above the ground, separated by Cliffs and joined by Ramps.");

    public static TooltipContent CrystalHighGround(int index) => index == 1
        ? Tooltip("High ground", "Crystal Clusters prefer High ground. Has no effect on a Flat Map.")
        : Tooltip("Anywhere", "Crystal Clusters may sit on any level.");

    public static TooltipContent Width => Tooltip("Width", "How wide the Map is, in metres.");
    public static TooltipContent Depth => Tooltip("Depth", "How deep the Map is, in metres. A Square Map uses its Width instead.");
    public static TooltipContent ElevationCoverage => Tooltip("Raised ground", "Roughly how much of the Map is raised above the ground level. Needs at least 1 Elevation level.");
    public static TooltipContent ObstacleDensity => Tooltip("Obstacle density", "From an open field (0%) to a cluttered Map (100%).");
    public static TooltipContent ObstacleBias => Tooltip("Obstacle bias", "From Obstacles spread across the Map (0%) to Obstacles gathered into chokepoints between the HQs (100%).");
    public static TooltipContent WoodClusters => Tooltip("Wood Clusters", "Wood Clusters on the whole Map, including each side's Starter Clusters.");
    public static TooltipContent OreClusters => Tooltip("Ore Clusters", "Ore Clusters on the whole Map, including each side's Starter Clusters.");
    public static TooltipContent CrystalClusters => Tooltip("Crystal Clusters", "Crystal Clusters on the whole Map.");
    public static TooltipContent StarterClusters => Tooltip("Starter Clusters", "Wood and Ore Clusters each side is guaranteed within easy reach of its HQ.");
    public static TooltipContent ClusterSpread => Tooltip("Cluster spread", "Where the other Clusters gather: toward the HQs (0%) or the contested middle (100%).");

    private static TooltipContent Tooltip(string title, string body) => new() { Title = title, Body = body };
}

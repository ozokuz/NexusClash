using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Ui.Kit;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Screens.Title;

/// <summary>Tooltips for the Map settings in Match setup, saying what each one does to the Map.</summary>
public static class MapSettingsDescriptions
{
    /// <summary>How far a fill may fall short before Match setup says so, in percent of the Map.</summary>
    private const int ShortfallWorthSaying = 2;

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

    /// <summary>Where the Clusters of <paramref name="names"/> ("Crystal") may sit: 0 for anywhere, 1 for High ground.</summary>
    public static TooltipContent HighGround(int index, string names) => index == 1
        ? Tooltip("High ground", $"{names} Clusters prefer High ground. Has no effect on a Flat Map.")
        : Tooltip("Anywhere", $"{names} Clusters may sit on any level.");

    /// <summary>What <paramref name="fill"/> is like at one density.</summary>
    public static TooltipContent Fill(FillDefinition fill, FillDensity density)
    {
        FillAmountRecord amount = fill.ToRecord().At(density);
        string gives = amount.Amount > 0 ? $" Each piece gives {amount.Amount} {GoodCatalog.GetDisplayName(new DefinitionId(fill.Good))} at Standard yield." : string.Empty;
        return Tooltip(density.ToString(), $"{fill.DisplayName} cover about {amount.SharePercent}% of the Map, or as much as there is room for. Nobody gets through the thick parts until somebody clears a way.{gives}");
    }

    /// <summary>Says how much of the Map <paramref name="fill"/> covers when the chosen density doesn't fit; empty when it does.</summary>
    public static string FillShortfall(FillDefinition fill, GeneratedFill made)
    {
        int covered = (made.CoveredPerMille + 5) / 10;
        return made.WantedPercent - covered > ShortfallWorthSaying
            ? $"{fill.DisplayName} cover {covered}% of this Map instead of {made.WantedPercent}%: the HQs, the Clusters and the ways between them need the rest."
            : string.Empty;
    }

    public static TooltipContent Width => Tooltip("Width", "How wide the Map is for two Sides, in metres. In Short Economy and Long Combined every further Side adds ground, so the Map gets larger than this.");
    public static TooltipContent Depth => Tooltip("Depth", "How deep the Map is, in metres. A Square Map uses its Width instead.");
    public static TooltipContent ElevationCoverage => Tooltip("Raised ground", "Roughly how much of the Map is raised above the ground level. Needs at least 1 Elevation level.");
    public static TooltipContent ObstacleDensity => Tooltip("Obstacle density", "From an open field (0%) to a cluttered Map (100%).");
    public static TooltipContent ObstacleBias => Tooltip("Obstacle bias", "From Obstacles spread across the Map (0%) to Obstacles gathered into chokepoints between the HQs (100%).");
    public static TooltipContent Clusters(string name, bool formsStarterClusters) => Tooltip(
        $"{name} Clusters",
        $"{name} Clusters on the whole Map{(formsStarterClusters ? ", including each side's Starter Clusters" : string.Empty)}.");

    /// <summary>What Starter Clusters guarantee of <paramref name="names"/> ("Wood and Ore").</summary>
    public static TooltipContent StarterClusters(string names) =>
        Tooltip("Starter Clusters", $"{names} Clusters each side is guaranteed within easy reach of its HQ.");

    public static TooltipContent ClusterSpread => Tooltip("Cluster spread", "Where the other Clusters gather: toward the HQs (0%) or the contested middle (100%).");

    private static TooltipContent Tooltip(string title, string body) => new() { Title = title, Body = body };
}

namespace NexusClash.Simulation.MapGeneration;

/// <summary>The outline of a generated Map. Everything outside the outline can't be walked on.</summary>
public enum MapShape
{
    /// <summary>A square Width on each side; Depth is ignored.</summary>
    Square = 0,

    /// <summary>A Width × Depth rectangle.</summary>
    Rectangle = 1,

    /// <summary>A circle, or an ellipse when Width and Depth differ.</summary>
    Round = 2,

    /// <summary>Two wide ends joined by a narrow waist across the longer side.</summary>
    Hourglass = 3,

    /// <summary>A seeded blob with a wobbly edge, inside Width × Depth.</summary>
    Irregular = 4
}

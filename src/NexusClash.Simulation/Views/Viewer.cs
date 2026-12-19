namespace NexusClash.Simulation.Views;

/// <summary>
/// Who a <see cref="MatchView"/> is drawn for: a Side, who sees what its Team sees and its own
/// Side's details, or a spectator, who sees everything.
/// </summary>
public sealed record Viewer
{
    private Viewer(SideId? side)
    {
        Side = side;
    }

    /// <summary>Sees everything: every entity with its details, and no fog.</summary>
    public static Viewer Spectator { get; } = new((SideId?)null);

    /// <summary>The Side whose Team's sight this viewer has; null for <see cref="Spectator"/>.</summary>
    public SideId? Side { get; }

    public bool IsSpectator => Side == null;

    /// <summary>A viewer seeing what <paramref name="side"/>'s Team sees.</summary>
    public static Viewer Of(SideId side) => new(side);
}

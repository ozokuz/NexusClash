namespace NexusClash.Simulation.Definitions;

/// <summary>Buildings of other Sides count as good neighbours for the Side's own, and their chimneys don't slow those. Its own chimneys still do.</summary>
public sealed record WelcomeRivalNeighbours : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsAutomaticFactory == true;
}

/// <summary>Whoever takes a Share the Side holds, its own or another's, pays <paramref name="PerMille"/> thousandths of what a held one costs.</summary>
public sealed record RaiseHeldSharePrice(int PerMille) : CardEffect
{
    public override bool ShowsAt(BuildingRecord building, MatchDefinitions definitions) => building?.IsHq == true;
}

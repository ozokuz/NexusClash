namespace NexusClash.Simulation.Definitions;

/// <summary>
/// One number from 0 to 100 that all Sides share (ADR 0059), such as the patience of an animal they live on. Taking Goods out of the land lowers it and care raises it, and a list shows what each Side did. The lower it is, the
/// longer a Storm lasts. At 0 the worst comes at once, no matter who was to blame, and the number starts again at <see cref="AfterShake"/>. With more Sides each counts for less, so that all of them together count as much as two.
/// </summary>
public sealed record PatienceRecord
{
    /// <summary>What it is when the match begins, and once the worst has come.</summary>
    public int Start { get; init; } = 100;
    public int AfterShake { get; init; }

    /// <summary>What taking Goods out of a Deposit or a fill costs.</summary>
    public ValueList<PatienceTaking> Takes { get; init; } = [];

    /// <summary>What a Side can give it.</summary>
    public ValueList<PatienceCare> Cares { get; init; } = [];

    /// <summary>What planting something that grows gives back, in points.</summary>
    public int PlantPoints { get; init; }

    /// <summary>At which numbers everybody is told that it has sunk so low, from high to low.</summary>
    public ValueList<int> Marks { get; init; } = [];

    /// <summary>How much longer a Storm lasts at 0, in percent of its usual time; in between as much less as there is patience left.</summary>
    public int LongerPercent { get; init; }

    /// <summary>At 0, how long everybody has to get inside before the Storm that comes then.</summary>
    public int ShakeSeconds { get; init; }

    /// <summary>At 0 in a mode without Storms, for how long it closes buildings (<see cref="CloseClaims"/>).</summary>
    public int ClosedSeconds { get; init; }

    /// <summary>How many Sides count as much as the numbers say.</summary>
    public const int FullSides = 2;

    /// <summary>What <paramref name="points"/> count for in a match of so many Sides.</summary>
    public static float ShareOf(int points, int sides) => points * (float)FullSides / sides;
}

/// <summary>Taking <paramref name="Good"/> costs <paramref name="PerHundred"/> points for a hundred of it.</summary>
public readonly record struct PatienceTaking(DefinitionId Good, int PerHundred);

/// <summary>Giving <paramref name="Amount"/> of <paramref name="Good"/> gains <paramref name="Points"/>.</summary>
public readonly record struct PatienceCare(DefinitionId Good, int Amount, int Points);

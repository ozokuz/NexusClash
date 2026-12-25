namespace NexusClash.Simulation.Definitions;

/// <summary>A Scheme: a card sold at the Back Market.</summary>
public sealed record SchemeRecord
{
    public required CardRecord Card { get; init; }

    public DefinitionId Id => Card.Id;

    /// <summary>What it costs a Side in the middle.</summary>
    public int Credits { get; init; }

    /// <summary>What the owner of the building pays to end it at once; 0 when that can't be done.</summary>
    public int BuyOffCredits { get; init; }
}

/// <summary>The Back Market of an economy and the rules every Scheme goes by.</summary>
public sealed record SchemesRecord
{
    /// <summary>Every Scheme the stall may offer.</summary>
    public ValueList<SchemeRecord> Catalogue { get; init; } = [];

    /// <summary>How many the stall shows at a time.</summary>
    public int Offers { get; init; }

    /// <summary>How many a Side can hold.</summary>
    public int MostHeld { get; init; }

    /// <summary>How long the place of one that was sold stays empty, in seconds.</summary>
    public int RefillSeconds { get; init; }

    /// <summary>What the Side with the highest Worth pays, in thousandths of the price.</summary>
    public int RichestPerMille { get; init; }

    /// <summary>What the Side with the lowest Worth pays, in thousandths of the price.</summary>
    public int PoorestPerMille { get; init; }

    /// <summary>How long a building that was hit can't be hit again, in seconds from when the Scheme begins to work.</summary>
    public int BuildingRestSeconds { get; init; }

    /// <summary>How long a Side can't get the same Scheme again, counted alike.</summary>
    public int SameSchemeRestSeconds { get; init; }

    /// <summary>The Scheme <paramref name="id"/>; null when the stall never has it.</summary>
    public SchemeRecord? Find(DefinitionId id)
    {
        foreach (SchemeRecord scheme in Catalogue)
        {
            if (scheme.Id == id)
            {
                return scheme;
            }
        }

        return null;
    }
}

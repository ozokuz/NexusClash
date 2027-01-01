namespace NexusClash.Simulation.Definitions;

/// <summary>What the Auction House sells at a time. Resources hold the numbers: append only.</summary>
public enum LotKind
{
    /// <summary>A Patent nobody has, drawn when it is announced.</summary>
    Patent = 0,

    /// <summary>One Claim more.</summary>
    Claim = 1,

    /// <summary>A Deposit that is announced and not there yet (<see cref="BringDeposits"/>). Only a shock puts it up.</summary>
    ComingDeposit = 2,
}

/// <summary>Something the Auction House sells <paramref name="AtSeconds"/> into the match, or as soon after as the lot before it is done.</summary>
public sealed record LotRecord(int AtSeconds, LotKind Kind);

/// <summary>The Auction House of an economy, the Patents it may sell and the rules for them. A Patent is a card on a Side that works until somebody ends it.</summary>
public sealed record PatentsRecord
{
    /// <summary>Every Patent it may sell. A match never draws one that is of no use to anybody in it.</summary>
    public ValueList<CardRecord> Catalogue { get; init; } = [];

    /// <summary>What it sells, in the order of their times. Everybody sees the lots of the next time from when those of the last one begin.</summary>
    public ValueList<LotRecord> Lots { get; init; } = [];

    /// <summary>How long an auction is open at least, in seconds.</summary>
    public int OpenSeconds { get; init; }

    /// <summary>How long the others have for the next bid after each one, in seconds.</summary>
    public int BidSeconds { get; init; }

    /// <summary>The first bid, and how much more each next one is, in Credits.</summary>
    public int BidStep { get; init; }

    /// <summary>The part of the winning bid that the rivals of the winner share evenly, in thousandths. The rest leaves the match.</summary>
    public int LosersPerMille { get; init; }

    /// <summary>What a licence costs is due each time after this many seconds, the first time when it is taken.</summary>
    public int LicenceSeconds { get; init; }

    /// <summary>
    /// The most Credits a licence may cost each time. Without a limit two Sides that hold each other's Shares could make Credits: they would pay each other back and forth and
    /// sell the Shares of whichever looks rich.
    /// </summary>
    public int MostLicenceCredits { get; init; }

    /// <summary>The Patent <paramref name="id"/>; null when there is none.</summary>
    public CardRecord? Find(DefinitionId id)
    {
        foreach (CardRecord patent in Catalogue)
        {
            if (patent.Id == id)
            {
                return patent;
            }
        }

        return null;
    }
}

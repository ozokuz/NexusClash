namespace NexusClash.Simulation.Definitions;

/// <summary>What one kind of Bot dares and cares for in a Match mode that is won on the Market. It knows and may do no more than any other.</summary>
public sealed record BotCharacterRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The share of its Debt limit it borrows for its base early in the match, in thousandths.</summary>
    public int EarlyDebtPerMille { get; init; }

    /// <summary>Until when that is, in seconds of match time.</summary>
    public int EarlyUntilSeconds { get; init; }

    /// <summary>The share of its Debt limit it borrows for its base from then on, in thousandths.</summary>
    public int LateDebtPerMille { get; init; }

    /// <summary>The share of its Debt limit it borrows to buy somebody out or to stay its own, in thousandths.</summary>
    public int FightDebtPerMille { get; init; }

    /// <summary>The longest something for its base may take to pay for itself, in seconds.</summary>
    public int PaybackSeconds { get; init; }

    /// <summary>The least it sells a Good for while it has room to wait, in thousandths of the normal price.</summary>
    public int PatiencePerMille { get; init; }

    /// <summary>From when on it buys rivals out, in seconds of match time.</summary>
    public int AttackFromSeconds { get; init; }

    /// <summary>What it wants to have before it goes for six Shares, in thousandths of what they cost.</summary>
    public int AttackPursePerMille { get; init; }

    /// <summary>How many Shares of each rival it wants to hold for their dividend.</summary>
    public int RivalShares { get; init; }

    /// <summary>By when it wants to have them, in seconds of match time; it buys them one after another until then.</summary>
    public int RivalSharesBySeconds { get; init; }

    /// <summary>How many of its own Shares it wants to hold once it has nothing better to do with its Credits.</summary>
    public int OwnShares { get; init; }

    /// <summary>The most of its purse it spends to stop a rival from buying another, in thousandths.</summary>
    public int RescuePerMille { get; init; }

    /// <summary>How often it stops others from buying the same Side before it lets them.</summary>
    public int MostRescues { get; init; }

    /// <summary>The least a contract has to bring over what it takes, in thousandths of what it pays.</summary>
    public int ContractGainPerMille { get; init; }

    /// <summary>The share of what its factories could make by then that it counts on when it signs a contract, in thousandths.</summary>
    public int ContractHopePerMille { get; init; }

    /// <summary>True when it signs the contract that pays most of those it dares, not the one that brings most.</summary>
    public bool SignsLargest { get; init; }

    /// <summary>The most Workers it sends to a Trader.</summary>
    public int MostRunners { get; init; }

    /// <summary>The most Credits it has in Goods it bought on a rumour; 0 when it doesn't listen to them.</summary>
    public int RumourCredits { get; init; }

    /// <summary>For how long it holds on to such Goods, in seconds.</summary>
    public int RumourSeconds { get; init; }

    /// <summary>How many of a thousand Tells it finds.</summary>
    public int TellPerMille { get; init; }

    /// <summary>How many Schemes it wants to hold; 0 when it buys none.</summary>
    public int MostSchemes { get; init; }

    /// <summary>From when on it buys them, in seconds of match time.</summary>
    public int SchemesFromSeconds { get; init; }

    /// <summary>How long it waits from one Scheme it plays to the next, in seconds, give or take a third.</summary>
    public int SchemePauseSeconds { get; init; }

    /// <summary>How highly it thinks of what a Scheme does, in thousandths of what that is worth.</summary>
    public int SchemeNervePerMille { get; init; }

    /// <summary>The most of what it lets itself spend that it pays for one Scheme, in thousandths.</summary>
    public int SchemePursePerMille { get; init; }

    /// <summary>How far it bids for a lot, in thousandths of what that is worth to it.</summary>
    public int BidPerMille { get; init; }

    /// <summary>The most Credits it puts into Goods that a shock will make dearer, or that a rumour makes cheap; 0 when it leaves that alone.</summary>
    public int ShockCredits { get; init; }
}

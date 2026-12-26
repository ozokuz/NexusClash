using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored character of a Bot in a Match mode that is won on the Market: how players see it and what it dares. <see cref="BotCharacterRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BotCharacterDefinition : Resource
{
    /// <summary>The stable id Match settings and Replays name it by.</summary>
    [Export] public string Id { get; set; } = string.Empty;

    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>How it plays, in one sentence.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = string.Empty;

    /// <summary>The share of its Debt limit it borrows for its base early in the match, in thousandths.</summary>
    [Export] public int EarlyDebtPerMille { get; set; }

    /// <summary>Until when that is, in seconds of match time.</summary>
    [Export] public int EarlyUntilSeconds { get; set; }

    /// <summary>The share of its Debt limit it borrows for its base from then on, in thousandths.</summary>
    [Export] public int LateDebtPerMille { get; set; }

    /// <summary>The share of its Debt limit it borrows to buy somebody out or to stay its own, in thousandths.</summary>
    [Export] public int FightDebtPerMille { get; set; }

    /// <summary>The longest something for its base may take to pay for itself, in seconds.</summary>
    [Export] public int PaybackSeconds { get; set; }

    /// <summary>The least it sells a Good for while it has room to wait, in thousandths of the normal price.</summary>
    [Export] public int PatiencePerMille { get; set; }

    /// <summary>From when on it buys rivals out, in seconds of match time.</summary>
    [Export] public int AttackFromSeconds { get; set; }

    /// <summary>What it wants to have before it goes for six Shares, in thousandths of what they cost.</summary>
    [Export] public int AttackPursePerMille { get; set; }

    /// <summary>How many Shares of each rival it wants to hold for their dividend.</summary>
    [Export] public int RivalShares { get; set; }

    /// <summary>By when it wants to have them, in seconds of match time; it buys them one after another until then.</summary>
    [Export] public int RivalSharesBySeconds { get; set; }

    /// <summary>How many of its own Shares it wants to hold once it has nothing better to do with its Credits.</summary>
    [Export] public int OwnShares { get; set; }

    /// <summary>The most of its purse it spends to stop a rival from buying another, in thousandths.</summary>
    [Export] public int RescuePerMille { get; set; }

    /// <summary>How often it stops others from buying the same Side before it lets them.</summary>
    [Export] public int MostRescues { get; set; }

    /// <summary>The least a contract has to bring over what it takes, in thousandths of what it pays.</summary>
    [Export] public int ContractGainPerMille { get; set; }

    /// <summary>The share of what its factories could make by then that it counts on when it signs a contract, in thousandths.</summary>
    [Export] public int ContractHopePerMille { get; set; }

    /// <summary>True when it signs the contract that pays most of those it dares, not the one that brings most.</summary>
    [Export] public bool SignsLargest { get; set; }

    /// <summary>The most Workers it sends to a Trader.</summary>
    [Export] public int MostRunners { get; set; }

    /// <summary>The most Credits it has in Goods it bought on a rumour; 0 when it doesn't listen to them.</summary>
    [Export] public int RumourCredits { get; set; }

    /// <summary>For how long it holds on to such Goods, in seconds.</summary>
    [Export] public int RumourSeconds { get; set; }

    /// <summary>How many of a thousand Tells it finds.</summary>
    [Export] public int TellPerMille { get; set; }

    /// <summary>How many Schemes it wants to hold; 0 when it buys none.</summary>
    [Export] public int MostSchemes { get; set; }

    /// <summary>From when on it buys them, in seconds of match time.</summary>
    [Export] public int SchemesFromSeconds { get; set; }

    /// <summary>How long it waits from one Scheme it plays to the next, in seconds, give or take a third.</summary>
    [Export] public int SchemePauseSeconds { get; set; }

    /// <summary>How highly it thinks of what a Scheme does, in thousandths of what that is worth.</summary>
    [Export] public int SchemeNervePerMille { get; set; }

    /// <summary>The most of what it lets itself spend that it pays for one Scheme, in thousandths.</summary>
    [Export] public int SchemePursePerMille { get; set; }

    /// <summary>How far it bids for a lot, in thousandths of what that is worth to it.</summary>
    [Export] public int BidPerMille { get; set; }

    /// <summary>The most Credits it puts into Goods that a shock will make dearer, or that a rumour makes cheap; 0 when it leaves that alone.</summary>
    [Export] public int ShockCredits { get; set; }

    public BotCharacterRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        EarlyDebtPerMille = EarlyDebtPerMille,
        EarlyUntilSeconds = EarlyUntilSeconds,
        LateDebtPerMille = LateDebtPerMille,
        FightDebtPerMille = FightDebtPerMille,
        PaybackSeconds = PaybackSeconds,
        PatiencePerMille = PatiencePerMille,
        AttackFromSeconds = AttackFromSeconds,
        AttackPursePerMille = AttackPursePerMille,
        RivalShares = RivalShares,
        RivalSharesBySeconds = RivalSharesBySeconds,
        OwnShares = OwnShares,
        RescuePerMille = RescuePerMille,
        MostRescues = MostRescues,
        ContractGainPerMille = ContractGainPerMille,
        ContractHopePerMille = ContractHopePerMille,
        SignsLargest = SignsLargest,
        MostRunners = MostRunners,
        RumourCredits = RumourCredits,
        RumourSeconds = RumourSeconds,
        TellPerMille = TellPerMille,
        MostSchemes = MostSchemes,
        SchemesFromSeconds = SchemesFromSeconds,
        SchemePauseSeconds = SchemePauseSeconds,
        SchemeNervePerMille = SchemeNervePerMille,
        SchemePursePerMille = SchemePursePerMille,
        BidPerMille = BidPerMille,
        ShockCredits = ShockCredits,
    };
}

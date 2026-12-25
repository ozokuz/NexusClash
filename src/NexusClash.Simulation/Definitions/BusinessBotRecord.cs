namespace NexusClash.Simulation.Definitions;

/// <summary>
/// How Bots play a Match mode that is won on the Market. All of them think alike by these numbers; what tells one from another
/// is its <see cref="BotCharacterRecord"/>.
/// </summary>
public sealed record BusinessBotRecord
{
    /// <summary>How long a Bot waits between two decisions, in seconds.</summary>
    public float DecisionSeconds { get; init; }

    /// <summary>How far ahead a Bot looks when it works out what more or less of a Good does to its price, in minutes.</summary>
    public float OutlookMinutes { get; init; }

    /// <summary>For how long the Stockpile holds what the factories use, in seconds.</summary>
    public float InputSeconds { get; init; }

    /// <summary>How many settlements of Upkeep the Stockpile holds.</summary>
    public int UpkeepSettlements { get; init; }

    /// <summary>The most a Bot pays for food it need not have yet, in thousandths of its normal price.</summary>
    public int FoodPricePerMille { get; init; }

    /// <summary>How many Workers gather at one Deposit before they get in each other's way.</summary>
    public int WorkersPerDeposit { get; init; }

    /// <summary>How long a Worker keeps its job at least before a better one calls it away, in seconds.</summary>
    public float SettleInSeconds { get; init; }

    /// <summary>How much more a move of one Worker has to bring, in Credits a minute.</summary>
    public int MoveGain { get; init; }

    /// <summary>How many ideas for growth a Bot works through in one decision.</summary>
    public int IdeasPerDecision { get; init; }

    /// <summary>How many things a Bot builds, enlarges or raises at the same time.</summary>
    public int ProjectsAtOnce { get; init; }

    /// <summary>What pays for itself within this many seconds may be bought on more Debt than a Bot has otherwise.</summary>
    public int QuickPaybackSeconds { get; init; }

    /// <summary>The share of its Debt limit a Bot borrows for such things, in thousandths.</summary>
    public int QuickDebtPerMille { get; init; }

    /// <summary>What a Bot reckons a Hero brings it, in Credits a minute.</summary>
    public int HeroGain { get; init; }

    /// <summary>How many places for a building a Bot tries in one decision.</summary>
    public int PlacesPerDecision { get; init; }

    /// <summary>How far from its HQ a Bot builds and scouts, in metres on foot.</summary>
    public float Reach { get; init; }

    /// <summary>How long a Bot keeps a Worker scouting for Deposits, in seconds of match time.</summary>
    public int ScoutUntilSeconds { get; init; }

    /// <summary>How long before the Closing Bell a Bot turns Shares it has no more use for into Credits, in seconds.</summary>
    public int SellSharesBeforeBellSeconds { get; init; }

    /// <summary>The characters a Bot can have, in the order players see them.</summary>
    public ValueList<BotCharacterRecord> Characters { get; init; } = [];

    /// <summary>The character with <paramref name="id"/>, or the first one when none is named or it isn't there.</summary>
    public BotCharacterRecord? CharacterOrDefault(DefinitionId? id)
    {
        foreach (BotCharacterRecord character in Characters)
        {
            if (character.Id == id)
            {
                return character;
            }
        }

        return Characters.Count > 0 ? Characters[0] : null;
    }
}

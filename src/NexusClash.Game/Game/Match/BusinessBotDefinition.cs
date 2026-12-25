using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored numbers by which Bots play a Match mode that is won on the Market, and their characters. <see cref="BusinessBotRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BusinessBotDefinition : Resource
{
    /// <summary>How long a Bot waits between two decisions, in seconds.</summary>
    [Export] public float DecisionSeconds { get; set; }

    /// <summary>How far ahead a Bot looks when it works out what more or less of a Good does to its price, in minutes.</summary>
    [Export] public float OutlookMinutes { get; set; }

    /// <summary>For how long the Stockpile holds what the factories use, in seconds.</summary>
    [Export] public float InputSeconds { get; set; }

    /// <summary>How many settlements of Upkeep the Stockpile holds.</summary>
    [Export] public int UpkeepSettlements { get; set; }

    /// <summary>The most a Bot pays for food it need not have yet, in thousandths of its normal price.</summary>
    [Export] public int FoodPricePerMille { get; set; }

    /// <summary>How many Workers gather at one Deposit before they get in each other's way.</summary>
    [Export] public int WorkersPerDeposit { get; set; }

    /// <summary>How long a Worker keeps its job at least before a better one calls it away, in seconds.</summary>
    [Export] public float SettleInSeconds { get; set; }

    /// <summary>How much more a move of one Worker has to bring, in Credits a minute.</summary>
    [Export] public int MoveGain { get; set; }

    /// <summary>How many ideas for growth a Bot works through in one decision.</summary>
    [Export] public int IdeasPerDecision { get; set; }

    /// <summary>How many things a Bot builds, enlarges or raises at the same time.</summary>
    [Export] public int ProjectsAtOnce { get; set; }

    /// <summary>What pays for itself within this many seconds may be bought on more Debt than a Bot has otherwise.</summary>
    [Export] public int QuickPaybackSeconds { get; set; }

    /// <summary>The share of its Debt limit a Bot borrows for such things, in thousandths.</summary>
    [Export] public int QuickDebtPerMille { get; set; }

    /// <summary>What a Bot reckons a Hero brings it, in Credits a minute.</summary>
    [Export] public int HeroGain { get; set; }

    /// <summary>How many places for a building a Bot tries in one decision.</summary>
    [Export] public int PlacesPerDecision { get; set; }

    /// <summary>How far from its HQ a Bot builds and scouts, in metres on foot.</summary>
    [Export] public float Reach { get; set; }

    /// <summary>How long a Bot keeps a Worker scouting for Deposits, in seconds of match time.</summary>
    [Export] public int ScoutUntilSeconds { get; set; }

    /// <summary>How long before the Closing Bell a Bot turns Shares it has no more use for into Credits, in seconds.</summary>
    [Export] public int SellSharesBeforeBellSeconds { get; set; }

    /// <summary>The characters a Bot can have, in the order Match setup shows them.</summary>
    [Export] public BotCharacterDefinition[] Characters { get; set; } = [];

    public BusinessBotRecord ToRecord() => new()
    {
        DecisionSeconds = DecisionSeconds,
        OutlookMinutes = OutlookMinutes,
        InputSeconds = InputSeconds,
        UpkeepSettlements = UpkeepSettlements,
        FoodPricePerMille = FoodPricePerMille,
        WorkersPerDeposit = WorkersPerDeposit,
        SettleInSeconds = SettleInSeconds,
        MoveGain = MoveGain,
        IdeasPerDecision = IdeasPerDecision,
        ProjectsAtOnce = ProjectsAtOnce,
        QuickPaybackSeconds = QuickPaybackSeconds,
        QuickDebtPerMille = QuickDebtPerMille,
        HeroGain = HeroGain,
        PlacesPerDecision = PlacesPerDecision,
        Reach = Reach,
        ScoutUntilSeconds = ScoutUntilSeconds,
        SellSharesBeforeBellSeconds = SellSharesBeforeBellSeconds,
        Characters = [.. Characters.Select(character => character.ToRecord())],
    };
}

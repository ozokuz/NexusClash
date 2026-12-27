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

    /// <summary>What a Bot reckons a piece from an empty Shelf costs, in times its price there: nobody can count on getting one.</summary>
    public int ScarcityTimes { get; init; }

    /// <summary>How much of what a Bot thinks of a Shelf is new each time it looks, in thousandths: one large trade shouldn't turn a base around.</summary>
    public int ShelfFreshnessPerMille { get; init; }

    /// <summary>What a piece that no Shelf holds counts for in the cost of a plan, in times its normal price.</summary>
    public int MissingGoodTimes { get; init; }

    /// <summary>How many pieces a Bot sells or buys by hand in one go.</summary>
    public int SaleLot { get; init; }

    /// <summary>The least of an input a Bot keeps for a factory that uses it.</summary>
    public int LeastInput { get; init; }

    /// <summary>How much of what a job brings its inputs may cost, in thousandths.</summary>
    public int InputMarginPerMille { get; init; }

    /// <summary>The most a Bot pays for an input, in times its normal price.</summary>
    public int DearestInputTimes { get; init; }

    /// <summary>A Bot sells a Good at any price while less than one in this many of the pieces it has room for besides what it keeps is free.</summary>
    public int SellOffRoomOneIn { get; init; }

    /// <summary>Down to which share of its Debt limit a Bot that reached it sells everything, in thousandths.</summary>
    public int DebtReliefPerMille { get; init; }

    /// <summary>The most Workers a Bot counts on that have yet to arrive.</summary>
    public int ArrivalsExpected { get; init; }

    /// <summary>How much of what more Workers could bring a Bot counts on, in thousandths: they come slowly.</summary>
    public int NewcomersPerMille { get; init; }

    /// <summary>How many Workers a Bot means to train at a new building that makes them.</summary>
    public int TrainedWorkers { get; init; }

    /// <summary>What a Bot reckons a piece costs on its way from a factory near its HQ, in hundredths of a Credit.</summary>
    public int HomeFreightHundredths { get; init; }

    /// <summary>What a change of recipe has to bring besides what it costs, in Credits.</summary>
    public int SwitchBother { get; init; }

    /// <summary>How long a Bot leaves an idea alone that came to nothing, in seconds.</summary>
    public int ForgetSeconds { get; init; }

    /// <summary>How many buildings a minute a growing Bot reckons to buy Goods for.</summary>
    public float SitesPerMinute { get; init; }

    /// <summary>The share of the time left in which an idea has to pay for itself, in thousandths.</summary>
    public int PaybackOfRestPerMille { get; init; }

    /// <summary>How much better the best idea has to be than one it can pay for now to be worth the wait, in thousandths.</summary>
    public int WorthWaitingPerMille { get; init; }

    /// <summary>How much of what its spare Goods would bring a Bot counts on for a building, in thousandths.</summary>
    public int SpareGoodsForGrowthPerMille { get; init; }

    /// <summary>How many more buildings like the one that waits a Bot reckons a Charter brings, in thousandths.</summary>
    public int CharterFollowersPerMille { get; init; }

    /// <summary>How long a Bot tries to start something before it gives up, in seconds.</summary>
    public int ProjectPatienceSeconds { get; init; }

    /// <summary>How long a Bot leaves a stake standing that it can't pay to build on, in seconds.</summary>
    public int StakePatienceSeconds { get; init; }

    /// <summary>How much further away a Worker counts that has a job when one is sent somewhere, in metres.</summary>
    public int BusyWorkerMeters { get; init; }

    /// <summary>How much further away a Worker counts that carries something, in metres.</summary>
    public int LadenWorkerMeters { get; init; }

    /// <summary>From how many Workers on a Bot spares one to scout.</summary>
    public int ScoutFromWorkers { get; init; }

    /// <summary>How much the way from the HQ counts next to the Scout's own when it picks where to look, in thousandths.</summary>
    public int ScoutHomePerMille { get; init; }

    /// <summary>How far from the HQ a building may stand that a Bot builds beside, in metres.</summary>
    public int SiteMetersFromHq { get; init; }

    /// <summary>How wide a lane a Bot leaves between buildings that don't touch, in metres.</summary>
    public int LaneMeters { get; init; }

    /// <summary>How much further from the HQ a place may be for each neighbour that saves input, in metres.</summary>
    public int GoodNeighbourMeters { get; init; }

    /// <summary>How much further from the HQ a place may be to keep smoke off, in metres.</summary>
    public int SmokeMeters { get; init; }

    /// <summary>How much nearer the HQ a place has to be for each building it touches, in metres.</summary>
    public int CrowdMeters { get; init; }

    /// <summary>For how many Workers at most a Bot judges a place for a Station.</summary>
    public int StationHands { get; init; }

    /// <summary>How long before a contract is due a Bot buys the rest at any price that beats the penalty, in seconds.</summary>
    public int ContractLastSeconds { get; init; }

    /// <summary>How long a Bot waits between two purchases for a contract, in seconds.</summary>
    public int ContractPauseSeconds { get; init; }

    /// <summary>How long before a Trader lands a Bot's Workers mean to be there, in seconds.</summary>
    public int RaceEarlySeconds { get; init; }

    /// <summary>How long before it has to send them a Bot buys what the Trader wants, in seconds.</summary>
    public int RacePurchaseSeconds { get; init; }

    /// <summary>A Bot sends at most one in this many of a base's Workers to a Trader.</summary>
    public int RunnersOneIn { get; init; }

    /// <summary>A Bot reckons to buy at most one in this many of the pieces on a Shelf for a Trader.</summary>
    public int RaceShelfOneIn { get; init; }

    /// <summary>For how many bills a Bot reckons a Worker waits at a Trader.</summary>
    public int RaceWaitBills { get; init; }

    /// <summary>How much of what a Trader pays the Goods for it may cost, in thousandths.</summary>
    public int RaceSpendPerMille { get; init; }

    /// <summary>How many pieces a Bot buys on one piece of news.</summary>
    public int RumourLot { get; init; }

    /// <summary>A Bot buys at most one in this many of the pieces on a Shelf on a piece of news.</summary>
    public int RumourShelfOneIn { get; init; }

    /// <summary>From how many Shares on a rival is taken to want the whole Side.</summary>
    public int ContestedShares { get; init; }

    /// <summary>From how many of its own Shares in one rival Team a Bot buys open ones to keep them.</summary>
    public int WorryingShares { get; init; }

    /// <summary>How long before a Final Call on it runs out a Bot takes the last Share back, in seconds.</summary>
    public int DefenceMarginSeconds { get; init; }

    /// <summary>How long before that a Bot starts to gather Credits for it, in seconds.</summary>
    public int DefenceGatherSeconds { get; init; }

    /// <summary>How much of what its spare Goods would bring a Bot counts on for a buyout, in thousandths.</summary>
    public int SpareGoodsForAttackPerMille { get; init; }

    /// <summary>The most of its purse a Bot spends on one more Share than it needs while the clock runs, in thousandths.</summary>
    public int SmallSharePerMille { get; init; }

    /// <summary>How long before a Final Call on somebody else runs out, the wait for another Share aside, a Bot thinks of stopping it, in seconds.</summary>
    public int RescueLastSeconds { get; init; }

    /// <summary>What a Bot has to have to put into a Share it doesn't need, in thousandths of its price.</summary>
    public int InvestmentReservePerMille { get; init; }

    /// <summary>How often a Bot looks round for cards, Tells, auctions and forecasts, in seconds.</summary>
    public float LookSeconds { get; init; }

    /// <summary>How long a Bot takes at least to find a Tell it finds, in seconds.</summary>
    public int TellLeastSeconds { get; init; }

    /// <summary>How long it takes at most, in seconds. Some Tells are gone by then.</summary>
    public int TellMostSeconds { get; init; }

    /// <summary>For how long at least a Bot believes a price somebody moved, or news that isn't true, in seconds.</summary>
    public int DoubtLeastSeconds { get; init; }

    /// <summary>For how long it believes that at most, in seconds.</summary>
    public int DoubtMostSeconds { get; init; }

    /// <summary>How long a Bot takes at least to answer something done to it, to top a bid or to cover a building, in seconds.</summary>
    public int AnswerLeastSeconds { get; init; }

    /// <summary>How long it takes at most, in seconds. More than an auction leaves for the next bid would lose every lot.</summary>
    public int AnswerMostSeconds { get; init; }

    /// <summary>What a loss of the rival that is worth most counts for to a Bot, in thousandths, while there is more than one rival. That of its only rival, or of the one it is buying out, counts in full.</summary>
    public int LeaderHarmPerMille { get; init; }

    /// <summary>The same for a loss of any other rival.</summary>
    public int OthersHarmPerMille { get; init; }

    /// <summary>How much of what a rival's factory could make a Bot reckons that it makes, in thousandths: nobody sees who works inside.</summary>
    public int RivalPacePerMille { get; init; }

    /// <summary>What a Bot reckons it is worth to read a rival's books, in Credits.</summary>
    public int ReadGain { get; init; }

    /// <summary>What a Bot reckons a gate takes from each building of a rival whose Freight passes it, in Credits.</summary>
    public int TollGain { get; init; }

    /// <summary>What it is worth to a Bot that nobody sees who bought a Share, in thousandths of its price.</summary>
    public int StrawPerMille { get; init; }

    /// <summary>How likely a Bot thinks a Scheme on its best factory is while others hold some, in thousandths.</summary>
    public int GuardPerMille { get; init; }

    /// <summary>For how long a Bot thinks that a Scheme somebody bought is still in a pocket, in seconds.</summary>
    public int SchemeMemorySeconds { get; init; }

    /// <summary>How long a Bot holds a Scheme before it plays it for whatever it is worth, in seconds.</summary>
    public int SchemeHurrySeconds { get; init; }

    /// <summary>How long after one Worker it sends to look at a rival's base a Bot that buys Schemes sends the next, in seconds; 0 when it sends none.</summary>
    public int VisitSeconds { get; init; }

    /// <summary>How far before the HQ that Worker stops, in metres: near enough to see it, and not where the rival could build it in.</summary>
    public int VisitMeters { get; init; }

    /// <summary>What covering a building has to save, in thousandths of what it costs.</summary>
    public int CoverGainPerMille { get; init; }

    /// <summary>A Bot pays to read a forecast when this many times the fee is at stake for it.</summary>
    public int ReadForecastTimes { get; init; }

    /// <summary>How long before a shock a Bot trades on it, in seconds.</summary>
    public int ShockTradeSeconds { get; init; }

    /// <summary>For how many minutes at most a Bot reckons with what a Patent brings.</summary>
    public int PatentMinutes { get; init; }

    /// <summary>How long before an auction a Bot starts to keep Credits for it, in seconds.</summary>
    public int SaveForLotSeconds { get; init; }

    /// <summary>What a Bot asks for a licence each time.</summary>
    public int LicenceCredits { get; init; }

    /// <summary>What a Bot thinks it is worth a minute to hear the news before others.</summary>
    public int EarlyNewsCredits { get; init; }

    /// <summary>How many of its Shares a Bot reckons rivals take from it, when it thinks about a Patent that makes them dearer.</summary>
    public int SharesTaken { get; init; }

    /// <summary>How long a Bot leaves a target alone on which it couldn't play a Scheme, in seconds.</summary>
    public int RefusedSchemeSeconds { get; init; }

    /// <summary>How much of its pause between two Schemes a Bot waits at least, in thousandths.</summary>
    public int LeastPausePerMille { get; init; }

    /// <summary>How much of that pause it waits at most, in thousandths.</summary>
    public int MostPausePerMille { get; init; }

    /// <summary>For how many buildings of each rival a Bot tries a place for a gate.</summary>
    public int GatePlaces { get; init; }

    /// <summary>How long a Bot keeps to the best place for a gate it found, in seconds.</summary>
    public int GateSeconds { get; init; }

    /// <summary>How long a Bot gives a Worker for the way to something it reads, in thousandths of the straight way.</summary>
    public int ErrandWayPerMille { get; init; }

    /// <summary>What another factory to run without a crew has to bring next to the one it would replace, in thousandths, so that a Bot doesn't go back and forth.</summary>
    public int NewChoicePerMille { get; init; }

    /// <summary>What one more Claim is worth to a Bot that has one to spare, in thousandths of what it is worth to one that has none.</summary>
    public int SpareClaimPerMille { get; init; }

    /// <summary>How much of the Debt it lets itself owe a Bot reckons with when it thinks about a lot that makes Debt cheaper, in thousandths.</summary>
    public int ExpectedDebtPerMille { get; init; }

    /// <summary>What it reckons those things are worth that have no price.</summary>
    public WorthGuessRecord Guesses { get; init; } = new();

    /// <summary>What Goods for an event or a Glade have to bring besides what they cost and the work, in thousandths of what they cost.</summary>
    public int EventMarginPerMille { get; init; }

    /// <summary>How long before the Close of an event a Bot does what is best done last, in seconds.</summary>
    public int EventLastSeconds { get; init; }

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

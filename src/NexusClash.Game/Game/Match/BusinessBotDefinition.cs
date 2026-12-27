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

    /// <summary>What a Bot reckons a piece from an empty Shelf costs, in times its price there: nobody can count on getting one.</summary>
    [Export] public int ScarcityTimes { get; set; }

    /// <summary>How much of what a Bot thinks of a Shelf is new each time it looks, in thousandths: one large trade shouldn't turn a base around.</summary>
    [Export] public int ShelfFreshnessPerMille { get; set; }

    /// <summary>What a piece that no Shelf holds counts for in the cost of a plan, in times its normal price.</summary>
    [Export] public int MissingGoodTimes { get; set; }

    /// <summary>How many pieces a Bot sells or buys by hand in one go.</summary>
    [Export] public int SaleLot { get; set; }

    /// <summary>The least of an input a Bot keeps for a factory that uses it.</summary>
    [Export] public int LeastInput { get; set; }

    /// <summary>How much of what a job brings its inputs may cost, in thousandths.</summary>
    [Export] public int InputMarginPerMille { get; set; }

    /// <summary>The most a Bot pays for an input, in times its normal price.</summary>
    [Export] public int DearestInputTimes { get; set; }

    /// <summary>A Bot sells a Good at any price while less than one in this many of the pieces it has room for besides what it keeps is free.</summary>
    [Export] public int SellOffRoomOneIn { get; set; }

    /// <summary>Down to which share of its Debt limit a Bot that reached it sells everything, in thousandths.</summary>
    [Export] public int DebtReliefPerMille { get; set; }

    /// <summary>The most Workers a Bot counts on that have yet to arrive.</summary>
    [Export] public int ArrivalsExpected { get; set; }

    /// <summary>How much of what more Workers could bring a Bot counts on, in thousandths: they come slowly.</summary>
    [Export] public int NewcomersPerMille { get; set; }

    /// <summary>How many Workers a Bot means to train at a new building that makes them.</summary>
    [Export] public int TrainedWorkers { get; set; }

    /// <summary>What a Bot reckons a piece costs on its way from a factory near its HQ, in hundredths of a Credit.</summary>
    [Export] public int HomeFreightHundredths { get; set; }

    /// <summary>What a change of recipe has to bring besides what it costs, in Credits.</summary>
    [Export] public int SwitchBother { get; set; }

    /// <summary>How long a Bot leaves an idea alone that came to nothing, in seconds.</summary>
    [Export] public int ForgetSeconds { get; set; }

    /// <summary>How many buildings a minute a growing Bot reckons to buy Goods for.</summary>
    [Export] public float SitesPerMinute { get; set; }

    /// <summary>The share of the time left in which an idea has to pay for itself, in thousandths.</summary>
    [Export] public int PaybackOfRestPerMille { get; set; }

    /// <summary>How much better the best idea has to be than one it can pay for now to be worth the wait, in thousandths.</summary>
    [Export] public int WorthWaitingPerMille { get; set; }

    /// <summary>How much of what its spare Goods would bring a Bot counts on for a building, in thousandths.</summary>
    [Export] public int SpareGoodsForGrowthPerMille { get; set; }

    /// <summary>How many more buildings like the one that waits a Bot reckons a Charter brings, in thousandths.</summary>
    [Export] public int CharterFollowersPerMille { get; set; }

    /// <summary>How long a Bot tries to start something before it gives up, in seconds.</summary>
    [Export] public int ProjectPatienceSeconds { get; set; }

    /// <summary>How long a Bot leaves a stake standing that it can't pay to build on, in seconds.</summary>
    [Export] public int StakePatienceSeconds { get; set; }

    /// <summary>How much further away a Worker counts that has a job when one is sent somewhere, in metres.</summary>
    [Export] public int BusyWorkerMeters { get; set; }

    /// <summary>How much further away a Worker counts that carries something, in metres.</summary>
    [Export] public int LadenWorkerMeters { get; set; }

    /// <summary>From how many Workers on a Bot spares one to scout.</summary>
    [Export] public int ScoutFromWorkers { get; set; }

    /// <summary>How much the way from the HQ counts next to the Scout's own when it picks where to look, in thousandths.</summary>
    [Export] public int ScoutHomePerMille { get; set; }

    /// <summary>How far from the HQ a building may stand that a Bot builds beside, in metres.</summary>
    [Export] public int SiteMetersFromHq { get; set; }

    /// <summary>How wide a lane a Bot leaves between buildings that don't touch, in metres.</summary>
    [Export] public int LaneMeters { get; set; }

    /// <summary>How much further from the HQ a place may be for each neighbour that saves input, in metres.</summary>
    [Export] public int GoodNeighbourMeters { get; set; }

    /// <summary>How much further from the HQ a place may be to keep smoke off, in metres.</summary>
    [Export] public int SmokeMeters { get; set; }

    /// <summary>How much nearer the HQ a place has to be for each building it touches, in metres.</summary>
    [Export] public int CrowdMeters { get; set; }

    /// <summary>For how many Workers at most a Bot judges a place for a Station.</summary>
    [Export] public int StationHands { get; set; }

    /// <summary>How long before a contract is due a Bot buys the rest at any price that beats the penalty, in seconds.</summary>
    [Export] public int ContractLastSeconds { get; set; }

    /// <summary>How long a Bot waits between two purchases for a contract, in seconds.</summary>
    [Export] public int ContractPauseSeconds { get; set; }

    /// <summary>How long before a Trader lands a Bot's Workers mean to be there, in seconds.</summary>
    [Export] public int RaceEarlySeconds { get; set; }

    /// <summary>How long before it has to send them a Bot buys what the Trader wants, in seconds.</summary>
    [Export] public int RacePurchaseSeconds { get; set; }

    /// <summary>A Bot sends at most one in this many of a base's Workers to a Trader.</summary>
    [Export] public int RunnersOneIn { get; set; }

    /// <summary>A Bot reckons to buy at most one in this many of the pieces on a Shelf for a Trader.</summary>
    [Export] public int RaceShelfOneIn { get; set; }

    /// <summary>For how many bills a Bot reckons a Worker waits at a Trader.</summary>
    [Export] public int RaceWaitBills { get; set; }

    /// <summary>How much of what a Trader pays the Goods for it may cost, in thousandths.</summary>
    [Export] public int RaceSpendPerMille { get; set; }

    /// <summary>How many pieces a Bot buys on one piece of news.</summary>
    [Export] public int RumourLot { get; set; }

    /// <summary>A Bot buys at most one in this many of the pieces on a Shelf on a piece of news.</summary>
    [Export] public int RumourShelfOneIn { get; set; }

    /// <summary>From how many Shares on a rival is taken to want the whole Side.</summary>
    [Export] public int ContestedShares { get; set; }

    /// <summary>From how many of its own Shares in one rival Team a Bot buys open ones to keep them.</summary>
    [Export] public int WorryingShares { get; set; }

    /// <summary>How long before a Final Call on it runs out a Bot takes the last Share back, in seconds.</summary>
    [Export] public int DefenceMarginSeconds { get; set; }

    /// <summary>How long before that a Bot starts to gather Credits for it, in seconds.</summary>
    [Export] public int DefenceGatherSeconds { get; set; }

    /// <summary>How much of what its spare Goods would bring a Bot counts on for a buyout, in thousandths.</summary>
    [Export] public int SpareGoodsForAttackPerMille { get; set; }

    /// <summary>The most of its purse a Bot spends on one more Share than it needs while the clock runs, in thousandths.</summary>
    [Export] public int SmallSharePerMille { get; set; }

    /// <summary>How long before a Final Call on somebody else runs out, the wait for another Share aside, a Bot thinks of stopping it, in seconds.</summary>
    [Export] public int RescueLastSeconds { get; set; }

    /// <summary>What a Bot has to have to put into a Share it doesn't need, in thousandths of its price.</summary>
    [Export] public int InvestmentReservePerMille { get; set; }

    /// <summary>How often a Bot looks round for cards, Tells, auctions and forecasts, in seconds.</summary>
    [Export] public float LookSeconds { get; set; }

    /// <summary>How long a Bot takes at least to find a Tell it finds, in seconds.</summary>
    [Export] public int TellLeastSeconds { get; set; }

    /// <summary>How long it takes at most, in seconds. Some Tells are gone by then.</summary>
    [Export] public int TellMostSeconds { get; set; }

    /// <summary>For how long at least a Bot believes a price somebody moved, or news that isn't true, in seconds.</summary>
    [Export] public int DoubtLeastSeconds { get; set; }

    /// <summary>For how long it believes that at most, in seconds.</summary>
    [Export] public int DoubtMostSeconds { get; set; }

    /// <summary>How long a Bot takes at least to answer something done to it, to top a bid or to cover a building, in seconds.</summary>
    [Export] public int AnswerLeastSeconds { get; set; }

    /// <summary>How long it takes at most, in seconds. More than an auction leaves for the next bid would lose every lot.</summary>
    [Export] public int AnswerMostSeconds { get; set; }

    /// <summary>What a loss of the rival that is worth most counts for to a Bot, in thousandths, while there is more than one rival. That of its only rival, or of the one it is buying out, counts in full.</summary>
    [Export] public int LeaderHarmPerMille { get; set; }

    /// <summary>The same for a loss of any other rival.</summary>
    [Export] public int OthersHarmPerMille { get; set; }

    /// <summary>How much of what a rival's factory could make a Bot reckons that it makes, in thousandths: nobody sees who works inside.</summary>
    [Export] public int RivalPacePerMille { get; set; }

    /// <summary>What a Bot reckons it is worth to read a rival's books, in Credits.</summary>
    [Export] public int ReadGain { get; set; }

    /// <summary>What a Bot reckons a gate takes from each building of a rival whose Freight passes it, in Credits.</summary>
    [Export] public int TollGain { get; set; }

    /// <summary>What it is worth to a Bot that nobody sees who bought a Share, in thousandths of its price.</summary>
    [Export] public int StrawPerMille { get; set; }

    /// <summary>How likely a Bot thinks a Scheme on its best factory is while others hold some, in thousandths.</summary>
    [Export] public int GuardPerMille { get; set; }

    /// <summary>For how long a Bot thinks that a Scheme somebody bought is still in a pocket, in seconds.</summary>
    [Export] public int SchemeMemorySeconds { get; set; }

    /// <summary>How long a Bot holds a Scheme before it plays it for whatever it is worth, in seconds.</summary>
    [Export] public int SchemeHurrySeconds { get; set; }

    /// <summary>What covering a building has to save, in thousandths of what it costs.</summary>
    [Export] public int CoverGainPerMille { get; set; }

    /// <summary>A Bot pays to read a forecast when this many times the fee is at stake for it.</summary>
    [Export] public int ReadForecastTimes { get; set; }

    /// <summary>How long before a shock a Bot trades on it, in seconds.</summary>
    [Export] public int ShockTradeSeconds { get; set; }

    /// <summary>For how many minutes at most a Bot reckons with what a Patent brings.</summary>
    [Export] public int PatentMinutes { get; set; }

    /// <summary>How long before an auction a Bot starts to keep Credits for it, in seconds.</summary>
    [Export] public int SaveForLotSeconds { get; set; }

    /// <summary>What a Bot asks for a licence each time.</summary>
    [Export] public int LicenceCredits { get; set; }

    /// <summary>What a Bot thinks it is worth a minute to hear the news before others.</summary>
    [Export] public int EarlyNewsCredits { get; set; }

    /// <summary>How many of its Shares a Bot reckons rivals take from it, when it thinks about a Patent that makes them dearer.</summary>
    [Export] public int SharesTaken { get; set; }

    /// <summary>How long after one Worker it sends to look at a rival's base a Bot that buys Schemes sends the next, in seconds; 0 when it sends none.</summary>
    [Export] public int VisitSeconds { get; set; }

    /// <summary>How far before the HQ that Worker stops, in metres: near enough to see it, and not where the rival could build it in.</summary>
    [Export] public int VisitMeters { get; set; }

    /// <summary>How long a Bot leaves a target alone on which it couldn't play a Scheme, in seconds.</summary>
    [Export] public int RefusedSchemeSeconds { get; set; }

    /// <summary>How much of its pause between two Schemes a Bot waits at least, in thousandths.</summary>
    [Export] public int LeastPausePerMille { get; set; }

    /// <summary>How much of that pause it waits at most, in thousandths.</summary>
    [Export] public int MostPausePerMille { get; set; }

    /// <summary>For how many buildings of each rival a Bot tries a place for a gate.</summary>
    [Export] public int GatePlaces { get; set; }

    /// <summary>How long a Bot keeps to the best place for a gate it found, in seconds.</summary>
    [Export] public int GateSeconds { get; set; }

    /// <summary>How long a Bot gives a Worker for the way to something it reads, in thousandths of the straight way.</summary>
    [Export] public int ErrandWayPerMille { get; set; }

    /// <summary>What another factory to run without a crew has to bring next to the one it would replace, in thousandths, so that a Bot doesn't go back and forth.</summary>
    [Export] public int NewChoicePerMille { get; set; }

    /// <summary>What one more Claim is worth to a Bot that has one to spare, in thousandths of what it is worth to one that has none.</summary>
    [Export] public int SpareClaimPerMille { get; set; }

    /// <summary>How much of the Debt it lets itself owe a Bot reckons with when it thinks about a lot that makes Debt cheaper, in thousandths.</summary>
    [Export] public int ExpectedDebtPerMille { get; set; }

    /// <summary>What it reckons those things are worth that have no price.</summary>
    [Export] public WorthGuessDefinition? Guesses { get; set; }

    /// <summary>What Goods for an event or a Glade have to bring besides what they cost and the work, in thousandths of what they cost.</summary>
    [Export] public int EventMarginPerMille { get; set; }

    /// <summary>How long before the Close of an event a Bot does what is best done last, in seconds.</summary>
    [Export] public int EventLastSeconds { get; set; }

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
        ScarcityTimes = ScarcityTimes,
        ShelfFreshnessPerMille = ShelfFreshnessPerMille,
        MissingGoodTimes = MissingGoodTimes,
        SaleLot = SaleLot,
        LeastInput = LeastInput,
        InputMarginPerMille = InputMarginPerMille,
        DearestInputTimes = DearestInputTimes,
        SellOffRoomOneIn = SellOffRoomOneIn,
        DebtReliefPerMille = DebtReliefPerMille,
        ArrivalsExpected = ArrivalsExpected,
        NewcomersPerMille = NewcomersPerMille,
        TrainedWorkers = TrainedWorkers,
        HomeFreightHundredths = HomeFreightHundredths,
        SwitchBother = SwitchBother,
        ForgetSeconds = ForgetSeconds,
        SitesPerMinute = SitesPerMinute,
        PaybackOfRestPerMille = PaybackOfRestPerMille,
        WorthWaitingPerMille = WorthWaitingPerMille,
        SpareGoodsForGrowthPerMille = SpareGoodsForGrowthPerMille,
        CharterFollowersPerMille = CharterFollowersPerMille,
        ProjectPatienceSeconds = ProjectPatienceSeconds,
        StakePatienceSeconds = StakePatienceSeconds,
        BusyWorkerMeters = BusyWorkerMeters,
        LadenWorkerMeters = LadenWorkerMeters,
        ScoutFromWorkers = ScoutFromWorkers,
        ScoutHomePerMille = ScoutHomePerMille,
        SiteMetersFromHq = SiteMetersFromHq,
        LaneMeters = LaneMeters,
        GoodNeighbourMeters = GoodNeighbourMeters,
        SmokeMeters = SmokeMeters,
        CrowdMeters = CrowdMeters,
        StationHands = StationHands,
        ContractLastSeconds = ContractLastSeconds,
        ContractPauseSeconds = ContractPauseSeconds,
        RaceEarlySeconds = RaceEarlySeconds,
        RacePurchaseSeconds = RacePurchaseSeconds,
        RunnersOneIn = RunnersOneIn,
        RaceShelfOneIn = RaceShelfOneIn,
        RaceWaitBills = RaceWaitBills,
        RaceSpendPerMille = RaceSpendPerMille,
        RumourLot = RumourLot,
        RumourShelfOneIn = RumourShelfOneIn,
        ContestedShares = ContestedShares,
        WorryingShares = WorryingShares,
        DefenceMarginSeconds = DefenceMarginSeconds,
        DefenceGatherSeconds = DefenceGatherSeconds,
        SpareGoodsForAttackPerMille = SpareGoodsForAttackPerMille,
        SmallSharePerMille = SmallSharePerMille,
        RescueLastSeconds = RescueLastSeconds,
        InvestmentReservePerMille = InvestmentReservePerMille,
        LookSeconds = LookSeconds,
        TellLeastSeconds = TellLeastSeconds,
        TellMostSeconds = TellMostSeconds,
        DoubtLeastSeconds = DoubtLeastSeconds,
        DoubtMostSeconds = DoubtMostSeconds,
        AnswerLeastSeconds = AnswerLeastSeconds,
        AnswerMostSeconds = AnswerMostSeconds,
        LeaderHarmPerMille = LeaderHarmPerMille,
        OthersHarmPerMille = OthersHarmPerMille,
        RivalPacePerMille = RivalPacePerMille,
        ReadGain = ReadGain,
        TollGain = TollGain,
        StrawPerMille = StrawPerMille,
        GuardPerMille = GuardPerMille,
        SchemeMemorySeconds = SchemeMemorySeconds,
        SchemeHurrySeconds = SchemeHurrySeconds,
        CoverGainPerMille = CoverGainPerMille,
        ReadForecastTimes = ReadForecastTimes,
        ShockTradeSeconds = ShockTradeSeconds,
        PatentMinutes = PatentMinutes,
        SaveForLotSeconds = SaveForLotSeconds,
        LicenceCredits = LicenceCredits,
        EarlyNewsCredits = EarlyNewsCredits,
        SharesTaken = SharesTaken,
        VisitSeconds = VisitSeconds,
        VisitMeters = VisitMeters,
        RefusedSchemeSeconds = RefusedSchemeSeconds,
        LeastPausePerMille = LeastPausePerMille,
        MostPausePerMille = MostPausePerMille,
        GatePlaces = GatePlaces,
        GateSeconds = GateSeconds,
        ErrandWayPerMille = ErrandWayPerMille,
        NewChoicePerMille = NewChoicePerMille,
        SpareClaimPerMille = SpareClaimPerMille,
        ExpectedDebtPerMille = ExpectedDebtPerMille,
        Guesses = Guesses?.ToRecord() ?? new WorthGuessRecord(),
        EventMarginPerMille = EventMarginPerMille,
        EventLastSeconds = EventLastSeconds,
        Characters = [.. Characters.Select(character => character.ToRecord())],
    };
}

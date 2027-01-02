namespace NexusClash.Simulation.Orders;

/// <summary>Why the match refused an order, or some of its Units did. The numeric values travel over LAN: append only.</summary>
public enum OrderRejection : ushort
{
    None = 0,

    // Every order.
    MatchEnded = 1,
    SideDefeated = 2,

    /// <summary>A Unit or building of the order belongs to another Side than the issuer.</summary>
    NotOwned = 3,
    NoUnits = 4,
    InvalidOrder = 5,

    // Targets.
    InvalidTarget = 10,
    FriendlyTarget = 11,
    TargetNotVisible = 12,
    TargetUnreachable = 13,
    DestinationUnreachable = 14,

    // Abilities a Unit lacks (20 and 21 were "not a Worker" and "not a Combat robot").

    /// <summary>Assign to Station or Deliver Cargo to a Unit that can't gather.</summary>
    CannotGather = 22,

    /// <summary>Assign to Station to a Unit that gathers, but not that Station's Good.</summary>
    CannotGatherGood = 23,

    /// <summary>Build to a Unit that can't build.</summary>
    CannotBuild = 24,

    /// <summary>Attack to a Unit without a weapon.</summary>
    CannotAttack = 25,

    /// <summary>Rearm or Auto-rearm to a Unit without a Magazine.</summary>
    CannotRearm = 26,

    // Worker Orders.
    NotAStation = 30,
    StationUnderConstruction = 31,
    NoCargo = 32,
    CargoMismatch = 33,
    StationUnreachable = 34,
    NoCargoStation = 35,
    NoReachableDeposit = 36,
    InvalidConstructionSite = 37,
    AlreadyComplete = 38,
    ConstructionSiteUnreachable = 39,

    // Combat Orders.
    MagazineEmpty = 50,
    MagazineFull = 51,
    NotAMunitionsFactory = 52,
    MunitionsFactoryUnderConstruction = 53,
    MunitionsFactoryUnreachable = 54,
    NoReachableMunitionsFactory = 55,

    // The Order queue.
    NotQueueable = 60,
    AfterLoopingOrder = 61,

    // Placement (same order as PlacementRejection).
    InvalidBuildingType = 71,
    OutOfBounds = 72,
    BlockedByUnit = 73,
    BlockedByBuilding = 74,
    BlockedByDeposit = 75,
    BlockedByObstacle = 76,
    UnbuildableGround = 77,
    NotAffordable = 78,
    InFogOfWar = 79,
    NearRamp = 80,
    BuildingLimitReached = 81,

    /// <summary>The Side's Faction does not have this building.</summary>
    BuildingNotInFaction = 83,

    /// <summary>Another Hero of the Side is alive, so it can have no other Hero building, and no second Hero.</summary>
    OtherHeroAlive = 84,

    /// <summary>The building may stand on that Deposit, but only with all of it under itself.</summary>
    DepositNotCovered = 85,

    /// <summary>The building needs a Claim, and its Side has no stake there.</summary>
    NeedsStake = 86,

    /// <summary>A stake costs a Claim, and all of the Side's are in use.</summary>
    NoClaimFree = 87,

    /// <summary>Somebody's stake keeps the place.</summary>
    Staked = 88,

    /// <summary>It would close the last way from one HQ to another.</summary>
    ClosesLastWay = 89,

    // Factories.
    NotAFactory = 90,
    NotAProductionBuilding = 91,
    NotOperational = 92,
    InvalidUnitType = 93,
    InvalidWaitingIndex = 94,
    AlreadySet = 95,
    /// <summary>The Production building already has as many Units waiting as the match rules allow.</summary>
    QueueFull = 96,

    /// <summary>This Production building does not manufacture this Unit.</summary>
    UnitNotProducedHere = 97,

    // Removal.
    AlreadyDeconstructing = 100,
    NotDeconstructing = 101,
    UnderAttack = 102,
    HqNeedsAnotherHq = 103,
    CannotDemolishHq = 104,

    // Debug orders.
    NoSpawnRoom = 110,

    // Retrain.

    /// <summary>The building Retrains nobody into that Unit.</summary>
    JobNotTrainedHere = 120,

    /// <summary>The building Retrains others into that Unit, but not this one.</summary>
    CannotRetrain = 121,

    // Crew.

    /// <summary>The building works without a crew and takes none.</summary>
    TakesNoCrew = 130,

    /// <summary>The building takes a crew, but not of this Unit.</summary>
    CannotCrew = 131,

    /// <summary>Every place in the building is taken, or will be by those on their way.</summary>
    CrewFull = 132,

    /// <summary>The building was evacuated and takes nobody in until it has recovered.</summary>
    CrewClosed = 133,

    /// <summary>The Unit to let out is not inside the building.</summary>
    NotInCrew = 134,

    // Heroes.

    /// <summary>The Unit has no ability to use in that slot.</summary>
    NotCastable = 140,

    /// <summary>The ability's cooldown is still running.</summary>
    AbilityNotReady = 141,
    OutOfCastRange = 142,

    /// <summary>The ability would change nothing here.</summary>
    NothingToAffect = 143,
    HeroNotDead = 144,
    NotAHeroBuilding = 145,

    /// <summary>The Hero stands as a wall: it can't go anywhere or attack until it packs up.</summary>
    StandsAsWall = 146,

    /// <summary>The Hero has all its HP, so it has nothing to go into its Hero building for.</summary>
    HeroUnhurt = 147,

    /// <summary>The Hero is stunned: it can't cast until that ends.</summary>
    Stunned = 148,

    /// <summary>The Hero is silenced: it can't cast until that ends.</summary>
    Silenced = 149,

    /// <summary>The ability is for ordinary Units, and its target is a Hero.</summary>
    HeroNotAllowed = 150,

    /// <summary>The cast names no choice where the ability needs one, or one it doesn't offer.</summary>
    InvalidChoice = 151,

    /// <summary>The building has no Crank to turn on or off.</summary>
    CannotCrank = 152,

    /// <summary>The Side isn't offered that choice now.</summary>
    NotOffered = 153,

    /// <summary>The Side has no finished building to make that choice at.</summary>
    NeedsRuleBuilding = 154,

    /// <summary>The Side has sworn no Oath that could be changed.</summary>
    NoOathToChange = 155,

    /// <summary>The Side's Oath was changed before, and that goes only once.</summary>
    OathAlreadyChanged = 156,

    /// <summary>A challenge lets the Unit attack nobody but its opponent.</summary>
    Challenged = 157,

    /// <summary>The Hero drums: it can't attack until it stops.</summary>
    Drumming = 158,

    // Stealing.

    /// <summary>The Unit has no way to steal.</summary>
    CannotSteal = 159,

    /// <summary>The target is no Resource Station, factory that makes a Good, or HQ.</summary>
    NothingToSteal = 160,

    /// <summary>The building takes nothing to bring its Units sooner.</summary>
    NoPaidArrivals = 161,

    /// <summary>There is neither a building in sight nor a Cliff edge at the point.</summary>
    NothingToSwingTo = 162,

    // Recipes.

    /// <summary>The factory has no recipe of that name.</summary>
    RecipeNotRunHere = 163,

    /// <summary>The recipe needs a building that stands on a Deposit, and this one doesn't.</summary>
    RecipeNeedsDeposit = 164,

    // Flight.

    /// <summary>The enemy flies where nothing can hit it.</summary>
    TargetInFlight = 165,

    // The Market.

    /// <summary>The match has no Market, or the Good isn't on it.</summary>
    NotOnMarket = 170,

    /// <summary>The Exchange has fewer of the Good than the Side wants to buy.</summary>
    ShelfTooEmpty = 171,

    /// <summary>The Side can't pay what the trade costs.</summary>
    NotEnoughCredits = 172,

    /// <summary>The Side has fewer of the Good than it wants to sell.</summary>
    NotEnoughGoods = 173,

    /// <summary>The Side's Stockpile has no room for what it wants to buy.</summary>
    StockpileFull = 174,

    /// <summary>The Match mode has no combat, and the Order or ability is for fighting.</summary>
    CombatIsOff = 175,

    /// <summary>It would take the Side further into Debt than what it owns allows.</summary>
    DebtLimitReached = 176,

    // Claims. The numbers from 176 on are the Market's.

    /// <summary>The stake is another Side's and hasn't expired.</summary>
    StakeStillHeld = 190,

    /// <summary>The Side has no finished HQ to do it at.</summary>
    NeedsHq = 191,

    /// <summary>The Side has raised every Charter there is.</summary>
    NoMoreCharters = 192,

    /// <summary>The building needs no Claim, and only one that does can be sold.</summary>
    CannotBeSold = 193,

    /// <summary>Nobody offers the building, or it is the Side's own.</summary>
    NotForSale = 194,

    /// <summary>The building is offered at another price than the Side agreed to.</summary>
    PriceChanged = 195,

    /// <summary>The building costs more than it counts for in a Worth, which no rival may pay.</summary>
    PriceTooHigh = 196,

    // Neighbours and Bigger buildings.

    /// <summary>No such trade can go over the fence: the two don't touch, or one doesn't make what the other uses.</summary>
    NothingOverTheFence = 200,

    /// <summary>The building is no factory or Station, or nothing is made Bigger in this Match mode.</summary>
    CannotBeBigger = 201,

    /// <summary>The building was made Bigger before; that goes only once.</summary>
    AlreadyBigger = 202,

    // Contracts, Traders and the Broker's Office.

    /// <summary>The contract is off the board, or signed.</summary>
    ContractGone = 220,

    /// <summary>The Side has a contract to keep first.</summary>
    HasContract = 221,

    /// <summary>The Side has signed no contract.</summary>
    NoContract = 222,

    /// <summary>The Unit is no Worker, and only those can be sent to a Trader.</summary>
    CannotRace = 223,

    /// <summary>The Side has no finished Broker's Office.</summary>
    NeedsBrokersOffice = 224,

    /// <summary>The Side has a loan to bring back first.</summary>
    HasLoan = 225,

    /// <summary>The Side has borrowed nothing.</summary>
    NoLoan = 226,

    // Heroes and partners in an economy.

    /// <summary>The Match mode has no Heroes yet.</summary>
    TooEarlyForHero = 227,

    /// <summary>A rival uses the Deposit, or it gives without end, so a Hero can't fetch from it here.</summary>
    DepositNotFree = 228,

    /// <summary>The Side has no such partner to send to: it is on another Team or out, or it was bought.</summary>
    NoPartner = 229,

    /// <summary>A Side that is being bought can't give what it has to its partner.</summary>
    CannotSendInFinalCall = 230,

    // Shares.

    /// <summary>Whoever the Share should come from has none of that Side, or no open one is left.</summary>
    ShareNotHeld = 240,

    /// <summary>The Side bought a Share of the same Side too short a time ago.</summary>
    ShareWait = 241,

    /// <summary>The Side is a Branch: it can't build anything new, raise a Charter, trade Shares or surrender.</summary>
    IsBranch = 250,

    // Schemes.

    /// <summary>What lay there on the stall was sold, or never was there.</summary>
    SchemeGone = 300,

    /// <summary>The Side holds as many Schemes as it can.</summary>
    PocketFull = 301,

    /// <summary>The Side doesn't hold that Scheme.</summary>
    SchemeNotHeld = 302,

    /// <summary>A Scheme hit the building too short a time ago.</summary>
    BuildingHitLately = 303,

    /// <summary>The Side the building belongs to got the same Scheme too short a time ago.</summary>
    SideHitLately = 304,

    /// <summary>There is no such Tell for the Side to look into, or no longer.</summary>
    TellGone = 305,

    /// <summary>The crew can't leave while a Scheme stops its building.</summary>
    CrewHeld = 306,

    /// <summary>A Scheme moved the price of the Good too short a time ago.</summary>
    GoodHitLately = 310,

    /// <summary>There is nothing behind that news for the Side to find, or no longer.</summary>
    NewsHolds = 311,

    /// <summary>A Scheme keeps anybody from working on that stake or Construction site.</summary>
    PlaceHeld = 320,

    /// <summary>A Scheme is at that place on the Map already, or was too short a time ago.</summary>
    GroundTaken = 321,

    /// <summary>Units can't walk there.</summary>
    NotOnAWay = 322,

    /// <summary>A Scheme keeps everybody from trading in the Shares of that Side.</summary>
    SharesClosed = 323,

    // Auctions and Patents.

    /// <summary>That auction is over.</summary>
    AuctionOver = 330,

    /// <summary>Somebody else bid that much first.</summary>
    Outbid = 331,

    /// <summary>The Side or its partner leads the auction already.</summary>
    AlreadyLeading = 332,

    /// <summary>The Side doesn't own the Patent.</summary>
    NotYourPatent = 333,

    /// <summary>The Patent has a licence that has to end first.</summary>
    PatentLicensed = 334,

    /// <summary>A licence can only be offered to a rival that is in the match and no Branch.</summary>
    LicenceForRivalsOnly = 335,

    /// <summary>A licence may not cost that much.</summary>
    LicenceTooDear = 336,

    /// <summary>There is no such licence or offer, or no longer.</summary>
    LicenceGone = 337,

    // What single Patents let a Side do.

    /// <summary>The Side has no card that lets it do that.</summary>
    NoSuchPatent = 340,

    /// <summary>The Good named for the card stays for good.</summary>
    AlreadyNamed = 341,

    /// <summary>The Side named a Good for the card too short a time ago.</summary>
    NamingWait = 342,

    /// <summary>Only a Raw resource can be named.</summary>
    NotARawResource = 343,

    /// <summary>The card runs as many buildings as it can.</summary>
    NoMoreBuildings = 344,

    /// <summary>The building needs nobody to run it, so nothing stops its people.</summary>
    RunsByItself = 345,

    /// <summary>The building can't be folded: it uses no Claim.</summary>
    CannotFold = 346,

    // Shocks.

    /// <summary>The Side has no forecast of a shock. It isn't told whether somebody else has.</summary>
    NoForecast = 350,

    /// <summary>The Side has read this forecast.</summary>
    AlreadyRead = 351,

    // Trays and Depots.

    /// <summary>The Unit is no Worker, or nothing is carried in this Match mode.</summary>
    CannotCarry = 400,

    /// <summary>What should be carried lies nowhere, or somebody else is on the way to fetch it.</summary>
    NothingToCarry = 401,

    /// <summary>No Goods are brought to that building.</summary>
    TakesNoGoods = 402,

    /// <summary>The building has all it takes, on the way or there.</summary>
    NoRoomForGoods = 403,

    /// <summary>Nothing nearby has room for what the Unit carries.</summary>
    NoRoomForCargo = 404,

    /// <summary>The building has no trays to make bigger or smaller.</summary>
    HasNoTrays = 405,

    // Haulers.

    /// <summary>The building is no HQ or finished Depot, so nobody hauls for it.</summary>
    NotADepot = 410,

    // Roads.

    /// <summary>The Faction carries on roads only, and no road joins the two buildings.</summary>
    NoRoad = 420,

    /// <summary>Nothing can be laid on any cell the road goes over.</summary>
    NoRoomForRoad = 421,

    /// <summary>The Side doesn't see the ground, or was never there.</summary>
    RoadOutOfSight = 422,

    /// <summary>The same or a better road lies there or is planned.</summary>
    RoadIsThere = 423,

    /// <summary>Nobody could get to a building or a Deposit any more: nothing crosses Rail-bed.</summary>
    RailShutsIn = 424,

    /// <summary>There is no road to tear up, or it is out of sight.</summary>
    NoRoadThere = 425,

    /// <summary>No road is planned that a Worker could work on.</summary>
    NoRoadWork = 426,

    /// <summary>A building can't be placed on Rail-bed.</summary>
    OnRailBed = 427,

    /// <summary>The HQs and Depots a Worker can walk from to the road can't pay it, but the others of the Side could.</summary>
    NoDepotForRoad = 428,

    // Carts and lines.

    /// <summary>A line begins and ends at two different Depots.</summary>
    SameLineEnds = 440,

    /// <summary>The Side has such a line already.</summary>
    LineIsThere = 441,

    /// <summary>The Side has as many lines as it may.</summary>
    TooManyLines = 442,

    /// <summary>The Side has no such line.</summary>
    NoSuchLine = 443,

    /// <summary>No roads cross there, as far as the Side sees.</summary>
    NoCrossingThere = 444,

    /// <summary>The building is no finished Cart Yard.</summary>
    NotACartYard = 445,

    /// <summary>The Side would have more Carts than it may.</summary>
    TooManyCarts = 446,

    /// <summary>None of the Units can pull a Cart.</summary>
    CannotPull = 447,

    // Power.

    /// <summary>Power does nothing for the building, so it is on no circuit.</summary>
    UsesNoPower = 460,

    /// <summary>The building is no Generator, or its fire didn't go out.</summary>
    NeedsNoColdStart = 461,

    // Supply.

    /// <summary>Nothing more fits into the Magazines and Packs of the Units.</summary>
    PackFull = 480,

    /// <summary>No building the Unit can reach has what it lacks.</summary>
    NoSupplyInReach = 481,

    /// <summary>The building has nothing the Unit lacks.</summary>
    NoSupplyThere = 482,

    // Batteries.

    /// <summary>The Unit's battery is empty: it does nothing until somebody gives it some charge.</summary>
    IsFlat = 490,

    /// <summary>The Unit has no battery.</summary>
    HasNoBattery = 491,

    /// <summary>The battery is full already.</summary>
    BatteryFull = 492,

    /// <summary>The Unit gets to no building where it could charge.</summary>
    NoStationInReach = 493,

    /// <summary>Nobody charges at the building.</summary>
    NotAChargingStation = 494,

    /// <summary>The Unit still has some charge.</summary>
    NotFlat = 495,

    /// <summary>It takes two Units that are no Heroes to carry a flat one.</summary>
    NeedsTwoCarriers = 496,

    /// <summary>The flat Unit stands on no road.</summary>
    NotInTheWay = 497,

    /// <summary>The Unit needs what charge it has itself.</summary>
    TooLittleCharge = 498,

    // Long shifts, Tools, waste and upgrades.

    /// <summary>Nobody works in the building whose shift could be longer.</summary>
    NoCrewToOverwork = 500,

    /// <summary>Nothing about the building could be made Cleaner.</summary>
    CannotBeCleaner = 501,

    /// <summary>The building was made Cleaner already, which it is for good.</summary>
    AlreadyCleaner = 502,

    /// <summary>The heap holds waste, which has to go somewhere first.</summary>
    HeapNotEmpty = 503,

    /// <summary>Tools don't make the building faster.</summary>
    UsesNoTools = 504,

    /// <summary>Too many heaps of the Side have nothing on them.</summary>
    HeapsLieEmpty = 505,

    // Tiers.

    /// <summary>It is for a higher Tier than the Side has.</summary>
    NeedsTier = 600,

    /// <summary>Only the main HQ of a Side has a Tier, and only in a Match mode with Tiers.</summary>
    NotTheMainHq = 601,

    /// <summary>There is no higher Tier.</summary>
    HighestTier = 602,

    /// <summary>The Bill is on the HQ already.</summary>
    AlreadyUpgrading = 603,

    /// <summary>No Bill is on the HQ.</summary>
    NotUpgrading = 604,

    /// <summary>The HQ is closed for its next Tier: it can't be stopped, taken down or paid in another way any more.</summary>
    HqIsClosed = 605,

    /// <summary>The Bill has no such line, or the line can't be paid with that Good.</summary>
    NotOnTheBill = 606,

    // People and their homes.

    /// <summary>The building is no home that can be made that.</summary>
    NoSuchHomeUpgrade = 610,

    /// <summary>The home was upgraded already, or will be: each can be once.</summary>
    HomeAlreadyUpgraded = 611,

    /// <summary>Nothing is being brought to the home for an upgrade.</summary>
    NoHomeUpgradePlanned = 612,

    // Weather.

    /// <summary>No Storm is on or announced, as far as the Side knows.</summary>
    NoStormComes = 620,

    /// <summary>The bell has been rung already.</summary>
    BellIsOn = 621,

    /// <summary>The bell hasn't been rung.</summary>
    BellIsOff = 622,

    /// <summary>A Weather Vane needs High ground, or ground without trees around it.</summary>
    NeedsOpenGround = 623,

    /// <summary>The building keeps nobody safe in a Storm.</summary>
    NoShelter = 624,

    /// <summary>All its places are taken, or it takes nobody in now.</summary>
    ShelterFull = 625,

    // Moods.

    /// <summary>The Unit walked out: it takes no Orders before its wish is granted.</summary>
    WalkedOut = 640,

    /// <summary>Nobody has walked out, or they ask for nothing.</summary>
    NobodyWishes = 641,

    /// <summary>The Good is no comfort to the people of the Side.</summary>
    NotAComfort = 642,

    /// <summary>All rows of the shelf are taken.</summary>
    ShelfIsFull = 643,

    /// <summary>The building is no finished Commons.</summary>
    HasNoShelf = 644,

    // Needs.

    /// <summary>The Unit has seized: it takes no Orders until its Side is better off.</summary>
    HasSeized = 650,

    // The hurt, the roads and the gates.

    /// <summary>It is hurt and does no work until it is well.</summary>
    IsHurt = 660,

    /// <summary>The building has no beds for the hurt.</summary>
    TreatsNobody = 661,

    /// <summary>The building has no lamp, or nothing in this world makes one worth lighting.</summary>
    NeedsNoLamp = 662,

    /// <summary>The building has no gate.</summary>
    IsNoGate = 663,

    // Offers between Sides.

    /// <summary>That offer isn't open any more.</summary>
    OfferIsGone = 670,

    /// <summary>The other Side takes no offers from this one, or is out of the match.</summary>
    TakesNoOffers = 671,

    /// <summary>The Side still has an offer open with that one.</summary>
    OfferIsOpen = 672,

    /// <summary>The Side has as many deals running as it can have.</summary>
    TooManyDeals = 673,

    /// <summary>Goods for Goods needs a Market Post of one of the two.</summary>
    NeedsMarketPost = 674,

    /// <summary>Whoever made the offer can't keep it any more.</summary>
    CannotBeKept = 675,

    /// <summary>The Side doesn't have what it would have to give.</summary>
    LacksOffered = 676,

    /// <summary>No road leads from an HQ or Depot of the Side to where the Goods have to go.</summary>
    NoRoadBetween = 677,

    /// <summary>The Side has no Cart to bring the Goods with.</summary>
    HasNoCart = 678,

    /// <summary>Places in a Shelter are given from the Omen until the Storm breaks.</summary>
    OnlyInOmen = 679,

    /// <summary>The Side hasn't that many free places.</summary>
    TooFewPlaces = 680,

    /// <summary>Goods of a guest lie in the building: its Carts still have to fetch them.</summary>
    HoldsGuestGoods = 681,

    /// <summary>The building has places for guests, who can't be put out before the Storm is over.</summary>
    HasGuests = 682,

    /// <summary>The Side has no such deal running.</summary>
    DealIsOver = 683,

    /// <summary>The deal is about places in a Shelter for Goods. A host that was paid can't call it off, and once the Storm is on nobody can.</summary>
    PaysForPlaces = 684,

    // Worlds without air.

    /// <summary>No Storm of this world overloads power networks, so there is no reason to switch them off.</summary>
    NothingSurges = 685,

    // Map events.

    /// <summary>The Map event isn't open, or takes no Goods.</summary>
    EventNotOpen = 750,

    /// <summary>The Map event doesn't ask for that Good.</summary>
    NotWantedThere = 751,

    /// <summary>The Map event has as much of the Good as it takes.</summary>
    EventHasEnough = 752,

    /// <summary>The Unit is no Worker, and only those bring Goods to a Map event.</summary>
    CannotDeliver = 753,

    /// <summary>The Unit is no Worker, and only those can do anything at a Map event.</summary>
    OnlyWorkersThere = 800,

    /// <summary>What was to be done at that spot of the Map event is done.</summary>
    TooLateThere = 801,

    /// <summary>No Map event left a Claim on sale.</summary>
    NoClaimForSale = 802,

    /// <summary>Nobody of the Side's Team stands at the Map event, which is what makes its bid count.</summary>
    NobodyThere = 803,

    /// <summary>The Map event takes no bids now, or not from this Side.</summary>
    NoBidsNow = 804,

    /// <summary>The bid is below the least that counts, or above the most.</summary>
    BidOutOfRange = 805,

    /// <summary>There is nothing left to carry away from that spot of the Map event.</summary>
    NothingLeftThere = 806,

    // Glades.

    /// <summary>A Glade is there, and only a Camp stands in one.</summary>
    InGlade = 755,

    /// <summary>A Camp stands inside an open Glade with something left to choose, away from what stands in its middle.</summary>
    NeedsOpenGlade = 756,

    /// <summary>The Unit is no Worker, and only those open Glades, listen at them and pull a Survey cart.</summary>
    CannotWorkAtGlade = 757,

    /// <summary>Nothing of the Cover stands there any more.</summary>
    NoCoverThere = 758,

    /// <summary>The Side knows already what it would hear.</summary>
    KnownAlready = 759,

    /// <summary>Nobody can choose that any more.</summary>
    ChoiceGone = 760,

    /// <summary>Those people don't talk to the Side any more.</summary>
    TheyWontTalk = 761,

    /// <summary>It isn't the turn of the Side's Survey party.</summary>
    NotYourTurn = 762,

    /// <summary>The cart hasn't got what that costs.</summary>
    NotOnCart = 763,

    /// <summary>A Survey party of the Side goes to that Glade already.</summary>
    SurveySent = 764,

    /// <summary>The Glade isn't called now.</summary>
    NotCalled = 765,

    /// <summary>Both Sides need a finished Camp in the same Glade to share a Choice.</summary>
    NeedsBothCamps = 766,

    /// <summary>One Side alone can give that answer.</summary>
    CannotBeShared = 767,

    // Research.

    /// <summary>The Side's tree has no such technology in this match.</summary>
    UnknownTechnology = 700,

    /// <summary>The Side knows it already.</summary>
    TechnologyKnown = 701,

    /// <summary>The Side needs to know another technology first.</summary>
    NeedsOtherTechnology = 702,

    /// <summary>Nobody can study in that building.</summary>
    NotAStudyBuilding = 703,

    /// <summary>It is in the queue already or being studied, isn't in it, or is at that place.</summary>
    QueueUnchanged = 704,

    /// <summary>A technology the Side doesn't know opens it.</summary>
    NeedsTechnology = 705,

    /// <summary>The Side has begun with the other way at the fork, or with one that closed what this needs. It never can.</summary>
    OtherWayTaken = 706,

    /// <summary>The Side means to go the other way at the fork: that one is in its queue.</summary>
    OtherWayQueued = 707,

    /// <summary>One crew can't serve both buildings: they are too far apart, one makes nothing, or only one takes people.</summary>
    CannotShareCrew = 710,

    /// <summary>Only a convoy can be escorted.</summary>
    NotAConvoy = 711,

    /// <summary>That building has no wheel to lock, or no pressure to set.</summary>
    NothingToSet = 712,

    /// <summary>The shelf holds as many Goods as it can.</summary>
    ShelfFull = 713,

    /// <summary>So many Carts can't drive as one convoy.</summary>
    ConvoyTooLong = 714,

    /// <summary>The Side has had its Rush Order in this Weather cycle.</summary>
    AlreadyRushed = 715,

    /// <summary>A pit goes only over a used-up Deposit of a Good it digs for, all of it under itself.</summary>
    NeedsUsedUpDeposit = 716,

    /// <summary>Nothing there would turn it: it goes beside certain Deposits or above a Cliff.</summary>
    NeedsDriveSpot = 717,

    /// <summary>It can be changed only in the Calm.</summary>
    OnlyInTheCalm = 718,

    /// <summary>Nobody gets out of a building with a cellar before the Storm is over.</summary>
    HatchShut = 719,

    /// <summary>Nobody digs under a building that people neither go into nor keep things in.</summary>
    CannotHaveCellar = 720,

    /// <summary>There is a cellar under it already, or people dig one.</summary>
    HasCellar = 721,

    /// <summary>Nothing has been caught there that anybody could take out.</summary>
    NothingCaught = 722,

    /// <summary>The crew hasn't heard anything there, or it is dug open already.</summary>
    NothingBuried = 723,

    /// <summary>A building stands on it.</summary>
    BuiltOver = 724,

    /// <summary>The Side has broken more deals with the other than it kept, so that one pays nothing in advance.</summary>
    WordIsBroken = 725,

    /// <summary>The Side neither knows that technology nor has notes on it in that building.</summary>
    NothingToCopy = 726,

    /// <summary>It goes only on High ground, on a Map that has some.</summary>
    NeedsHighGround = 727,

    /// <summary>That building has no dome.</summary>
    HasNoDome = 728,

    /// <summary>Nothing of that is tested there.</summary>
    NotTestedThere = 729,

    /// <summary>That building can't be packed and carried.</summary>
    NotALaboratory = 730,

    /// <summary>A Field Laboratory is carried by two, and they aren't in it.</summary>
    NeedsWholeCrew = 731,

    /// <summary>A charge goes only beside a rock that it can blow up; a ridge or a Cliff is too large for it.</summary>
    NeedsRock = 733,

    /// <summary>A master makes Goods of other Goods: nothing else can be named the Master's.</summary>
    NoMastersPlace = 734,

    /// <summary>A hoist goes only where its front is at the edge of a Cliff, over free level ground for its foot.</summary>
    NeedsCliff = 735,

    /// <summary>Nothing could go between the two: they are too far apart or no ends of one kind. The end of a pipe goes only right beside a building that holds Goods.</summary>
    CannotJoin = 736,

    /// <summary>The gate of the Glade is shut already.</summary>
    GateIsShut = 770,

    /// <summary>The Cover of the Glade has no gate, or not any more.</summary>
    NoGateThere = 771,

    /// <summary>Somebody else has it in their arms, or it lies at another Side's building.</summary>
    BurdenTaken = 775,

    /// <summary>That answer takes fighters, and there is none among the Units.</summary>
    NeedsFighters = 776,

    /// <summary>No road leads to the ground of that event.</summary>
    NoRoadToEvent = 815,

    /// <summary>That is no answer the Map event takes, or not now.</summary>
    NotAChoiceThere = 816,

    /// <summary>Another Side has that to say at the Map event.</summary>
    NotYoursToSay = 817,

    /// <summary>White stones or the ropes of an arena are between the two: nobody does anything to an enemy across them.</summary>
    KeptApartThere = 818,

    /// <summary>That building is for a neutral people, and none of that kind lives on this Map.</summary>
    NeedsPeople = 830,

    /// <summary>That people listens only to a Side that brought all it asks for in this cycle.</summary>
    PeopleWantGoodsFirst = 831,

    /// <summary>That people bears the Side a grudge and doesn't listen to it.</summary>
    PeopleAreAngry = 832,

    /// <summary>That people heard the Side once in this cycle already.</summary>
    PeopleHeardYou = 833,

    /// <summary>That people stood up for this flag once already.</summary>
    PeopleStoodUp = 834,

    /// <summary>That people is in somebody's town.</summary>
    PeopleHaveHost = 835,

    /// <summary>That people has only just left the Side's town, and others may invite it first.</summary>
    PeopleJustLeft = 836,

    /// <summary>That is too far from the Side's buildings to be in its town.</summary>
    TooFarFromTown = 837,

    /// <summary>A law keeps all envoys at home.</summary>
    NoEnvoysNow = 838,

    /// <summary>The people got the same Good from the Side the last time.</summary>
    SameGiftAgain = 839,

    /// <summary>The gift is smaller than it has to be, or no richer than that of the envoy who is there.</summary>
    GiftTooSmall = 840,

    /// <summary>The Side has an envoy there.</summary>
    EnvoyIsThere = 841,

    /// <summary>An envoy of a rival had the gate shut to the Side.</summary>
    PeopleShutGate = 842,

    /// <summary>The Side has no envoy there who could ask.</summary>
    NoEnvoyThere = 843,

    /// <summary>The envoy has asked for all it could.</summary>
    NoFavourLeft = 844,

    /// <summary>Nobody from outside comes for a while, so no people gives anything.</summary>
    PeopleGiveNothing = 845,

    /// <summary>The Side knows of nothing there that Workers could clear away.</summary>
    NothingToClear = 846,

    /// <summary>Workers would have to clear the ground of the site first, and as far as the Side knows nobody can get to it.</summary>
    NoWayThere = 847,

    /// <summary>That answer comes through a second lane, and there is only one.</summary>
    NeedsSecondLane = 777,

    /// <summary>The Side has pulled a lever for this Storm.</summary>
    LeverPulled = 737,

    /// <summary>Somebody has held this Storm back, which works once.</summary>
    HeldBackAlready = 738,

    /// <summary>The Storm is on: nobody can change it any more, or it would be for nothing.</summary>
    StormIsOn = 739,

    /// <summary>The building needs all its power for that and doesn't get it.</summary>
    LacksPower = 740,

    /// <summary>Nothing lies, works or studies there that an ear could tell of, or it isn't a rival's.</summary>
    NothingToHear = 741,

    /// <summary>The Side pays for as many ears as it can have.</summary>
    TooManyEars = 742,

    /// <summary>It is in the circle of a port, where nobody does harm.</summary>
    InFreePort = 743,

    /// <summary>Nobody votes on anything now, or no vote can be called: another is open, or the Storm is on.</summary>
    NoVoteNow = 744,

    /// <summary>A colony needs a second finished HQ, and a Side has one colony at a time.</summary>
    NeedsSecondHq = 745,

    /// <summary>Enemy fighters stand in the circle of that Market Post, or somebody has just hit it.</summary>
    FightersAtPort = 747,

    /// <summary>Nobody can drive that Cart away: it is broken.</summary>
    CannotTakeCart = 746,

    /// <summary>The Side has done that once in this Weather cycle already (<see cref="MatchOrderKind.CallLevy"/>, <see cref="MatchOrderKind.CallAssembly"/>).</summary>
    AlreadyThisCycle = 748,

    /// <summary>No bed near enough is free for one of the wounded.</summary>
    NoFreeBed = 749,

    /// <summary>Nobody did the Side any harm lately that a court could judge.</summary>
    NobodyToSue = 785,

    /// <summary>The Side has nobody in the chair of a court.</summary>
    NobodyInTheChair = 786,

    /// <summary>It was used not long ago.</summary>
    StillResting = 787,

    /// <summary>The Side knows of no open Glade whose clock runs.</summary>
    NoDangerRuns = 788,

    /// <summary>Every Patent has an owner or is about to be sold.</summary>
    NoPatentLeft = 789,

    /// <summary>Half of that is worth nothing, or it takes patience: nobody gets it by breaking in.</summary>
    CannotBreakIn = 790,

    /// <summary>The Side keeps as many guardians as it can.</summary>
    KeepsEnough = 791,

    /// <summary>It goes only inside an emptied Glade of its danger, where nobody has built one yet.</summary>
    NeedsEmptiedGlade = 792,

    /// <summary>Only an answer in a Glade teaches how to build it.</summary>
    NeedsGladeLesson = 793,

    /// <summary>The building has no fire, or nobody needs one in this world.</summary>
    NoFireThere = 850,

    /// <summary>In this world it stands only on ground that something keeps free for it, such as the warm ground round a hot spring.</summary>
    NeedsItsGround = 851,

    /// <summary>Something is about to come down there.</summary>
    RingThere = 852,

    /// <summary>Another Side bought that Deposit before it came.</summary>
    BoughtByAnother = 853,

    /// <summary>It gives the same however it is taken: only some Deposits can be taken apart.</summary>
    NothingToTakeApart = 854,

    /// <summary>The building stands on ground that never closes, or stilts are of no use in this world.</summary>
    NeedsNoStilts = 855,

    /// <summary>It stands on stilts already.</summary>
    AlreadyOnStilts = 856,

    /// <summary>The ground there is closed now, or nearly always.</summary>
    GroundClosed = 857,

    /// <summary>From the Omen on nobody moves the gate of a channel.</summary>
    TooLateForGate = 858,

    /// <summary>It has all the patience there is.</summary>
    PatienceFull = 859,

    /// <summary>The island has too little left that holds it up, so it takes no new buildings (<see cref="Definitions.KeelRecord"/>).</summary>
    IslandLeans = 880,

    /// <summary>An HQ never goes on an island that can fall.</summary>
    HqNeedsFirmGround = 881,
}

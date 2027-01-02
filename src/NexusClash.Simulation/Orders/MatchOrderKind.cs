namespace NexusClash.Simulation.Orders;

/// <summary>What a <see cref="MatchOrder"/> tells its Side's Units or buildings to do. Stored in Replays and sent over LAN, in two bytes: append only.</summary>
public enum MatchOrderKind : ushort
{
    Move = 1,
    AssignWorker = 2,
    Build = 3,
    DeliverCargo = 4,
    Attack = 5,
    Rearm = 6,
    PlaceBuilding = 7,
    EnqueueUnit = 8,
    CancelWaitingUnit = 9,
    PauseProductionBuilding = 10,
    PauseAutomaticFactory = 11,
    Surrender = 12,
    Deconstruct = 13,
    CancelDeconstruct = 14,
    Demolish = 15,
    AttackMove = 16,
    SetAutoRearm = 17,

    // The debug menu's tools: orders so a Replay records them; the game gives them only without LAN.
    DebugSpawnUnit = 18,
    DebugExploreMap = 19,
    DebugAddGoods = 20,
    DebugDestroy = 21,

    /// <summary>Units walk to a building and become another Unit there.</summary>
    Retrain = 22,

    /// <summary>Units walk to a building and work inside it until they are let out. A hurt Hero goes into its Hero building with it, to heal.</summary>
    Crew = 23,

    /// <summary>The Units named come out of a building they crew, or the Hero out of its Hero building; everyone when none are named.</summary>
    ReleaseCrew = 24,

    /// <summary>A Hero uses the ability in the slot named: on itself, at a point or on a building.</summary>
    CastAbility = 25,

    /// <summary>A Hero building brings its Side's dead Hero back at once, for what that costs now.</summary>
    ReviveHero = 26,

    /// <summary>Workers carry a Pile off to the buildings of their Side that take its Good.</summary>
    GatherPile = 27,

    /// <summary>A building's Crank goes on (Value 1) or off (0).</summary>
    SetCranked = 28,

    /// <summary>The Side takes one of the choices its Faction's rule offers it, such as an Oath to swear.</summary>
    Choose = 29,

    /// <summary>Units take Goods from an enemy building and bring them home, again and again.</summary>
    Steal = 30,

    /// <summary>A building takes a Good to bring its next Unit sooner by itself (Value 1) or not (0).</summary>
    SetPaidArrivals = 31,

    /// <summary>A factory gets ready for another of its recipes, which loses the cycle it is on.</summary>
    SwitchRecipe = 32,

    /// <summary>The Side buys an amount of a Good at the Exchange, all of it or nothing.</summary>
    BuyGood = 33,

    /// <summary>The Side sells an amount of a Good at the Exchange, all of it or nothing.</summary>
    SellGood = 34,

    /// <summary>The Side sells a Good by itself from now on: whatever it has over an amount, while the price is above the Order's.</summary>
    SetSellLine = 35,

    /// <summary>The Side buys a Good by itself from now on: up to an amount, while the price is below the Order's.</summary>
    SetBuyLine = 36,

    /// <summary>The Side no longer sells a Good by itself.</summary>
    ClearSellLine = 37,

    /// <summary>The Side no longer buys a Good by itself.</summary>
    ClearBuyLine = 38,

    /// <summary>A Worker walks to a place and stakes it for a building, which it starts at once when its Side can pay.</summary>
    SetStake = 40,

    /// <summary>A Worker walks to a stake and pulls it out: its own Side's, or anyone's once it has expired.</summary>
    PullStake = 41,

    /// <summary>The Side raises its next Charter at the HQ, for more Claims.</summary>
    RaiseCharter = 42,

    /// <summary>The Side offers one of its buildings for sale with its Claim, changes the price, or takes it off sale.</summary>
    OfferBuilding = 43,

    /// <summary>The Side buys a building another one offers.</summary>
    BuyBuilding = 44,

    /// <summary>The Side agrees that a Good goes over the fence from one building to the one beside it: an offer, or the yes to one.</summary>
    AgreeFence = 50,

    /// <summary>The Side ends a trade over the fence, turns an offer of one down, or takes its own back.</summary>
    EndFence = 51,

    /// <summary>The Side makes one of its buildings Bigger.</summary>
    MakeBigger = 52,

    /// <summary>The Side signs an open contract on the board.</summary>
    SignContract = 60,

    /// <summary>The Side hands over all the Goods its contract asks for.</summary>
    DeliverContract = 61,

    /// <summary>Units walk to a place where there is something to be had and wait their turn there, first come first served.</summary>
    JoinRace = 62,

    /// <summary>A Side with a Broker's Office borrows a Good from the Exchange for a deposit.</summary>
    BorrowGood = 63,

    /// <summary>The Side brings back what it borrowed, before it is due.</summary>
    ReturnLoan = 64,

    /// <summary>A Side with a Broker's Office reads the lines of a rival.</summary>
    WatchRival = 65,

    /// <summary>The Side buys a Share of a Side, open or from whoever holds it, for no more than the price it names.</summary>
    BuyShare = 70,

    /// <summary>The Side puts a Share it holds back on the open pile, for no less than the price it names.</summary>
    SellShare = 71,

    /// <summary>The Side sends a Good to a partner on its Team, for free.</summary>
    SendGoods = 90,

    /// <summary>The Side sends Credits to a partner on its Team, who gets them less a fee.</summary>
    SendCredits = 91,

    /// <summary>The Side buys a Scheme off the stall of the Back Market.</summary>
    BuyScheme = 100,

    /// <summary>The Side uses up a Scheme it holds on a target.</summary>
    PlayScheme = 101,

    /// <summary>The Side looks into a Tell it found: everyone reads who sent the Scheme.</summary>
    ExposeScheme = 102,

    /// <summary>The Side pays to end at once what a Scheme does to one of its buildings.</summary>
    BuyOffScheme = 103,

    /// <summary>The Side looks into a piece of news on the ticker: when a Scheme spread it, everyone reads who did.</summary>
    LookIntoNews = 110,

    /// <summary>The Side lets everybody read its Stockpile for a while, which ends a Scheme that lives on what they believe of it.</summary>
    OpenBooks = 111,

    /// <summary>The Side bids for the lot under the hammer, for the price it names.</summary>
    Bid = 130,

    /// <summary>The Side offers a rival a licence for its Patent, for a price each time.</summary>
    OfferLicence = 131,

    /// <summary>The Side takes a licence it was offered.</summary>
    TakeLicence = 132,

    /// <summary>The Side ends a licence it gave or has, takes its offer back, or turns one down.</summary>
    EndLicence = 133,

    /// <summary>The Side folds one of its buildings and moves it to another place, which a card has to let it do.</summary>
    MoveBuilding = 140,

    /// <summary>The Side names a Good for a card of its own that asks for one.</summary>
    NameGood = 141,

    /// <summary>The Side chooses one of its buildings for a card of its own that asks for some, or takes the choice back.</summary>
    ChooseBuilding = 142,

    /// <summary>The Side pays to read in the forecast how strong the coming shock will be.</summary>
    ReadForecast = 150,

    /// <summary>The Side covers one of its buildings with a Good it has, so that it works through the shock.</summary>
    CoverBuilding = 151,

    /// <summary>Workers fetch Goods at one of their Side's buildings and bring them to another, trip by trip, until there is no more to bring.</summary>
    Carry = 160,

    /// <summary>A building keeps more or less in its trays (<see cref="Goods.TraySize"/> in Value).</summary>
    SetTraySize = 161,

    /// <summary>How many Workers haul for an HQ or a Depot, in Value.</summary>
    SetHaulers = 165,

    /// <summary>A building of the Side gets every Good first (Value 1), in place of the one that did, or no longer does (0).</summary>
    SetFirstCall = 166,

    /// <summary>The Side draws a road from one cell to another and pays for it; Workers named with it go and lay it.</summary>
    PlaceRoad = 172,

    /// <summary>The Side tears up the roads from one cell to another, and takes back what it planned there.</summary>
    TearUpRoad = 173,

    /// <summary>Workers lay and tear up the roads their Side has planned, from the named cell on.</summary>
    WorkOnRoads = 174,

    /// <summary>Units clear the piece of a fill in Target, or those in an area (<see cref="MatchOrder.Area"/>), from what they can reach inwards.</summary>
    Clear = 175,

    /// <summary>The Side draws a line: its Carts bring a Good from one of its HQs and Depots (Target) to another (Value).</summary>
    DrawLine = 185,

    /// <summary>How many Carts the Side wants on a line, in Value.</summary>
    SetLineCarts = 186,

    /// <summary>What the Carts of a line bring back; without a Good they come back empty.</summary>
    SetLineReturn = 187,

    /// <summary>The Side takes a line away. Its Carts bring in what is on them and are free.</summary>
    RemoveLine = 188,

    /// <summary>A Depot of the Side is at the front (Value 1), so its haulers fill it with what fighters need first, or no longer is (0).</summary>
    SetFront = 221,

    /// <summary>How much of a Good an HQ or a Depot keeps: Carts take only what is over that.</summary>
    SetKeep = 189,

    /// <summary>Which way goes first over a crossing (<see cref="MatchOrder.RightOfWay"/>), or neither.</summary>
    SetRightOfWay = 190,

    /// <summary>How many more Carts a Cart Yard is to make, in Value.</summary>
    SetCartQueue = 191,

    /// <summary>The nearest of the named Workers pulls a Cart of its Side, in place of whoever does.</summary>
    PullCart = 192,

    /// <summary>What the Carts of a line bring there. What is on them already goes to the nearest Depot with room.</summary>
    SetLineGood = 193,

    /// <summary>The Side puts a building on one of the three circuits of its network.</summary>
    SetCircuit = 205,

    /// <summary>Workers turn the wheel of a Generator whose fire went out.</summary>
    StartGenerator = 206,

    /// <summary>Whether the Units go to charge by themselves when their battery is low, in Value.</summary>
    SetAutoCharge = 229,

    /// <summary>The Units go to charge now, at a building of their Side or where it is done soonest without one.</summary>
    GoCharge = 230,

    /// <summary>The Units go on until their job is done, however low their battery is.</summary>
    GoOn = 231,

    /// <summary>The nearest of the Units with enough charge gives a Unit of its Team a little.</summary>
    GiveCharge = 232,

    /// <summary>The nearest of the Units pushes a flat one off the road.</summary>
    PushAside = 233,

    /// <summary>Two of the Units carry a flat one of an enemy home.</summary>
    CarryOff = 234,

    /// <summary>The crew of a building works a long shift (Value 1), or no longer does (0).</summary>
    SetLongShift = 236,

    /// <summary>A factory keeps Tools in its In-tray and works faster with them (Value 1), or no longer does (0).</summary>
    SetTools = 237,

    /// <summary>A factory is made Cleaner, in place of <see cref="MakeBigger"/>.</summary>
    MakeCleaner = 238,

    /// <summary>The Side puts the Bill of its next Tier on its main HQ. Haulers bring what it asks for.</summary>
    StartUpgrade = 300,

    /// <summary>The Side calls the upgrade of its HQ off before that closes. What was brought goes back into its stores.</summary>
    CancelUpgrade = 301,

    /// <summary>What the Side pays a line of the next Bill with: the line's number in Value, and one of its Goods. It may choose before it starts and until the HQ closes.</summary>
    ChooseBillLine = 302,

    /// <summary>The Goods to make a home more than it is are brought there, and then it is built: the <see cref="Buildings.UpgradeKind"/> in Value.</summary>
    UpgradeHome = 310,

    /// <summary>The Side calls the upgrade of a home off before everything for it is there. What was brought goes back.</summary>
    CancelHomeUpgrade = 311,

    /// <summary>The Side rings its bell: everyone who isn't in a crew goes to the nearest free place inside. From its Omen until the Storm is over.</summary>
    RingBell = 320,

    /// <summary>The Side sounds the all-clear before the Storm is over: everyone goes back to what they did.</summary>
    SoundAllClear = 321,

    /// <summary>These Units go into building Target until the Storm is over. The nearest get its free places.</summary>
    TakeShelter = 322,

    /// <summary>A Commons gets a row for the comfort in Definition on its shelf (Value 1), or loses it (0). Haulers bring what a row takes.</summary>
    SetShelf = 340,

    /// <summary>A Commons locks its door, so that no rival sees the shelf (Value 1), or opens it again (0).</summary>
    LockCommons = 341,

    /// <summary>The Side has what those who walked out ask for brought to its main HQ (Value 1), or no longer does (0).</summary>
    AnswerWish = 342,

    /// <summary>In building Target the remedy goes to fighters first, or with Value 1 to Workers.</summary>
    SetTreatFirst = 360,

    /// <summary>The lamp of Watchtower Target is lit from now on, or with Value 0 put out.</summary>
    LightLamp = 361,

    /// <summary>Road Gate Target stays open for everybody from now on, or with Value 0 is shut for enemies while somebody is in it.</summary>
    HoldGate = 362,

    /// <summary>The Side makes the offer in <see cref="MatchOrder.Offer"/> to another.</summary>
    MakeOffer = 370,

    /// <summary>The Side takes back the open offer in Target that it made.</summary>
    WithdrawOffer = 371,

    /// <summary>The Side says yes to the offer in Target. It stands as it is, or not at all.</summary>
    AcceptOffer = 372,

    /// <summary>The Side says no to the offer in Target.</summary>
    RefuseOffer = 373,

    /// <summary>The Side calls the deal in Target off, or gives the places of a lodging back. Goods already there go back to whose they are.</summary>
    EndDeal = 374,

    /// <summary>The Side takes no offers from the Side in Value any more, or does again.</summary>
    MuteOffers = 375,

    /// <summary>The Side has its power on from now on, or with Value 0 nowhere, where Storms overload what runs.</summary>
    SwitchPower = 385,

    /// <summary>The Units bring the Good in Definition to the open Map event in Target, trip after trip.</summary>
    DeliverToEvent = 450,

    /// <summary>The Units go to spot Value of the open Map event in Target and stay there.</summary>
    AttendEvent = 500,

    /// <summary>The Side buys one of the Claims that a Map event left on sale.</summary>
    BuyClaim = 501,

    /// <summary>The Side offers the Price at the open Map event in Target: what it would pay, or what it would do the job for. 0 takes its offer back where that is allowed.</summary>
    BidAtEvent = 502,

    /// <summary>The Units carry home what there is at spot Value of the open Map event in Target, trip after trip.</summary>
    FetchFromEvent = 503,

    /// <summary>The Workers open the Glade in Target from its edge nearest Point, by the way in Definition, with a lane as many cells wide as Value.</summary>
    OpenGlade = 455,

    /// <summary>A Worker listens at the edge of the Glade in Target for its second sign, or with Value 1 brings what names the inside exactly.</summary>
    ListenAtGlade = 456,

    /// <summary>The Camp in Target works for the Choice in Definition, or the Survey party whose turn it is at the Glade in Target takes it.</summary>
    ChooseInGlade = 457,

    /// <summary>A Worker goes to the called Glade in Target with Value of the Good in Definition on its cart. What the Side lacks of it is bought at today's price.</summary>
    SendSurvey = 458,

    /// <summary>A building studies the technology in Definition from now on. What it studied before keeps its Knowledge and comes next.</summary>
    Study = 400,

    /// <summary>The technology in Definition goes to the end of the Side's queue.</summary>
    QueueStudy = 401,

    /// <summary>The technology in Definition leaves the queue.</summary>
    UnqueueStudy = 402,

    /// <summary>The technology in Definition goes to place Value of the queue, 0 for the front.</summary>
    MoveStudy = 403,

    /// <summary>A building stops with the technology in Definition, or without one with all it studies. That keeps its Knowledge.</summary>
    StopStudy = 404,

    /// <summary>Building Target shares one crew with the building in Value, or with 0 has its own again. For the end of a Link, joins it to the end in Value.</summary>
    ShareCrew = 408,

    /// <summary>The wheel of building Target is locked with Value 1 and turns with 0.</summary>
    LockDrive = 409,

    /// <summary>The pressure of building Target goes into the red with Value 1 and into the green with 0.</summary>
    SetPressure = 410,

    /// <summary>The post Target holds the Good in Definition with Value 1, and no longer with 0. The end of a pipe lets that Good through.</summary>
    StockShelf = 411,

    /// <summary>The Carts of line Target leave together every Value seconds, or with 0 each as soon as it can.</summary>
    SetConvoy = 412,

    /// <summary>Units walk along with the convoy of line or Cart Target, and fight whoever comes near.</summary>
    EscortConvoy = 413,

    /// <summary>For a while everybody who carries, pulls or has nothing to do serves building Target alone.</summary>
    Rush = 414,

    /// <summary>The Side gives its people the rations of step Value.</summary>
    ChooseRations = 415,

    /// <summary>People dig a cellar under building Target.</summary>
    DigCellar = 416,

    /// <summary>Units go to catcher Target and empty it by hand; without any the nearest Worker with nothing to do goes (<see cref="Definitions.CatcherRecord"/>).</summary>
    EmptyCatcher = 417,

    /// <summary>The crew of building Target digs the buried Deposit open that it heard in square Value (<see cref="Matches.BuriedDeposit.Cell"/>).</summary>
    DigUp = 418,

    /// <summary>The Side calls its Workers to arms for a while.</summary>
    CallLevy = 419,

    /// <summary>Fighters have a post at building Target from now on; without any named the nearest with nothing to do has it.</summary>
    TakePost = 420,

    /// <summary>Fighters have no post any more: those named, or else the last one that got one at building Target.</summary>
    LeavePost = 421,

    /// <summary>Those who study in building Target copy the paper on the technology in Definition, or without one stop copying.</summary>
    CopyPaper = 422,

    /// <summary>The dome of Observatory Target opens with Value 1 and shuts with 0.</summary>
    SetDome = 423,

    /// <summary>Testing Range Target tests the Good in Definition from now on.</summary>
    SetTest = 424,

    /// <summary>The crew of Field Laboratory Target packs it, carries it to Placement and sets it up there.</summary>
    MoveLaboratory = 425,

    /// <summary>The workshop Target is the Master's of its type with Value 1, and no longer with 0.</summary>
    NameMaster = 430,

    /// <summary>A Worker shuts the open gate in the Cover of the Glade in Target, from the side it is on.</summary>
    ShutGladeGate = 470,

    /// <summary>One of the Units carries the thing in Target, which came out of a Glade, to the building with the id in Value, or home for 0.</summary>
    CarryBurden = 475,

    /// <summary>Uses the thing in Target, which lies at the Side's own building, for the Goods in it.</summary>
    UseBurden = 476,

    /// <summary>The fighters give the answer in Definition in the Glade in Target, which takes force.</summary>
    ForceGlade = 477,

    /// <summary>Machine Target does to the next Storm what lever Value says (<see cref="Weather.WeatherLever"/>).</summary>
    PullLever = 434,

    /// <summary>Workers carry the wounded Unit Target to a bed, and then those near it. Without any named the nearest with nothing to do goes; without Target one for each that nobody is after.</summary>
    FetchWounded = 435,

    /// <summary>The Side pays for an ear in rival building Target from now on.</summary>
    BuyEar = 438,

    /// <summary>The Side pays no longer for its ear in building Target.</summary>
    EndEar = 439,

    /// <summary>Building Target is looked through for the ears of others.</summary>
    SearchForEars = 440,

    /// <summary>The ear in building Target that the Side in Value has there says what Value and Definition name (<see cref="MatchOrder.Story"/>).</summary>
    TellEar = 441,

    /// <summary>Units take enemy Cart Target, and whoever has it first drives it home.</summary>
    TakeCart = 442,

    /// <summary>Market Post Target is a port for all from now on (Value 1), or no more (0).</summary>
    SetPort = 443,

    /// <summary>At Target the Side calls all to a vote on law Definition, against the Side in Value (as its number and one; 0 for none).</summary>
    CallAssembly = 444,

    /// <summary>The Side votes on what is open: Value 1 for yes, 0 for no.</summary>
    Vote = 445,

    /// <summary>Second HQ Target becomes a colony, where the closed technology Definition is open; null for none.</summary>
    FoundColony = 446,

    /// <summary>The Side uses the Relic in Target that works for it: at Point, or on the Good in Definition, as the Relic asks for.</summary>
    UseRelic = 485,

    /// <summary>The Relic in Target, which sits in the Side's own building, is for sale from now on, for Value 1, or no longer, for 0.</summary>
    OfferRelic = 486,

    /// <summary>The Side buys the Relic in Target, which is for sale, for what such a one costs.</summary>
    BuyRelic = 487,

    /// <summary>Whoever sits in the chair of a court for the Side forbids all attacks on the Map for a while.</summary>
    CallTruce = 488,

    /// <summary>The guardian of a Glade whose Unit id is Value, which the Side keeps, holds building Target from now on.</summary>
    PostGuardian = 489,

    /// <summary>One of the Workers wraps the Relic in Target, which sits in a rival's building, in Cloth from the Side's HQ, so that it keeps still. In a building of its own Side one looks at it, and takes off what is round it.</summary>
    WrapRelic = 490,

    /// <summary>Value Carts of the Side bring the Good in Definition to the Map event in Target, as long as it takes any; 0 calls them off.</summary>
    CartsToEvent = 515,

    /// <summary>The Side gives answer Value at the open Map event in Target: a lever, a promise, the bell, a purchase. Some answers are about Point.</summary>
    ChooseAtEvent = 516,

    /// <summary>The one Worker takes Value of the Good in Definition to the people in Target, and stays there as an envoy.</summary>
    SendEnvoy = 530,

    /// <summary>The envoy at the people in Target asks for the favour that Value says (<see cref="Peoples.FavourAsk"/>).</summary>
    AskFavour = 531,

    /// <summary>The fire of the building in Target burns double in a Storm (Value 1), or stays low then and warms less ground (0).</summary>
    SetHearth = 550,

    /// <summary>Units take the Deposit in Target apart with care, for all it holds and what is inside, and bring every load home. Clearing it instead tears it.</summary>
    TakeApart = 551,

    /// <summary>The building in Target is put on stilts, which cost Goods and close it for a while, so that it works on when its ground closes.</summary>
    PutOnStilts = 552,

    /// <summary>Units go to the gate of a channel at <see cref="MatchOrder.Point"/> and shut it, or open one that is shut (<see cref="Definitions.GroundGatesRecord"/>).</summary>
    MoveGate = 553,

    /// <summary>The Side gives what it lives on some of the Good in Definition (<see cref="Definitions.PatienceCare"/>).</summary>
    GivePatience = 554,
}

/// <summary>
/// Where in the simulation an order was applied (ADR 0009): between ticks (a player's or a Guest's
/// order) or in a tick's Bot step (a Bot's order). Stored in Replays: append only.
/// </summary>
public enum MatchOrderPhase : byte
{
    BetweenTicks = 0,
    Bots = 1,
}

/// <summary>Questions about a <see cref="MatchOrderKind"/>.</summary>
public static class MatchOrderKinds
{
    /// <summary>True for an Order that names a price, which only then is saved, sent and hashed with it.</summary>
    public static bool HasPrice(this MatchOrderKind kind) => kind is MatchOrderKind.SetSellLine or MatchOrderKind.SetBuyLine
        or MatchOrderKind.BuyGood or MatchOrderKind.SellGood or MatchOrderKind.BuyShare or MatchOrderKind.SellShare or MatchOrderKind.SendCredits
        or MatchOrderKind.Bid or MatchOrderKind.OfferLicence or MatchOrderKind.TakeLicence or MatchOrderKind.BidAtEvent;

    /// <summary>True for an Order with <see cref="MatchOrder.Offer"/>, which only then is saved, sent and hashed with it.</summary>
    public static bool HasOffer(this MatchOrderKind kind) => kind is MatchOrderKind.MakeOffer;

    /// <summary>True for the debug menu's orders, which the game gives only when no human Guest plays.</summary>
    public static bool IsDebug(this MatchOrderKind kind) =>
        kind is MatchOrderKind.DebugSpawnUnit or MatchOrderKind.DebugExploreMap or MatchOrderKind.DebugAddGoods
            or MatchOrderKind.DebugDestroy;
}

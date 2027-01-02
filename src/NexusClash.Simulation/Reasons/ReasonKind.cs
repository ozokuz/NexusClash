namespace NexusClash.Simulation.Reasons;

/// <summary>
/// What one step of a <see cref="Standstill"/> says. Sent over LAN as a number that a Guest reads without knowing every one of them: append only.
/// Each ticket that adds reasons starts at the next free ten.
/// </summary>
public enum ReasonKind : ushort
{
    /// <summary>It lacks <see cref="ReasonStep.Amount"/> of the Good for its next batch, Unit or shot.</summary>
    LacksGood = 1,

    /// <summary>Nobody works at the Construction site.</summary>
    NobodyBuilds = 2,

    /// <summary>It is broken until it has its HP back.</summary>
    Broken = 3,

    /// <summary>It gets ready for another recipe for <see cref="ReasonStep.Amount"/> more seconds.</summary>
    SwitchesRecipe = 4,

    /// <summary>It is closed while it is made Bigger.</summary>
    Closed = 5,

    /// <summary>The player paused it.</summary>
    Paused = 6,

    /// <summary>Nobody is inside; <see cref="ReasonStep.Amount"/> are on their way.</summary>
    NoCrew = 7,

    /// <summary>A Hero's ability makes it rest.</summary>
    Rests = 8,

    /// <summary>Its Out-tray has no room for more of the Good, of which <see cref="ReasonStep.Amount"/> lie there.</summary>
    OutTrayFull = 9,

    /// <summary>The Side has all the Units it may have.</summary>
    UnitCapReached = 10,

    /// <summary>No Worker gathers for the Station.</summary>
    NobodyGathers = 11,

    /// <summary>The Team knows no Deposit with anything left for the Station.</summary>
    NoDepositLeft = 12,

    /// <summary>Nobody is idle who could be sent there.</summary>
    NobodyIdle = 13,

    /// <summary><see cref="ReasonStep.Amount"/> of the Good are on their way there.</summary>
    OnItsWay = 20,

    /// <summary><see cref="ReasonStep.Amount"/> of the Good lie there, free to be fetched.</summary>
    LiesAt = 21,

    /// <summary>It works, and makes the Good.</summary>
    BeingMade = 22,

    /// <summary>It would make the Good, and stands still itself: the next step says why.</summary>
    MadeAt = 23,

    /// <summary>No Station of the Side is for the Good. The step is at the nearest Deposit of it that the Team knows, or at none.</summary>
    NoStation = 24,

    /// <summary>No building of the Side makes the Good.</summary>
    NobodyMakes = 25,

    /// <summary>What it waits for waits for it: a step in this chain comes round again.</summary>
    WaitsInACircle = 26,

    /// <summary>Somebody is on the way to fetch <see cref="ReasonStep.Amount"/> of the Good there.</summary>
    BeingFetched = 30,

    /// <summary>It stands in no Depot's circle.</summary>
    InNoCircle = 31,

    /// <summary>The Good lies in the circle of one Depot and is needed in that of the <see cref="ReasonStep.Other"/>.</summary>
    BetweenCircles = 32,

    /// <summary>The Depot is full: <see cref="ReasonStep.Amount"/> of <see cref="ReasonStep.OutOf"/>.</summary>
    DepotFull = 33,

    /// <summary>The Depot has its number of haulers set to none.</summary>
    NoHaulersWanted = 34,

    /// <summary>The Depot wants <see cref="ReasonStep.Amount"/> haulers and has none: no Worker near it is idle.</summary>
    NoHaulers = 35,

    /// <summary>Haulers found no way to it.</summary>
    NoWayThere = 36,

    /// <summary>All <see cref="ReasonStep.Amount"/> haulers of the Depot carry something else, to the <see cref="ReasonStep.Other"/> if they all go to one place.</summary>
    HaulersBusy = 37,

    /// <summary>Haulers wait until there is a whole load for a tray that is half full.</summary>
    WaitsForLoad = 38,

    /// <summary>A free hauler of the Depot takes it next.</summary>
    HaulerComes = 39,

    /// <summary>No road joins it with <see cref="ReasonStep.Other"/>, and its Side carries on roads only.</summary>
    NoRoad = 40,

    /// <summary>The Depot has <see cref="ReasonStep.Amount"/> of the Good and keeps the rest of its room for others.</summary>
    EnoughThere = 42,

    /// <summary>The Depot is at the front and keeps its room for what fighters need: what may lie there beside that has its whole share, <see cref="ReasonStep.Amount"/> of <see cref="ReasonStep.OutOf"/>.</summary>
    FrontShareFull = 43,

    /// <summary>Carts stand and wait at the crossing at <see cref="ReasonStep.Place"/>, by <see cref="ReasonStep.Other"/>.</summary>
    CrossingJammed = 50,

    /// <summary>The line from it to <see cref="ReasonStep.Other"/> has no Cart.</summary>
    LineWithoutCarts = 51,

    /// <summary>Nobody pulls the Cart at <see cref="ReasonStep.Place"/>.</summary>
    CartWithoutPuller = 52,

    /// <summary>The Cart at <see cref="ReasonStep.Place"/> is broken.</summary>
    CartBroken = 53,

    /// <summary>A Cart that can't drive on blocks the road at <see cref="ReasonStep.Place"/>.</summary>
    CartInTheWay = 54,

    /// <summary>The Depot keeps its last <see cref="ReasonStep.Amount"/> of the Good, so the line to <see cref="ReasonStep.Other"/> gets none.</summary>
    KeepReached = 55,

    /// <summary>A Cart is about to bring it.</summary>
    CartComes = 56,

    /// <summary>The Good goes by the line from this Depot to <see cref="ReasonStep.Other"/>, but it isn't at the Depot yet.</summary>
    GoesByLine = 57,

    /// <summary>The Cart at <see cref="ReasonStep.Place"/> finds no road to where it has to go.</summary>
    CartFindsNoRoad = 58,

    /// <summary>It does nothing without power and gets none: the next step says why.</summary>
    NoPower = 60,

    /// <summary>It stands near no Pylon that works.</summary>
    NoPylonNear = 61,

    /// <summary>There is too little power, and none is left for its circuit, <see cref="ReasonStep.Amount"/> (<see cref="Power.PowerCircuit"/>).</summary>
    CircuitIsOff = 62,

    /// <summary>The Generator that should feed it doesn't run: the next step says why.</summary>
    GeneratorStopped = 63,

    /// <summary>Its part of the network has no Generator, and hangs on none of those that run, such as <see cref="ReasonStep.Other"/>.</summary>
    CutFromGenerator = 64,

    /// <summary>The Side has no Generator that feeds it.</summary>
    NoGenerator = 65,

    /// <summary>The fire of the Generator went out: <see cref="ReasonStep.OutOf"/> Workers have to turn its wheel, and <see cref="ReasonStep.Amount"/> are there or on their way.</summary>
    NeedsColdStart = 66,

    /// <summary>It works at <see cref="ReasonStep.Amount"/> percent, as there is too little power for its circuit, <see cref="ReasonStep.OutOf"/>.</summary>
    Brownout = 67,

    /// <summary>A flat Robot lies on the road at <see cref="ReasonStep.Place"/>, and Carts wait behind it.</summary>
    RobotInTheWay = 70,

    /// <summary>Nobody comes, as <see cref="ReasonStep.Amount"/> of its <see cref="ReasonStep.OutOf"/> Workers are flat.</summary>
    RobotsFlat = 71,

    /// <summary>Nobody comes now, as <see cref="ReasonStep.Amount"/> of its <see cref="ReasonStep.OutOf"/> Workers charge or wait for it.</summary>
    RobotsCharge = 72,

    /// <summary>The Depot keeps no more waste: it has <see cref="ReasonStep.Amount"/>, and lets in <see cref="ReasonStep.OutOf"/>. Nobody uses the Good fast enough, and no heap has room for it.</summary>
    WasteUnwanted = 80,

    /// <summary>Everybody inside rests after a long shift; the first of them is done in <see cref="ReasonStep.Amount"/> seconds.</summary>
    CrewRests = 81,

    /// <summary>It works without the Good its player wants it to use, as none is there.</summary>
    NoTools = 82,

    /// <summary>The Bill on the HQ still lacks <see cref="ReasonStep.Amount"/> of the Good.</summary>
    BillLacks = 90,

    /// <summary>What there is to eat lasts <see cref="ReasonStep.Amount"/> more seconds. Without any people work slower and nobody arrives.</summary>
    NoFood = 91,

    /// <summary>The haulers of the Depot, or the Cart at <see cref="ReasonStep.Place"/>, wait until the Storm has passed or the all-clear sounds.</summary>
    WaitsOutStorm = 92,

    /// <summary>The mood is low, so the crew starts late after the Storm: in <see cref="ReasonStep.Amount"/> seconds.</summary>
    CrewStartsLate = 94,

    /// <summary><see cref="ReasonStep.Amount"/> of <see cref="ReasonStep.OutOf"/> Units went without the Good that is used on them for too long. <see cref="ReasonStep.Other"/> is where they get it, none when no building does that.</summary>
    NoCare = 95,

    /// <summary>The player has switched off the power of all buildings, for a Storm that overloads what runs.</summary>
    SwitchedOff = 98,

    /// <summary>People could study there, but its player hasn't chosen a technology.</summary>
    NothingToStudy = 100,

    /// <summary>The crew it shares with <see cref="ReasonStep.Other"/> works there.</summary>
    CrewNextDoor = 102,

    /// <summary>A pit that nothing holds up, or a furnace that goes cold: without <see cref="ReasonStep.Good"/> it is lost in <see cref="ReasonStep.Amount"/> seconds.</summary>
    FallsIn = 103,

    /// <summary>People could look for samples there, but no strange place is near that nobody has been to.</summary>
    NoStrangePlace = 106,

    /// <summary><see cref="ReasonStep.Other"/> is badly damaged, and it was built after the same pattern. It may be this one itself.</summary>
    FaultyPattern = 107,

    /// <summary>What goes from it to <see cref="ReasonStep.Other"/> without a road brings the Good next: a hoist, a balloon or a pipe.</summary>
    LinkBrings = 120,

    /// <summary>The Good goes over that way, but it isn't at this end yet.</summary>
    GoesByLink = 121,

    /// <summary>Nobody chose the Good for the shelves that a hoist or a balloon serves.</summary>
    LinkLacksGood = 122,

    /// <summary>One of its ends isn't finished, or is closed.</summary>
    LinkEndClosed = 123,

    /// <summary>The balloon stays down until the Storm is over.</summary>
    BalloonGrounded = 124,

    /// <summary>The balloon was shot down, and the next one flies in <see cref="ReasonStep.Amount"/> seconds.</summary>
    BalloonShotDown = 125,

    /// <summary>The trench of the pipe is open for <see cref="ReasonStep.Amount"/> more seconds.</summary>
    PipeBeingDug = 126,

    /// <summary>Several Goods could flow there, and nobody chose one.</summary>
    PipeWithoutGood = 127,

    /// <summary>The ground under the building, or under the Cart at <see cref="ReasonStep.Place"/>, is closed for <see cref="ReasonStep.Amount"/> more seconds.</summary>
    GroundClosed = 128,

    /// <summary>Piece <see cref="ReasonStep.Subject"/> of a fill lies on the building: nobody gets in until somebody clears it or it moves on.</summary>
    Buried = 129,
}

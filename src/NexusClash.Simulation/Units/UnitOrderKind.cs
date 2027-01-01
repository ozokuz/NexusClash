namespace NexusClash.Simulation.Units;

/// <summary>The kinds of Order a Unit can hold in its queue; the numbers match the game's recorded order kinds.</summary>
public enum UnitOrderKind : byte
{
    Move = 1,
    AssignWorker = 2,
    Build = 3,
    DeliverCargo = 4,
    Attack = 5,
    Rearm = 6,
    AttackMove = 16,
    Retrain = 22,
    Crew = 23,
    GatherPile = 27,
    Steal = 30,
    Carry = 160,

    /// <summary>Goes on with the roads near the point. Nobody queues it: a Unit that has to charge remembers it.</summary>
    WorkOnRoads = 174,

    /// <summary>Clears the piece of a fill in the target, or those in the area.</summary>
    Clear = 175,

    /// <summary>Goes on bringing the Good to the Map event. Nobody queues it: a Unit that is called away remembers it.</summary>
    DeliverToEvent = 230,

    /// <summary>Goes on with the lane into the Glade whose front is nearest the point. Nobody queues it: a Unit that is called away remembers it.</summary>
    OpenGlade = 231,

    /// <summary>Listens at the Glade, or names what is inside with the Good. Nobody queues it: a Unit that is called away remembers it.</summary>
    ListenAtGlade = 232,

    /// <summary>Shuts the gate of the Glade, remembered in the same way.</summary>
    ShutGladeGate = 235,

    /// <summary>Goes on with an answer by force in the Glade. Nobody queues it either.</summary>
    ForceGlade = 236,

    /// <summary>Goes on carrying the thing out of a Glade. Nobody queues it either.</summary>
    CarryBurden = 237,

    /// <summary>Goes back to its spot at the Map event, remembered in the same way.</summary>
    AttendEvent = 242,

    /// <summary>Goes on carrying things home from the Map event, remembered in the same way.</summary>
    FetchFromEvent = 243,

    /// <summary>Goes on to a settlement as an envoy, with a gift of Spot of the Good. Nobody queues it: a Unit that is called away remembers it.</summary>
    SendEnvoy = 247,

    /// <summary>Takes one Deposit that came apart with care. The Order for it has a number of its own (<see cref="Orders.MatchOrderKind.TakeApart"/>).</summary>
    TakeApart = 255,
}

namespace NexusClash.Simulation.Goods;

/// <summary>Whether anybody hauls for a building, or why nobody does. Sent over LAN: append only.</summary>
public enum HaulingState
{
    /// <summary>An HQ or Depot has haulers for it.</summary>
    Served = 0,

    /// <summary>It stands in no circle.</summary>
    InNoCircle = 1,

    /// <summary>Its Side set the number of haulers of its HQ or Depot to none.</summary>
    NoHaulersWanted = 2,

    /// <summary>Its HQ or Depot wants haulers, and no Worker near it was idle.</summary>
    NoIdleWorkers = 3,

    /// <summary>A hauler found no way to it, and they try again in a while.</summary>
    NoWayThere = 4,

    /// <summary>Its Side's Faction carries on roads only, and none joins it to its HQ or Depot.</summary>
    NoRoad = 5,

    /// <summary>It needs nobody: it stands so close to a Common Store that it shares what is in there.</summary>
    Shares = 6,
}

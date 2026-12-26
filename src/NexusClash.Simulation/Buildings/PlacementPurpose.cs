namespace NexusClash.Simulation.Buildings;

/// <summary>What a placement check is asked for.</summary>
public enum PlacementPurpose
{
    /// <summary>A Construction site: everything counts, its cost and the Units in the way too.</summary>
    Site,

    /// <summary>A stake for a building: it costs a Claim and no Goods, and Units may stand on it.</summary>
    Stake,

    /// <summary>One cell for the placement overlay, for no building in particular.</summary>
    Cell,

    /// <summary>A new place for a building that stands already: it costs nothing, no limit counts, and Units may stand on it for now.</summary>
    Move,

    /// <summary>A place to carry a building to: the same, but the Side needs only to have seen the ground before.</summary>
    Carry,
}

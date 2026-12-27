namespace NexusClash.Simulation.Goods;

/// <summary>What a place that holds Goods is for. Sent over LAN and kept in Keyframes: append only.</summary>
public enum StoreRole
{
    /// <summary>What a building works from.</summary>
    InTray = 1,

    /// <summary>What a building made, or what the Workers of a Station brought in, until somebody takes it away.</summary>
    OutTray = 2,

    /// <summary>The store of an HQ or a Depot: any mix of Goods, up to its room.</summary>
    Depot = 3,

    /// <summary>What was brought to a Construction site towards its bill. Nobody carries it off again.</summary>
    Site = 4,

    /// <summary>A marked cell: waste of one kind at a time, up to its room, until somebody wants it.</summary>
    Heap = 5,

    /// <summary>No store: a crate on the ground, which is where a <see cref="Haul"/> may begin.</summary>
    Ground = 6,

    /// <summary>What was brought to an HQ towards the Bill of its next Tier. Nobody carries it off, but it comes back when the Side chooses otherwise.</summary>
    Bill = 7,

    /// <summary>A Granary: any food of its Side, up to its room. People eat from it, and haulers and Carts may take from it again.</summary>
    Larder = 8,

    /// <summary>The counter of a Market Post: what its Side has ready for the next round of a deal. Nobody carries it off, but it comes back when the deal is off.</summary>
    Counter = 9,

    /// <summary>What lies at a Market Post for guests, and only their Carts take it: what they brought until it changes hands, and what they got for it.</summary>
    Guests = 10,

    /// <summary>The shelf of a post by the road: some of a few Goods its player chose, until somebody carries them on or takes them.</summary>
    Shelf = 11,
}

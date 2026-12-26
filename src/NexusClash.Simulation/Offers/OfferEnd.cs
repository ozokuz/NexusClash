namespace NexusClash.Simulation.Offers;

/// <summary>What became of an open offer. Sent over LAN: append only.</summary>
public enum OfferEnd
{
    /// <summary>The one it was for said yes: a deal began.</summary>
    Accepted = 1,

    /// <summary>The one it was for said no.</summary>
    Refused = 2,

    /// <summary>Nobody answered in time.</summary>
    Lapsed = 3,

    /// <summary>Whoever made it took it back.</summary>
    Withdrawn = 4,

    /// <summary>Whoever made it can't keep it any more.</summary>
    CannotBeKept = 5,

    /// <summary>The Storm broke: places inside are for the Omen before it.</summary>
    StormBegan = 6,

    /// <summary>The one it was for takes no offers from that Side any more.</summary>
    Muted = 7,
}

/// <summary>Why a deal is over. Sent over LAN and kept in Keyframes: append only.</summary>
public enum DealEnd
{
    /// <summary>Each side got all it was promised.</summary>
    Kept = 1,

    /// <summary>One of the two called it off.</summary>
    CalledOff = 2,

    /// <summary>One of the two didn't have its Goods in time.</summary>
    GoodsMissing = 3,

    /// <summary>No Cart got through in time: no road, no Cart, nobody to pull one, or no room at the end.</summary>
    NoCartCame = 4,

    /// <summary>The Market Post or the last Depot it was about is gone, or belongs to somebody else.</summary>
    PlaceLost = 5,

    /// <summary>One of the two is out of the match.</summary>
    SideOut = 6,

    /// <summary>One of the two attacked or robbed what the other had on the way.</summary>
    Robbed = 7,

    /// <summary>Somebody else robbed the Market Post, which stops every deal there.</summary>
    PostRobbed = 8,

    /// <summary>The Storm broke before one of the two had kept its part of what one promised before it.</summary>
    Late = 9,
}

namespace NexusClash.Match;

/// <summary>Who holds a Seat in Match setup. The numeric values are saved and travel over LAN.</summary>
public enum SeatOccupant
{
    Host = 0,
    Guest = 1,
    Bot = 2
}

/// <summary>How Match setup and the Replays list name a <see cref="SeatOccupant"/>.</summary>
public static class SeatOccupants
{
    /// <summary>"Host", "Guest" or "Bot".</summary>
    public static string Name(SeatOccupant occupant) => occupant switch
    {
        SeatOccupant.Host => "Host",
        SeatOccupant.Guest => "Guest",
        _ => "Bot",
    };
}

/// <summary>How many Goods each side's Stockpile holds at the start.</summary>
public enum StartingResourcesLevel
{
    Meager = 0,
    Standard = 1,
    Plentiful = 2
}

/// <summary>How much Yield each Deposit holds.</summary>
public enum DepositYieldLevel
{
    Poor = 0,
    Standard = 1,
    Rich = 2
}

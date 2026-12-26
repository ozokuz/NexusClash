using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>How often Map events happen. Saved and sent: append only.</summary>
public enum EventPace
{
    Normal = 0,
    Off = 1,
    Rare = 2,
    Restless = 3,
}

/// <summary>How much more than usual the prizes of Map events are worth. Saved and sent: append only.</summary>
public enum EventPrizes
{
    Normal = 0,
    Small = 1,
    Large = 2,
}

/// <summary>What neutral peoples are to a match. As Renown comes from their flags, it can't win a match without them. Saved and sent: append only.</summary>
public enum PeoplesChoice
{
    /// <summary>They live on the Map, and a Side can win by Renown.</summary>
    RenownWins = 0,

    /// <summary>They live on the Map, and Renown is only fame.</summary>
    LiveHere = 1,

    /// <summary>There are none. Map and match are then as in a mode without any.</summary>
    None = 2,
}

/// <summary>
/// What a Host changes about the Map events of a Match mode for one match. <see cref="Apply"/> puts it in the mode's own rules before the match is made, so the match, its Bots and every Guest go by it without knowing.
/// The Event seed isn't here, as that is a secret until the match is over.
/// </summary>
public sealed record MapEventSettings
{
    public EventPace Pace { get; init; }

    public EventPrizes Prizes { get; init; }

    /// <summary>True when nobody hears of an event before its Call.</summary>
    public bool IsCallOnly { get; init; }

    public PeoplesChoice Peoples { get; init; }

    /// <summary>True when a match can be played with these; what comes over LAN or from a file may not be.</summary>
    public bool IsSound => Enum.IsDefined(Pace) && Enum.IsDefined(Prizes) && Enum.IsDefined(Peoples);

    /// <summary><paramref name="mode"/> as it is played with these settings; the same one when it has no Map events.</summary>
    public MatchModeRecord Apply(MatchModeRecord mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        if (mode.Events is not MapEventsRecord events || this == new MapEventSettings())
        {
            return mode;
        }

        if (Pace == EventPace.Off)
        {
            return mode with { Events = null };
        }

        int prize = Prizes switch
        {
            EventPrizes.Small => events.SmallPrizePerMille,
            EventPrizes.Large => events.LargePrizePerMille,
            _ => 1000,
        };
        return mode with
        {
            Events = events with
            {
                Times = Pace switch
                {
                    EventPace.Rare => events.RareTimes,
                    EventPace.Restless => events.RestlessTimes,
                    _ => events.Times,
                },
                IsCallOnly = IsCallOnly,
                Peoples = Peoples switch
                {
                    PeoplesChoice.None => null,
                    PeoplesChoice.LiveHere when events.Peoples is PeoplesRecord peoples => peoples with { Victory = null },
                    _ => events.Peoples,
                },
                Catalogue = [.. System.Linq.Enumerable.Select(events.Catalogue, each => each.WithPrize(prize))],
            },
        };
    }
}

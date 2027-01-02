namespace NexusClash.App;

/// <summary>Sound effect cue identifiers played and rate-limited by <see cref="NexusClashAudio"/>.</summary>
public enum AudioCue
{
    UiClick = 0,
    Gather = 1,
    Build = 2,
    Shoot = 3,
    Hit = 4,
    Victory = 5,
    Defeat = 6,
    /// <summary>Short low buzz for any refused action; at most once every 0.3 s.</summary>
    Error = 7,
    /// <summary>Two-tone chime for "HQ under attack"; at most once every 10 s.</summary>
    Alert = 8,
    /// <summary>Coins, for Goods the player sold by hand or delivered on a contract.</summary>
    Sale = 9,
    /// <summary>Somebody bought a Share of the player's Side, or took one from it.</summary>
    ShareBought = 10,
    /// <summary>A Final Call starts, the Closing Bell is near or rings, or the player's HQ closes for its next Tier.</summary>
    Bell = 11,
    /// <summary>A Side was bought out.</summary>
    Buyout = 12,
    /// <summary>A Scheme hits something of the player's.</summary>
    Scheme = 13,
    /// <summary>Somebody found out who was behind a Scheme.</summary>
    Exposed = 14,
    /// <summary>An auction begins, or a lot is sold.</summary>
    Gavel = 15,
    /// <summary>Another Side bid more than the player.</summary>
    Outbid = 16,
    /// <summary>The forecast of a shock is out, or the shock hits.</summary>
    Forecast = 17,
    /// <summary>The player's Side rang its bell: everyone inside.</summary>
    StormBell = 18,
    /// <summary>The Storm has passed and the player's people come out.</summary>
    AllClear = 19,
    /// <summary>The Omen begins.</summary>
    Omen = 20,
    /// <summary>A Storm breaks with thunder.</summary>
    StormBreaks = 21,
    /// <summary>Lightning strikes where the player sees it.</summary>
    Thunder = 22,
    /// <summary>One of the player's Units that lacks care goes by, close to the camera.</summary>
    Squeak = 23,
    /// <summary>A Flare breaks: its light begins to burn.</summary>
    FlareBreaks = 24,
    /// <summary>A Storm of dust arrives.</summary>
    DustBreaks = 25,
    /// <summary>The player's HQ has grown to its next Tier.</summary>
    TierGrown = 26,
    /// <summary>The HQ of another Side closes for its next Tier, or has grown to it.</summary>
    RivalTier = 27,
    /// <summary>The Call of a Map event.</summary>
    EventCall = 28,
    /// <summary>The Close of a Map event.</summary>
    EventOver = 29,
    /// <summary>A crew somewhere strikes the ground to hear what lies under it.</summary>
    GroundStrike = 30,
    /// <summary>Another Side tests a weapon or a machine somewhere: everybody hears it from afar.</summary>
    TestBang = 31,
    /// <summary>The Rumour of a Map event.</summary>
    Rumour = 32,
    /// <summary>A way leads into a Glade that doesn't bite, or something was answered or brought from one.</summary>
    GladeOpens = 33,
    /// <summary>A Perilous Glade is open and its clock runs, or something out of a Glade got loose.</summary>
    GladeWakes = 34,
    /// <summary>Somebody opened a Forbidden Glade: everybody hears it.</summary>
    ForbiddenOpens = 35,
    /// <summary>News of a neutral people that is good for somebody.</summary>
    Neighbours = 36,
    /// <summary>A Relic rings, or a rival has just taken one.</summary>
    RelicRings = 37,
    /// <summary>A Deposit comes down out of the sky where the player looks.</summary>
    WreckFalls = 38,
    /// <summary>It hits the ground there.</summary>
    WreckLands = 39
}

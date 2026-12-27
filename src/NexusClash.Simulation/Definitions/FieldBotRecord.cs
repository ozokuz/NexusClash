using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// How Bots go about Glades, Map events and neutral peoples in a Match mode without a Market, and how well: every one of the <see cref="Levels"/> follows the same rules and gets nothing for free, and only looks more often, dares more and
/// knows more signs than the one before.
/// </summary>
public sealed record FieldBotRecord
{
    /// <summary>How long it is from one look round to the next, in seconds.</summary>
    public float LookSeconds { get; init; } = 1f;

    /// <summary>What they reckon things are worth that have no price.</summary>
    public WorthGuessRecord Guesses { get; init; } = new();

    /// <summary>What a Worker brings at home in a minute, in Credits.</summary>
    public int HandCredits { get; init; }

    /// <summary>How many Workers stay at home whatever there is to win.</summary>
    public int HomeHands { get; init; }

    /// <summary>The most of its Workers a Side sends out, in thousandths.</summary>
    public int AwayPerMille { get; init; }

    /// <summary>How far a Glade can be from the HQ for a crew to go there, in metres on foot.</summary>
    public int ReachMeters { get; init; }

    /// <summary>From when on they look for Glades at all, in seconds of match time: a town comes first.</summary>
    public int FirstSeconds { get; init; }

    /// <summary>How long a crew has at a Glade until what it does there must go on, in seconds. Then it goes home and leaves that Glade alone.</summary>
    public int StallSeconds { get; init; }

    /// <summary>How long they leave a Glade or an event alone that they gave up, in seconds.</summary>
    public int RestSeconds { get; init; }

    /// <summary>How long before a Storm people have to be on their way home, in seconds.</summary>
    public int StormSeconds { get; init; }

    /// <summary>How much of a Good they spend abroad at most, in thousandths of what they have.</summary>
    public int SpendPerMille { get; init; }

    /// <summary>How near something hostile has to be for a crew to run, in metres.</summary>
    public float FleeMeters { get; init; }

    /// <summary>How far from an HQ its town goes, in metres.</summary>
    public float TownMeters { get; init; }

    /// <summary>How many fighters they want for each creature before they go for it.</summary>
    public int FightersPerCreature { get; init; }

    /// <summary>What a Glade, an event or a gift has to bring over what it costs, in thousandths of that.</summary>
    public int MarginPerMille { get; init; }

    /// <summary>How many beds they keep free of those they could promise to strangers.</summary>
    public int KeptBeds { get; init; }

    /// <summary>What Renown is worth to a Side that is as good as there, or that has to keep a rival from it, in thousandths of the usual.</summary>
    public int CloseRenownPerMille { get; init; }

    /// <summary>How long a way on foot is, in thousandths of the straight line.</summary>
    public int WayPerMille { get; init; }

    /// <summary>How long the way to a fight is reckoned, in thousandths of what it takes one of them: they don't all come at once.</summary>
    public int FightersWayPerMille { get; init; }

    /// <summary>How much farther away one with its hands full counts, in metres: it is seldom any use abroad.</summary>
    public float FullHandsMeters { get; init; }

    /// <summary>How long a crowd has to be there longer than a show, as not all of it comes at once, in seconds.</summary>
    public int CrowdSeconds { get; init; }

    /// <summary>The least they reckon it takes to get through a Cover, in seconds, whatever its kind.</summary>
    public int LeastCuttingSeconds { get; init; }

    /// <summary>What a trip takes besides the way, in seconds.</summary>
    public int HandlingSeconds { get; init; }

    /// <summary>How many they send to put up a building at most: most of that time goes on the way.</summary>
    public int MostBuilders { get; init; }

    /// <summary>How much of its health a Hero needs for a fight of its own, in thousandths.</summary>
    public int HeroHpPerMille { get; init; }

    /// <summary>How near the HQ a herd has to be to be caught there, in thousandths of the way at which it can be.</summary>
    public int DrivePerMille { get; init; }

    /// <summary>From the easiest on.</summary>
    public ValueList<BotCharacterRecord> Levels { get; init; } = [];

    /// <summary>The level of a Bot that was given none.</summary>
    public DefinitionId Usual { get; init; }

    /// <summary>The level <paramref name="id"/>, or the usual one when that is null or unknown.</summary>
    public BotCharacterRecord LevelOrDefault(DefinitionId? id)
    {
        BotCharacterRecord? usual = null;
        foreach (BotCharacterRecord level in Levels)
        {
            if (level.Id == id)
            {
                return level;
            }

            usual = usual == null || level.Id == Usual ? level : usual;
        }

        return usual ?? throw new System.InvalidOperationException("The mode has no level for its Bots.");
    }
}

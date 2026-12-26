using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored numbers of offers between Sides in a Match mode. <see cref="OffersRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class OffersDefinition : Resource
{
    /// <summary>How long an offer waits for its answer, and how long a deal waits for the next thing to happen, in seconds.</summary>
    [Export] public int AnswerSeconds { get; set; }
    [Export] public int PatienceSeconds { get; set; }

    /// <summary>The most of a Good in one round, and the most rounds.</summary>
    [Export] public int MostGoods { get; set; }
    [Export] public int MostTimes { get; set; }

    /// <summary>How many deals a Side can have running at once, and how many Carts drive for one.</summary>
    [Export] public int MostDeals { get; set; }
    [Export] public int MostCarts { get; set; }

    /// <summary>For how long guests are left in peace on their way home, in seconds.</summary>
    [Export] public int WayHomeSeconds { get; set; }

    /// <summary>For how long a Bot makes no deal with who robbed one, in seconds: three cycles of the Weather.</summary>
    [Export] public int GrudgeSeconds { get; set; }

    /// <summary>How much a Bot wants to get for what it gives, in thousandths of what that is worth to it.</summary>
    [Export] public int BotGainPerMille { get; set; }

    /// <summary>How many times its price a Good is worth to a Bot whose people miss it or lack food, and one that they walked out for.</summary>
    [Export] public int BotMissedFactor { get; set; } = 1;
    [Export] public int BotWishFactor { get; set; } = 1;

    public OffersRecord ToRecord() => new()
    {
        AnswerSeconds = AnswerSeconds,
        PatienceSeconds = PatienceSeconds,
        MostGoods = MostGoods,
        MostTimes = MostTimes,
        MostDeals = MostDeals,
        MostCarts = MostCarts,
        WayHomeSeconds = WayHomeSeconds,
        GrudgeSeconds = GrudgeSeconds,
        BotGainPerMille = BotGainPerMille,
        BotMissedFactor = BotMissedFactor,
        BotWishFactor = BotWishFactor,
    };
}

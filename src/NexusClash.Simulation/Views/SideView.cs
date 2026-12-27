using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Views;

/// <summary>
/// One Side as a viewer knows it. Everyone knows a Side's Team now, its Faction and whether it is Defeated; only the
/// Side itself, a Seat that gives its Orders (or a spectator) knows its Goods, books, lines, Unit count and Hero, and all of its Rule state. A Hero may let its player know another Side's Goods too (<see cref="KnownStockpiles"/>).
/// </summary>
/// <param name="Faction">The Faction it plays.</param>
/// <param name="Goods">Its side-wide Goods; null when hidden.</param>
/// <param name="UnitCount">How many Units count against its Unit cap; null when hidden.</param>
/// <param name="UnitCap">Its Unit cap. With Housing this follows what the Side has built, so another Side sees the maximum of its Faction, or of the Tier it was heard to reach, instead.</param>
/// <param name="Hero">Its Hero, or the time until it gets one; null when hidden.</param>
/// <param name="HalfPlacesUsed">The room those Units take, in half places of its Unit cap; null when hidden.</param>
public sealed record SideView(
    SideId Side, TeamId Team, DefinitionId Faction, bool IsDefeated, GoodAmounts? Goods, int? UnitCount, int UnitCap, SideHeroView? Hero = null,
    int? HalfPlacesUsed = null)
{
    /// <summary>The Side it is a Branch of, which everyone knows; null while it is its own.</summary>
    public SideId? Owner { get; init; }

    /// <summary>What its Faction's rules have going for the whole Side: all of it for the Side itself and a spectator, what is public for everyone else.</summary>
    public ValueList<RuleStateView> RuleStates { get; init; } = [];

    /// <summary>Its books; null when hidden, and in a Match mode without an economy.</summary>
    public SideBooksView? Books { get; init; }

    /// <summary>Its Worth, which everyone knows; null in a Match mode without it and for a Branch, whose owner is worth more for it.</summary>
    public SideWorthView? Worth { get; init; }

    /// <summary>Who holds its Shares and what they cost, which everyone knows; null in a Match mode without them and for a Branch, whose owner has all of them.</summary>
    public SideSharesView? Shares { get; init; }

    /// <summary>Its Claims and the room of its Stockpile; null when hidden, and in a Match mode without an economy.</summary>
    public SideLandView? Land { get; init; }

    /// <summary>What it has going with its broker; null when hidden, and in a Match mode without a Broker's Office.</summary>
    public BrokerView? Broker { get; init; }

    /// <summary>The Schemes it holds and what the next one costs it; null when hidden, for a Branch, and in a Match mode without a Back Market.</summary>
    public PocketView? Pocket { get; init; }

    /// <summary>Its automatic lines on the Market, for each Good that has one, which a rival's Broker's Office may read; null when hidden, and in a Match mode without an economy.</summary>
    public ValueList<GoodLines>? MarketLines { get; init; }

    /// <summary>What its networks make, use and store together; null when hidden, and in a Match mode without power.</summary>
    public PowerTotalsView? Power { get; init; }

    /// <summary>How far it has grown; null in a Match mode without Tiers.</summary>
    public SideTierView? Tier { get; init; }

    /// <summary>What it has learned; null in a Match mode without research.</summary>
    public ResearchView? Research { get; init; }

    /// <summary>What its people have to eat; null when hidden, and for a Side whose people don't eat.</summary>
    public FoodState? Food { get; init; }

    /// <summary>How its people feel and why; null when hidden, and for a Side without a mood.</summary>
    public MoodView? Mood { get; init; }

    /// <summary>How it is prepared for a Storm; null when hidden, and in a match without a Weather cycle.</summary>
    public SideShelterView? Shelter { get; init; }

    /// <summary>What it has going with others; null when hidden, and in a Match mode without offers.</summary>
    public OffersView? Offers { get; init; }

    /// <summary>How far it has come, for the question what it may build and make (<see cref="BuildRights.Of"/>).</summary>
    public SideProgress Progress => new(Tier?.Tier ?? 0, Research?.Notes?.Known ?? default) { Learned = Tier?.Learned ?? [] };

    /// <summary>How far its colony has come (<see cref="ColonyPlaces"/>); null without one.</summary>
    /// <param name="tree">What its Faction can learn.</param>
    public SideProgress? ColonyProgress(ResearchTree? tree) => Tier?.Colony is not SideTierView colony ? null
        : new(colony.Tier, colony.OpenHere is DefinitionId open && tree?.NumberOf(open) is int number ? Progress.Known.With(number) : Progress.Known) { Learned = Progress.Learned };
}

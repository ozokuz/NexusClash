using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Match mode: the rules a match is played by, as data. A system that works differently between modes
/// reads a value of this record; nothing compares its <see cref="Id"/>. Recipes that only some modes have
/// name them (<see cref="FactoryRecipeRecord.Modes"/>).
/// </summary>
public sealed record MatchModeRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The rule that decides Defeat and the match's end.</summary>
    public VictoryRuleKind Victory { get; init; }

    /// <summary>Where the Goods of a Side are held and how they get to where they are used.</summary>
    public LogisticsKind Logistics { get; init; }

    /// <summary>How big trays and Depots are; null in a mode where each Side has a Stockpile.</summary>
    public LocalStoresRecord? Stores { get; init; }

    /// <summary>The roads one can build; null in a mode without any.</summary>
    public RoadsRecord? Roads { get; init; }

    /// <summary>The Carts that drive on them between Depots; null in a mode without any.</summary>
    public CartsRecord? Carts { get; init; }

    /// <summary>Who uses power and how it is spread; null in a mode without any, where nothing needs it.</summary>
    public PowerRecord? Power { get; init; }

    /// <summary>The Tiers an HQ grows through and what each opens; null in a mode where everything is open from the start.</summary>
    public TiersRecord? Tiers { get; init; }

    /// <summary>What Sides can learn; null in a mode without research, where nothing is locked by it.</summary>
    public ResearchRecord? Research { get; init; }

    /// <summary>The Weather cycle; null in a mode without one, where no Storm ever comes.</summary>
    public WeatherRecord? Weather { get; init; }

    /// <summary>How many Workers each Side starts with, in place of its Faction's own number; 0 for that.</summary>
    public int OpeningWorkers { get; init; }

    /// <summary>Long shifts, Tools and upgrades of buildings with trays; null in a mode without them.</summary>
    public WorkshopsRecord? Workshops { get; init; }

    /// <summary>How living Units eat and what their homes can become; null in a mode where nobody wants anything.</summary>
    public PeopleRecord? People { get; init; }

    /// <summary>Offers between Sides; null in a mode where nobody makes any.</summary>
    public OffersRecord? Offers { get; init; }

    /// <summary>How long batteries last and what one does about a flat one; null in a mode where no Unit has any.</summary>
    public BatteriesRecord? Batteries { get; init; }

    /// <summary>How Units get hurt and well again; null in a mode where they only lose HP.</summary>
    public HurtRecord? Hurt { get; init; }

    /// <summary>What fighters live on and buildings mend with; null in a mode where a Magazine is all a fighter needs and buildings mend for nothing.</summary>
    public SupplyRecord? Supply { get; init; }

    /// <summary>How much slower its fights are than the shipped numbers say; null when they are as shipped, and once that is worked into the definitions.</summary>
    public PaceRecord? Pace { get; init; }

    /// <summary>What making a building Bigger takes, whether the mode has a Market or trays; null when nobody can.</summary>
    public BiggerRecord? Bigger => Economy?.Bigger ?? Workshops?.Bigger;

    /// <summary>What each Side starts with besides its Faction's own opening Goods.</summary>
    public GoodAmounts OpeningGoods { get; init; } = [];

    /// <summary>How long a factory stands still after an order to switch to another of its recipes.</summary>
    public float RecipeSwitchSeconds { get; init; }

    /// <summary>Buildings every Faction may place in this mode besides its own. A Resource Station among them is only offered where the Map has its Raw resource (<see cref="MatchDefinitions.ReachableBy"/>).</summary>
    public ValueList<DefinitionId> Buildings { get; init; } = [];

    /// <summary>How Deposits grow back or give without end, by the kind each Good names; null when every Deposit is <see cref="DepositKind.Finite"/>.</summary>
    public DepositGrowthRecord? DepositGrowth { get; init; }

    /// <summary>How long the Goods lie on the ground that nobody had a hand free for when a piece of a fill was cleared; 0 when they are lost.</summary>
    public float ClearedGoodsSeconds { get; init; }

    /// <summary>True when Workers that clear bring each load home before they go on. Otherwise they keep their first and leave the rest lying.</summary>
    public bool CarriesClearedGoods { get; init; }

    /// <summary>True when nobody can fight: no Unit or building has a weapon, nobody steals, and what is only for fighting isn't there (<see cref="MatchDefinitions.PlayedIn"/>).</summary>
    public bool IsCombatOff { get; init; }

    /// <summary>The Market and the Credits of each Side; null when the mode has neither.</summary>
    public EconomyRecord? Economy { get; init; }

    /// <summary>The Map events; null when none happen.</summary>
    public MapEventsRecord? Events { get; init; }

    /// <summary>The Glades; null when there are none.</summary>
    public GladesRecord? Glades { get; init; }

    /// <summary>How much more ground its Maps have for each Side beyond two (<see cref="MapGeneration.MapGenerationRules.GroundPerMoreSidePercent"/>).</summary>
    public int GroundPerMoreSidePercent { get; init; }

    /// <summary>How Bots play the mode when it is won on the Market; null when they fight.</summary>
    public BusinessBotRecord? BusinessBot { get; init; }

    /// <summary>How Bots go about Glades, Map events and peoples in a mode without a Market, and how well; null when they leave them alone.</summary>
    public FieldBotRecord? FieldBot { get; init; }

    /// <summary><paramref name="rules"/> for a Map this mode is played on: with its places that are kept free for something and its ground for more Sides.</summary>
    public MapGeneration.MapGenerationRules ApplyTo(MapGeneration.MapGenerationRules rules)
    {
        System.ArgumentNullException.ThrowIfNull(rules);
        rules = rules with { GroundPerMoreSidePercent = GroundPerMoreSidePercent };
        if (Events == null && Glades == null)
        {
            return rules;
        }

        // Glades come last, so that they never take the ground an event needs.
        List<MapGeneration.PlaceSetRules> reserved = [.. rules.Reserved];
        if (Economy?.Traders != null && Events?.LandingRoom is MapGeneration.PlaceSetRules room)
        {
            reserved.Add(room);
        }

        reserved.AddRange(Events?.Grounds ?? []);
        if (Events?.Peoples is PeoplesRecord peoples)
        {
            reserved.Add(peoples.Places);
        }

        reserved.AddRange((Glades?.Sets ?? []).Select(set => set.Places));
        return rules with { Reserved = [.. reserved], ClosedRamp = Events?.ClosedRamp, MiddleRoom = Economy?.ExchangeRoom };
    }

    /// <summary>
    /// True when a Hero can use <paramref name="ability"/> from <paramref name="slot"/> in this mode: not what is for combat when nobody can
    /// fight, and with an economy not one that brings in Goods nobody made, gathered or paid for.
    /// </summary>
    public bool Allows(AbilityRecord ability, AbilitySlot slot)
    {
        System.ArgumentNullException.ThrowIfNull(ability);
        return ability.Effect is not SwitchedOff && !(IsCombatOff && ability.IsForCombat(slot)) && !(Economy != null && ability.Effect is TaxBuildings);
    }
}

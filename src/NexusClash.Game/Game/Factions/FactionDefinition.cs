using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Factions.Rules;
using NexusClash.Match;
using NexusClash.Research;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;

namespace NexusClash.Factions;

/// <summary>
/// Editor-authored definition of a Faction: its HQ, the buildings its Sides may place, what they open
/// with and their Unit cap. It names Goods, Units and buildings by definition id; what a Unit
/// Factory makes is authored on that building.
/// </summary>
[GlobalClass]
public sealed partial class FactionDefinition : Resource
{
    /// <summary>The stable definition id, in lowercase snake_case.</summary>
    [Export] public string Id { get; set; } = string.Empty;
    [Export] public string DisplayName { get; set; } = string.Empty;

    /// <summary>Who its Units are, in a word or a few ("Humans"), for the Faction picker.</summary>
    [Export] public string People { get; set; } = string.Empty;

    /// <summary>The one thing that makes it play differently, as one sentence for the Faction picker.</summary>
    [Export] public string Rule { get; set; } = string.Empty;

    /// <summary>The names of its two Heroes for the Faction picker, in the order <see cref="Buildings"/> lists their buildings.</summary>
    [Export] public string[] Heroes { get; set; } = [];

    /// <summary>Its page in the Field Guide.</summary>
    [Export] public FieldGuidePageDefinition? GuidePage { get; set; }

    /// <summary>The id of the HQ its Sides start with.</summary>
    [Export] public string Hq { get; set; } = string.Empty;

    /// <summary>The ids of the buildings its Sides may place, in display order; list the HQ to allow a second one.</summary>
    [Export] public string[] Buildings { get; set; } = [];

    /// <summary>The Units a Side opens with, in the order they spawn.</summary>
    [Export] public OpeningUnitsDefinition[] OpeningUnits { get; set; } = [];

    /// <summary>The amount of each Good a Side opens with, by Good id, before the Starting resources Match setting.</summary>
    [Export] public Godot.Collections.Dictionary<string, int> OpeningGoods { get; set; } = new();

    /// <summary>The most Units a Side may have. When its HQ or buildings provide Housing, the Side's cap is its Housing and this is the maximum.</summary>
    [Export] public int UnitCap { get; set; }

    /// <summary>The id of the Good its Units use up at every settlement in a Match mode with a Market; empty for none.</summary>
    [Export] public string UpkeepGood { get; set; } = string.Empty;

    /// <summary>The id of the Good that does as well when the Stockpile has none of that left; empty when nothing does.</summary>
    [Export] public string OtherUpkeepGood { get; set; } = string.Empty;

    /// <summary>How many Units use up one of the <see cref="UpkeepGood"/> together.</summary>
    [Export] public int UnitsPerUpkeepGood { get; set; } = 1;

    /// <summary>On when that is food, which its fighters carry in their Packs in a Match mode with supply; off when it is something else, and its fighters never eat.</summary>
    [Export] public bool UpkeepIsFood { get; set; } = true;

    /// <summary>What everything destroyed near its Sides leaves for Workers to gather; null when nothing does.</summary>
    [Export] public WreckageDefinition? Wreckage { get; set; }

    /// <summary>The Oaths its Sides may swear; null when they swear none.</summary>
    [Export] public OathsDefinition? Oaths { get; set; }

    /// <summary>The id of the Good that stolen Goods it doesn't use are delivered as, one for one; empty when they are delivered as they are.</summary>
    [Export] public string UnusedGoodsBecome { get; set; } = string.Empty;

    /// <summary>What its Sides' unspent Goods do for their Units; null when nothing.</summary>
    [Export] public HoardDefinition? Hoard { get; set; }

    /// <summary>What its Sides' buildings get from those they touch; null when nothing.</summary>
    [Export] public NeighboursDefinition? Neighbours { get; set; }

    /// <summary>How its Units treat roads, where a Match mode has them; null when they walk anywhere and dig them.</summary>
    [Export] public FactionRoadsDefinition? Roads { get; set; }

    /// <summary>What power means for it, where a Match mode has it; null when its people only work faster with it.</summary>
    [Export] public FactionPowerDefinition? Power { get; set; }

    /// <summary>What its Units want in a Match mode with people besides meals, the most urgent first. Meals follow from its upkeep.</summary>
    [Export] public NeedDefinition[] Needs { get; set; } = [];

    /// <summary>Its own mood in a Match mode with people; null for the one living people share, if it eats.</summary>
    [Export] public MoodDefinition? Mood { get; set; }

    /// <summary>What differs for it at a Tier, where a Match mode has them.</summary>
    [Export] public FactionTierDefinition[] Tiers { get; set; } = [];

    /// <summary>What only it can learn, one for each of its places in the tree (<see cref="FactionPlace"/>).</summary>
    [Export] public TechnologyDefinition[] Technologies { get; set; } = [];

    /// <summary>How a Bot plays it; without one a Bot builds nothing.</summary>
    [Export] public BotPlanDefinition? BotPlan { get; set; }

    /// <summary>Its rules that show a Rule state on the HUD.</summary>
    public IEnumerable<RuleDefinition> Rules => new RuleDefinition?[] { Oaths, Hoard }.OfType<RuleDefinition>();

    public FactionRecord ToRecord() => new()
    {
        Id = new DefinitionId(Id),
        Hq = new DefinitionId(Hq),
        Buildings = AuthoredIds.ToIds(Buildings),
        OpeningUnits = [.. Array.ConvertAll(OpeningUnits, opening => opening.ToRecord())],
        OpeningGoods = AuthoredGoods.ToAmounts(OpeningGoods),
        UnitCap = UnitCap,
        Upkeep = AuthoredGoods.ToOptionalId(UpkeepGood) is DefinitionId good ? new UpkeepRecord(good, UnitsPerUpkeepGood) { OtherGood = AuthoredGoods.ToOptionalId(OtherUpkeepGood), IsFood = UpkeepIsFood } : null,
        Wreckage = Wreckage?.ToRecord(),
        Oaths = Oaths?.ToRecord(),
        UnusedGoodsBecome = AuthoredGoods.ToOptionalId(UnusedGoodsBecome),
        Hoard = Hoard?.ToRecord(),
        Neighbours = Neighbours?.ToRecord(),
        Roads = Roads?.ToRecord(),
        Power = Power?.ToRecord(),
        Needs = [.. Array.ConvertAll(Needs, need => need.ToRecord())],
        Mood = Mood?.ToRecord(),
        Tiers = [.. Array.ConvertAll(Tiers, tier => tier.ToRecord())],
        Technologies = [.. Array.ConvertAll(Technologies, technology => technology.ToRecord())],
        BotPlan = BotPlan?.ToRecord() ?? new BotPlanRecord(),
    };
}

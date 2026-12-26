using System;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Factions;

/// <summary>
/// Editor-authored plan a Bot follows with one Faction: its opening build order and what names the
/// Faction's own buildings and Goods. Buildings and Goods are named by definition id.
/// </summary>
[GlobalClass]
public sealed partial class BotPlanDefinition : Resource
{
    /// <summary>The ids of the buildings of the opening build order, first to last.</summary>
    [Export] public string[] Opening { get; set; } = [];

    /// <summary>The further factories the Bot adds after its opening, the first due one first.</summary>
    [Export] public BotExpansionDefinition[] Expansions { get; set; } = [];

    /// <summary>
    /// How many times a fighting Unit's build cost the Stockpile should hold: with less of a Good the
    /// Bot adds a factory that makes it, with all of it another Production building.
    /// </summary>
    [Export] public int StockedFighterCosts { get; set; }

    /// <summary>The Bot adds a building with Housing once its Side has no more free places than this; unused without Housing.</summary>
    [Export] public int SpareHousing { get; set; }

    /// <summary>
    /// The Bot stops paying for arrivals while the Stockpile holds less than this of the Good they take, and starts again
    /// at twice as much; 0 always pays. Unused without paid arrivals.
    /// </summary>
    [Export] public int ArrivalPriceReserve { get; set; }

    /// <summary>
    /// The Bot lets a factory's crew go once the Stockpile holds this many times what its fighters need
    /// of the Good; 0 keeps them inside. Unused without buildings that need a crew.
    /// </summary>
    [Export] public int CrewReleaseStock { get; set; }

    /// <summary>How many Units that steal the Bot keeps; unused without a Unit that steals.</summary>
    [Export] public int Thieves { get; set; }

    /// <summary>How many fighters that are stronger near its buildings the Bot trains, and keeps at home; unused without such a Unit.</summary>
    [Export] public int HomeGuards { get; set; }

    /// <summary>How many fighters the Bot gathers for an attack; 0 for as many as is usual.</summary>
    [Export] public int WaveSize { get; set; }

    /// <summary>True when Workers beyond the first of each Station go where the Stockpile holds least, rather than evenly to all.</summary>
    [Export] public bool StaffsByNeed { get; set; }

    /// <summary>How long into a match, in seconds, the Bot goes all in: no Reserve, waves twice as strong, no attack called back, no Hero that goes home to heal. 0 for never.</summary>
    [Export] public float AllInAfterSeconds { get; set; }

    /// <summary>The ids of the Raw resources whose Stations get their first Worker before the others', in this order.</summary>
    [Export] public string[] StaffFirst { get; set; } = [];

    /// <summary>The Raw resources whose Workers the Bot would rather not take to build while they are scarce.</summary>
    [Export] public BotScarceGoodDefinition[] ScarceGoods { get; set; } = [];

    /// <summary>The metres of walking it is worth to take a builder from another Station instead of one that would be left short of Workers.</summary>
    [Export] public float UnderstaffedDonorPenalty { get; set; }

    /// <summary>The metres of walking it is worth to take another Worker to build instead of one carrying cargo.</summary>
    [Export] public float CargoDonorPenalty { get; set; }

    public BotPlanRecord ToRecord() => new()
    {
        Opening = AuthoredIds.ToIds(Opening),
        Expansions = [.. Array.ConvertAll(Expansions, expansion => expansion.ToRecord())],
        StockedFighterCosts = StockedFighterCosts,
        SpareHousing = SpareHousing,
        ArrivalPriceReserve = ArrivalPriceReserve,
        CrewReleaseStock = CrewReleaseStock,
        Thieves = Thieves,
        HomeGuards = HomeGuards,
        WaveSize = WaveSize,
        StaffsByNeed = StaffsByNeed,
        AllInAfterSeconds = AllInAfterSeconds > 0f ? AllInAfterSeconds : null,
        StaffFirst = AuthoredIds.ToIds(StaffFirst),
        ScarceGoods = [.. Array.ConvertAll(ScarceGoods, scarce => scarce.ToRecord())],
        UnderstaffedDonorPenalty = UnderstaffedDonorPenalty,
        CargoDonorPenalty = CargoDonorPenalty,
    };
}

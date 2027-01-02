using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// A Faction: what a Side that plays it opens with, may place and may grow to. It names Goods, Units
/// and buildings of the match's one catalogue by id, so Factions can share content. What a factory
/// produces belongs to that factory's <see cref="BuildingRecord"/>.
/// </summary>
public sealed record FactionRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The HQ its Sides start with. A Side may place another only when <see cref="Buildings"/> lists it too.</summary>
    public required DefinitionId Hq { get; init; }

    /// <summary>The buildings its Sides may place, in the order the UI shows them.</summary>
    public ValueList<DefinitionId> Buildings { get; init; } = [];

    /// <summary>The Units a Side opens with round its HQ, in the order they spawn.</summary>
    public ValueList<OpeningUnits> OpeningUnits { get; init; } = [];

    /// <summary>The Goods a Side opens with, before the Starting resources Match setting.</summary>
    public GoodAmounts OpeningGoods { get; init; } = [];

    /// <summary>
    /// The most Units a Side may have, those being built included. When its HQ or a building it may place
    /// provides <see cref="BuildingRecord.Housing"/>, the Side's cap is its Housing and this is the maximum.
    /// </summary>
    public int UnitCap { get; init; }

    /// <summary>What everything destroyed near its Sides leaves on the ground; null when nothing.</summary>
    public WreckageRecord? Wreckage { get; init; }

    /// <summary>The Oaths its Sides may swear; null when none.</summary>
    public OathsRecord? Oaths { get; init; }

    /// <summary>The Good that stolen Goods it doesn't use are delivered as, one for one; null when they are delivered as they are.</summary>
    public DefinitionId? UnusedGoodsBecome { get; init; }

    /// <summary>What its Sides' unspent Goods do for their Units; null when nothing.</summary>
    public HoardRecord? Hoard { get; init; }

    /// <summary>What its Sides' buildings get from standing side by side; null when nothing.</summary>
    public NeighboursRecord? Neighbours { get; init; }

    /// <summary>What its Sides use up every minute in a Match mode with an economy; null when nothing.</summary>
    public UpkeepRecord? Upkeep { get; init; }

    /// <summary>What its Units eat, fighters out of their Packs in a Match mode with supply and everybody in one with people; null when they don't eat.</summary>
    public UpkeepRecord? Food => Upkeep is { IsFood: true } ? Upkeep : null;

    /// <summary>How its Units treat roads in a Match mode that has them; null when they walk anywhere and lay roads themselves.</summary>
    public FactionRoadsRecord? Roads { get; init; }

    /// <summary>What power means for it in a Match mode that has it; null when its buildings only work faster for it.</summary>
    public FactionPowerRecord? Power { get; init; }

    /// <summary>
    /// What each of its Units wants in a match of a mode with people (<see cref="PeopleRecord"/>), the most urgent first; empty when they want nothing. Meals are never authored here:
    /// in a match they come from its <see cref="Food"/>, and what nothing there gives is left out.
    /// </summary>
    public ValueList<NeedRecord> Needs { get; init; } = [];

    /// <summary>True for people who need air somewhere, whether the world they play in has any or not. Worked out with the match, not written down.</summary>
    public bool Breathes { get; init; }

    /// <summary>The mood its Sides have in a Match mode with people; null for the one living people share (<see cref="PeopleRecord.Mood"/>) if its Units eat, and in a match for a Faction without any.</summary>
    public MoodRecord? Mood { get; init; }

    /// <summary>What only it can learn, one for each of its places in the tree of a Match mode with research (<see cref="FactionPlace"/>).</summary>
    public ValueList<TechnologyRecord> Technologies { get; init; } = [];

    /// <summary>What Tiers are for it where that differs from the Match mode's (<see cref="TiersRecord"/>); empty when nothing does.</summary>
    public ValueList<FactionTierRecord> Tiers { get; init; } = [];

    /// <summary>How a Bot plays it; an empty plan builds nothing.</summary>
    public BotPlanRecord BotPlan { get; init; } = new();

    /// <summary>What its Units want of <paramref name="kind"/>; null when they don't.</summary>
    public NeedRecord? NeedFor(NeedKind kind)
    {
        foreach (NeedRecord need in Needs)
        {
            if (need.Kind == kind)
            {
                return need;
            }
        }

        return null;
    }

    /// <summary>True when a Side of this Faction may place <paramref name="building"/>.</summary>
    public bool CanPlace(DefinitionId building) => Buildings.Contains(building);

    /// <summary>The Goods a Side opens with under the Starting resources <paramref name="multiplier"/>: each scaled and rounded down.</summary>
    public GoodAmounts OpeningGoodsAt(float multiplier)
    {
        return OpeningGoods.Scaled(multiplier);
    }
}

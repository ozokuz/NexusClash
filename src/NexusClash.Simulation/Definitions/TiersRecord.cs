using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>The Tiers an HQ grows through in a Match mode that has them, from the one every Side starts at to the last.</summary>
public sealed record TiersRecord
{
    /// <summary>The Tiers, lowest first. A Faction may change what one asks for and opens (<see cref="FactionTierRecord"/>).</summary>
    public required ValueList<TierRecord> Steps { get; init; }

    /// <summary>How long the HQ stays closed once its Bill is paid.</summary>
    public float UpgradeSeconds { get; init; }
}

/// <summary>One Tier: what it costs, what its people want, and what a Side at it may build and make.</summary>
public sealed record TierRecord
{
    public required DefinitionId Id { get; init; }

    /// <summary>The most Units a Side at this Tier may have; with Housing it is the maximum, as a Faction's own cap is elsewhere.</summary>
    public int UnitCap { get; init; }

    /// <summary>What is hauled to the HQ for it; empty for the first Tier, which nobody pays for.</summary>
    public ValueList<BillLineRecord> Bill { get; init; } = [];

    /// <summary>What the Side must provide before the HQ closes for it. Those of lower Tiers count on; a need named again here replaces the earlier one.</summary>
    public ValueList<TierNeedRecord> Needs { get; init; } = [];

    /// <summary>
    /// What a Side may build and make from this Tier on: ids of buildings, Units and recipes, of kinds of road and of ways to improve a
    /// building (<see cref="BuildRights"/>). What no Tier names is open from the start.
    /// </summary>
    public ValueList<DefinitionId> Opens { get; init; } = [];

    /// <summary>True for the Tier from which on a Side may build another HQ.</summary>
    public bool OpensHqs { get; init; }

    /// <summary>True for the Tier from which on a Side may build the homes of its Heroes.</summary>
    public bool OpensHeroHomes { get; init; }

    /// <summary>True when everyone sees through the Fog of war where the HQ of a Side at this Tier stands.</summary>
    public bool IsSeenThroughFog { get; init; }
}

/// <summary>One line of a Bill: the Side pays it with one of these, the first unless it chooses another.</summary>
public sealed record BillLineRecord(ValueList<GoodAmount> Choices)
{
    /// <summary>Which of the choices is paid with <paramref name="good"/>; -1 for none.</summary>
    public int ChoiceOf(DefinitionId good)
    {
        for (int i = 0; i < Choices.Count; i++)
        {
            if (Choices[i].Good == good)
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>Something a Tier wants, and how much or for how long, as <paramref name="Kind"/> counts it.</summary>
public sealed record TierNeedRecord(TierNeedKind Kind, int Amount = 0);

/// <summary>What a Tier may want of a Side. A kind nobody of the Side wants, or its world doesn't have, counts as met and isn't shown.</summary>
public enum TierNeedKind : byte
{
    None = 0,

    /// <summary>A bed for every Unit that sleeps.</summary>
    Beds = 1,

    /// <summary>A meal for every Unit that eats.</summary>
    Meals = 2,

    /// <summary>Storms in which nobody was left outside.</summary>
    StormsWithNobodyOutside = 3,

    /// <summary>Comforts delivered for a whole Weather cycle.</summary>
    Comforts = 4,

    /// <summary>The share of all Houses that are upgraded, in percent.</summary>
    UpgradedHouses = 5,

    /// <summary>Nobody Grumbling when the last Storm ended.</summary>
    NoGrumbling = 6,

    /// <summary>Charge for every Unit that runs on it.</summary>
    Charge = 7,

    /// <summary>A dry place for every Unit that rusts.</summary>
    DryPlaces = 8,

    /// <summary>Units looked after, in percent.</summary>
    Maintenance = 9,

    /// <summary>No places in the main HQ that are kept for guests. Every Tier wants that, so no data names it, and it shows only while there are some.</summary>
    NoGuests = 10,
}

/// <summary>What one Tier is for a Faction where that differs from the Match mode's. A null leaves what the mode says.</summary>
public sealed record FactionTierRecord
{
    /// <summary>The Tier it changes.</summary>
    public required DefinitionId Tier { get; init; }

    public int? UnitCap { get; init; }

    public ValueList<BillLineRecord>? Bill { get; init; }

    /// <summary>All needs of this Tier for the Faction. When its first Tier names them, those of the mode's later ones still add to it.</summary>
    public ValueList<TierNeedRecord>? Needs { get; init; }

    /// <summary>What it opens at this Tier, earlier or later than the mode does, besides what the mode opens there.</summary>
    public ValueList<DefinitionId> Opens { get; init; } = [];
}

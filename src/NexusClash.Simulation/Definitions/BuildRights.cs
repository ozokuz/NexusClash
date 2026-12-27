using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Definitions;

/// <summary>How far a Side has come, as far as that decides what it may build.</summary>
/// <param name="Tier">The number of its Tier, 0 for the first and in a Match mode without Tiers.</param>
/// <param name="Known">The technologies it knows, by their numbers in the <see cref="ResearchTree"/> of its Faction; empty in a Match mode without research.</param>
public readonly record struct SideProgress(int Tier, TechnologySet Known = default)
{
    /// <summary>What it was taught before its Tier opens it.</summary>
    public ValueList<DefinitionId> Learned { get; init; } = [];
}

/// <summary>Why a Side may not build or make something.</summary>
public enum LockReason : byte
{
    None = 0,

    /// <summary>Its Faction doesn't have the building.</summary>
    NotInFaction = 1,

    /// <summary>It is for a higher Tier, <see cref="Permission.Tier"/>.</summary>
    NeedsTier = 2,

    /// <summary>A technology opens it, <see cref="Permission.Technology"/>.</summary>
    NeedsTechnology = 3,

    /// <summary>Only an answer in a Glade teaches it (<see cref="LearnToBuild"/>).</summary>
    NeedsGlade = 4,

    /// <summary>It is for a neutral people that doesn't live on this Map (<see cref="PeoplesRecord.IsForNobody"/>).</summary>
    NeedsPeople = 10,
}

/// <summary>Whether a Side may build or make something, and what it lacks when not.</summary>
/// <param name="Lock">Why not; none when it may.</param>
/// <param name="Tier">The number of the Tier that opens it.</param>
/// <param name="Technology">The technology that opens it; null for any other lock.</param>
public readonly record struct Permission(LockReason Lock, int Tier = 0, DefinitionId? Technology = null)
{
    public bool IsAllowed => Lock == LockReason.None;
}

/// <summary>
/// The one place that answers whether a Side may build or make something, for one Faction in one Match mode: the match asks it when an
/// Order starts something, and a player's own game before it. Nothing that stands already is ever asked again. It also holds the Tiers as they are for the
/// Faction, its own changes included.
/// </summary>
public sealed class BuildRights
{
    /// <summary>What a Tier names to let its Sides make a building Bigger.</summary>
    public static readonly DefinitionId Bigger = new("bigger");

    /// <summary>What a Tier names to let its Sides make a building to study in greater (<see cref="StudyRecord.Greater"/>).</summary>
    public static readonly DefinitionId GreatStudyHall = new("great_study_hall");

    /// <summary>What a Tier names to let its Sides make a building Cleaner.</summary>
    public static readonly DefinitionId Cleaner = new("cleaner");

    /// <summary>What a Tier names to let its Sides put an upper floor on a home.</summary>
    public static readonly DefinitionId UpperFloor = new("upper_floor");

    /// <summary>What a Tier names to let its Sides build a stove into a home.</summary>
    public static readonly DefinitionId Stove = new("stove");

    public static readonly DefinitionId DirtRoad = new("road_dirt");
    public static readonly DefinitionId PavedRoad = new("road_paved");
    public static readonly DefinitionId RailBed = new("road_rail_bed");
    public static readonly DefinitionId Convoy = new("convoy");
    public static readonly DefinitionId Track = new("road_track");

    private readonly FactionRecord _faction;
    private readonly Dictionary<DefinitionId, int> _opensAt = [];

    /// <summary>What technologies open, with those of the Faction's tree that do; none of them when a Swap took away the only one.</summary>
    private readonly Dictionary<DefinitionId, TechnologySet> _openedBy = [];

    /// <summary>What nobody may build before a Glade taught them (<see cref="LearnToBuild"/>).</summary>
    private readonly HashSet<DefinitionId> _taughtInGlades;

    internal BuildRights(MatchDefinitions definitions, MatchModeRecord mode, FactionRecord faction)
    {
        _faction = faction;
        _taughtInGlades = [.. (mode.Glades?.Catalogue ?? []).SelectMany(glade => glade.AllEffects).OfType<LearnToBuild>().Select(learn => learn.Building)];
        List<TierRecord> tiers = [];
        List<TierNeedRecord> needs = [];
        for (int i = 0; i < (mode.Tiers?.Steps.Count ?? 0); i++)
        {
            TierRecord shared = mode.Tiers!.Steps[i];
            FactionTierRecord? own = OwnOf(faction, shared.Id);
            foreach (TierNeedRecord need in own?.Needs ?? shared.Needs)
            {
                needs.RemoveAll(each => each.Kind == need.Kind);
                needs.Add(need);
            }

            tiers.Add(shared with { UnitCap = own?.UnitCap ?? shared.UnitCap, Bill = own?.Bill ?? shared.Bill, Needs = [.. needs] });
            Open(definitions, shared, i);
        }

        // What the Faction names itself counts, wherever the mode opens it.
        for (int i = 0; i < tiers.Count; i++)
        {
            FactionTierRecord? own = OwnOf(faction, tiers[i].Id);
            foreach (DefinitionId id in own?.Opens ?? [])
            {
                _opensAt[id] = i;
            }
        }

        Tiers = [.. tiers];
        Research = mode.Research is ResearchRecord research ? new ResearchTree(research, faction) : null;
        for (int number = 0; number < (Research?.Technologies.Count ?? 0); number++)
        {
            foreach (DefinitionId id in Research![number].Effects.OfType<OpenContent>().SelectMany(open => open.Content))
            {
                TechnologySet others = _openedBy.GetValueOrDefault(id);
                _openedBy[id] = Research.All.Contains(number) ? others.With(number) : others;
            }
        }
    }

    /// <summary>What the Faction can learn; null in a Match mode without research.</summary>
    public ResearchTree? Research { get; }

    /// <summary>The Tiers as they are for the Faction, each with all needs that count at it; empty in a Match mode without any.</summary>
    public ValueList<TierRecord> Tiers { get; }

    /// <summary>Everything that some Tier but the first opens, with the number of that Tier.</summary>
    public IReadOnlyDictionary<DefinitionId, int> OpensAt => _opensAt;

    /// <summary>Whether a Side that has come as far as <paramref name="progress"/> may build or make <paramref name="id"/>: a building, a Unit, a recipe, a kind of road or a way to improve a building.</summary>
    /// <param name="isBuilding">True when it is a building to be placed, which the Faction has to have.</param>
    public Permission Of(DefinitionId id, SideProgress progress, bool isBuilding = false) =>
        isBuilding && !_faction.CanPlace(id) ? new Permission(LockReason.NotInFaction)
        : _opensAt.TryGetValue(id, out int tier) && tier > progress.Tier && progress.Learned?.Contains(id) != true ? new Permission(LockReason.NeedsTier, tier)
        : _openedBy.TryGetValue(id, out TechnologySet openers) && openers.And(progress.Known).IsEmpty ? LockedBy(openers)
        : _taughtInGlades.Contains(id) && progress.Learned?.Contains(id) != true ? new Permission(LockReason.NeedsGlade)
        : new Permission(LockReason.None);

    private Permission LockedBy(TechnologySet openers) => openers.IsEmpty
        ? new Permission(LockReason.NotInFaction)
        : new Permission(LockReason.NeedsTechnology, Technology: Research![System.Numerics.BitOperations.TrailingZeroCount(openers.Bits)].Id);

    /// <summary>What a Tier names to open roads of <paramref name="kind"/>.</summary>
    public static DefinitionId IdOf(RoadKind kind) => kind switch
    {
        RoadKind.Dirt => DirtRoad,
        RoadKind.Paved => PavedRoad,
        RoadKind.RailBed => RailBed,
        RoadKind.Track => Track,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No Tier opens that."),
    };

    /// <summary>What a Tier names to open <paramref name="upgrade"/>.</summary>
    public static DefinitionId IdOf(UpgradeKind upgrade) => upgrade switch
    {
        UpgradeKind.Bigger => Bigger,
        UpgradeKind.Cleaner => Cleaner,
        UpgradeKind.UpperFloor => UpperFloor,
        UpgradeKind.Stove => Stove,
        _ => throw new ArgumentOutOfRangeException(nameof(upgrade), upgrade, "No Tier opens that."),
    };

    /// <summary>True for an id that names something other than a building, a Unit or a recipe.</summary>
    internal static bool IsWord(DefinitionId id) => id == Bigger || id == GreatStudyHall || id == Cleaner || id == UpperFloor || id == Stove || id == DirtRoad || id == PavedRoad || id == RailBed || id == Track || id == Convoy;

    private void Open(MatchDefinitions definitions, TierRecord tier, int number)
    {
        foreach (DefinitionId id in tier.Opens)
        {
            _opensAt[id] = number;
        }

        foreach (DefinitionId id in _faction.Buildings)
        {
            BuildingRecord building = definitions.GetBuilding(id);
            if ((tier.OpensHqs && building.IsHq) || (tier.OpensHeroHomes && building.HeroHome != null))
            {
                _opensAt[id] = number;
            }
        }
    }

    private static FactionTierRecord? OwnOf(FactionRecord faction, DefinitionId tier)
    {
        foreach (FactionTierRecord own in faction.Tiers)
        {
            if (own.Tier == tier)
            {
                return own;
            }
        }

        return null;
    }
}

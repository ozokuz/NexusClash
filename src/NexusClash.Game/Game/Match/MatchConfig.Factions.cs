using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Factions;
using NexusClash.Factions.Rules;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

public sealed partial class MatchConfig
{
    /// <summary>The Factions a Seat may play in Match setup, the default one first: those the default match rules list.</summary>
    public static IReadOnlyList<FactionDefinition> AvailableFactions => LoadDefaultRules().FactionCatalog?.Factions ?? [];

    /// <summary>True when <paramref name="id"/> names one of <see cref="AvailableFactions"/>.</summary>
    public static bool IsAvailableFaction(DefinitionId id)
    {
        foreach (FactionDefinition faction in AvailableFactions)
        {
            if (faction.Id == id.Value)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The Faction <paramref name="side"/> plays in this match: the default one when none is named for it.</summary>
    public FactionRecord FactionOf(SideId side)
    {
        if ((int)side < SideFactions.Count)
        {
            foreach (FactionRecord faction in Factions)
            {
                if (faction.Id == SideFactions[(int)side])
                {
                    return faction;
                }
            }
        }

        return Factions[0];
    }

    /// <summary>The buildings <paramref name="side"/> can place, in Build bar and hotkey order. What stands only in Glades, or comes out of them, is left out on a Map without any.</summary>
    public IReadOnlyList<DefinitionId> BuildableBy(SideId side)
    {
        List<DefinitionId> buildable = [];
        foreach (DefinitionId id in PlayedFactionOf(side).Buildings)
        {
            if (IsBuildable(id))
            {
                buildable.Add(id);
            }
        }

        return buildable;
    }

    /// <summary>Whether <see cref="BuildMenuOf"/> has anything for <paramref name="side"/>, without making it: cheap enough for every frame.</summary>
    public bool HasBuildMenu(SideId side)
    {
        foreach (DefinitionId id in PlayedFactionOf(side).Buildings)
        {
            if (IsBuildable(id))
            {
                return true;
            }
        }

        return Roads != null;
    }

    private bool IsBuildable(DefinitionId id) => Buildings.Find(id) is { Buildable: true } building && (building.Group != BuildGroup.Glades || Glades != GladeAmount.Off);

    /// <summary>What <paramref name="side"/> can place, with the road tools of a mode that has roads, and the keys that pick it.</summary>
    public BuildMenu BuildMenuOf(SideId side)
    {
        BuildPageDefinition[] pages = FindMode(PlayedMode)?.BuildPages ?? [];
        IReadOnlyList<DefinitionId> tools = RoadTools.Of(this);
        return BuildMenu.Of([.. BuildableBy(side), .. tools], [.. pages.Select(page => page.Title)], id => Array.FindIndex(pages, page => RoadTools.IsTool(id)
            ? page.Groups.Contains(id == RoadTools.Track ? BuildGroup.Supply : BuildGroup.Logistics)
            : page.Holds(Buildings.Find(id)!)));
    }

    /// <summary>The roads of the Match mode played; null in one without any.</summary>
    public RoadsDefinition? Roads => FindMode(PlayedMode)?.Roads;

    /// <summary>The Carts of the Match mode played; null in one without any.</summary>
    public CartsDefinition? Carts => FindMode(PlayedMode)?.Carts;

    /// <summary>The offers between Sides of the Match mode played; null in one without any.</summary>
    public OffersDefinition? Offers => FindMode(PlayedMode)?.Offers;

    /// <summary>
    /// The Units <paramref name="side"/> can have, in catalogue order: those its Faction opens with and
    /// those its HQ and buildings make, bring, house as a Hero or Retrain.
    /// </summary>
    public IReadOnlyList<UnitDefinition> UnitsOf(SideId side)
    {
        FactionRecord faction = FactionOf(side);
        HashSet<string> ids = [];
        foreach (OpeningUnits opening in faction.OpeningUnits)
        {
            ids.Add(opening.Unit.Value);
        }

        AddUnitsOf(faction.Hq, ids);
        foreach (DefinitionId building in faction.Buildings)
        {
            AddUnitsOf(building, ids);
        }

        List<UnitDefinition> units = [];
        foreach (UnitDefinition unit in Units.All)
        {
            if (ids.Contains(unit.Id) && !(IsCombatOff && unit.ToRecord().IsOnlyForHarm))
            {
                units.Add(unit);
            }
        }

        return units;
    }

    private void AddUnitsOf(DefinitionId id, HashSet<string> units)
    {
        if (Buildings.Find(id) is not BuildingDefinition building)
        {
            return;
        }

        units.UnionWith(building.Produces);
        units.Add(building.ArrivingUnit);
        units.Add(building.Hero);
        foreach (RetrainDefinition change in building.Retrains)
        {
            units.Add(change.From);
            units.Add(change.To);
        }
    }

    /// <summary>The Faction's name for the player, or its id when the match rules author no such Faction.</summary>
    public string GetFactionDisplayName(DefinitionId id) => GetFactionDefinition(id)?.DisplayName ?? id.Value;

    /// <summary>The rules of <paramref name="side"/>'s Faction that show a Rule state.</summary>
    public IEnumerable<RuleDefinition> RulesOf(SideId side) => GetFactionDefinition(FactionOf(side).Id)?.Rules.Where(rule => !(IsCombatOff && rule is HoardDefinition)) ?? [];

    /// <summary>The mood of <paramref name="side"/> as it is worded: its Faction's own, or that of living people in the Match mode played. Null in a mode without people.</summary>
    public MoodDefinition? MoodOf(SideId side) => FindMode(PlayedMode)?.People is not PeopleDefinition people ? null : GetFactionDefinition(FactionOf(side).Id)?.Mood ?? people.Mood;

    /// <summary>What <paramref name="side"/>'s Units want of <paramref name="kind"/> as it is worded; null for what they don't want, and for meals.</summary>
    public NeedDefinition? NeedOf(SideId side, NeedKind kind) => System.Array.Find(GetFactionDefinition(FactionOf(side).Id)?.Needs ?? [], need => need.Kind == kind);

    /// <summary>"Robots": who the Units of <paramref name="side"/> are.</summary>
    public string PeopleOf(SideId side) => GetFactionDefinition(FactionOf(side).Id)?.People is { Length: > 0 } people ? people : "people";

    /// <summary>How the rule <paramref name="rule"/> of <paramref name="side"/>'s Faction is worded; null when it authors none.</summary>
    public RuleDefinition? GetRule(SideId side, DefinitionId rule)
    {
        foreach (RuleDefinition authored in RulesOf(side))
        {
            if (authored.Rule == rule)
            {
                return authored;
            }
        }

        return null;
    }

    private FactionDefinition? GetFactionDefinition(DefinitionId id)
    {
        FactionDefinition[] authored = ((_rules ?? LoadDefaultRules()).FactionCatalog ?? LoadDefaultRules().FactionCatalog)?.Factions ?? [];
        return Array.Find(authored, faction => faction.Id == id.Value);
    }

    /// <summary>
    /// The name of the building where <paramref name="side"/>'s Units whose weapon fires
    /// <paramref name="weaponGood"/> Rearm; null when its Faction has none. Where Units fill Packs any building with the Good does, so it names no single one.
    /// </summary>
    public string? GetRearmBuildingName(SideId side, DefinitionId? weaponGood)
    {
        if (FindMode(PlayedMode)?.Supply != null && (weaponGood ?? FactionOf(side).Food?.Good) is { } needed)
        {
            return $"{Goods.GetDisplayName(needed)} store";
        }

        if (weaponGood is not { } good)
        {
            return null;
        }

        foreach (DefinitionId id in FactionOf(side).Buildings)
        {
            if (Buildings.Find(id) is BuildingDefinition building && AuthoredGoods.ToOptionalId(building.RearmGood) == good)
            {
                return building.DisplayName;
            }
        }

        return null;
    }
}

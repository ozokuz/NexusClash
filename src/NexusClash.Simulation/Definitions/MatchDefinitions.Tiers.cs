using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>What each Faction may build and make at which Tier of a Match mode.</summary>
public sealed partial class MatchDefinitions
{
    private readonly Dictionary<(DefinitionId Mode, DefinitionId Faction), BuildRights> _rights = [];

    /// <summary>What a Side of <paramref name="faction"/> may build and make in <paramref name="mode"/>, the default one when null.</summary>
    public BuildRights RightsOf(DefinitionId faction, DefinitionId? mode = null) => _rights[(ModeOrDefault(mode).Id, faction)];

    private void ValidateTiers(MatchModeRecord mode)
    {
        foreach (FactionRecord faction in Factions)
        {
            _rights.Add((mode.Id, faction.Id), new BuildRights(this, mode, faction));
        }

        if (mode.Tiers is not TiersRecord tiers)
        {
            return;
        }

        string owner = $"The Tiers of Match mode \"{mode.Id}\"";
        if (mode.Stores == null || tiers.Steps.Count == 0 || !(tiers.UpgradeSeconds > 0f) || tiers.Steps.Select(tier => tier.Id).Distinct().Count() != tiers.Steps.Count)
        {
            throw new ArgumentException($"{owner} need trays and Depots to be paid from, a time the HQ stays closed, and an id each.");
        }

        foreach (TierRecord tier in tiers.Steps)
        {
            RequireOpenable(tier.Opens, owner);
        }

        foreach (FactionRecord faction in Factions)
        {
            ValidateTiers(tiers, faction, RightsOf(faction.Id, mode.Id), $"{owner} for Faction \"{faction.Id}\"");
        }
    }

    private void ValidateTiers(TiersRecord tiers, FactionRecord faction, BuildRights rights, string owner)
    {
        foreach (FactionTierRecord own in faction.Tiers)
        {
            RequireOpenable(own.Opens, owner);
            if (tiers.Steps.All(tier => tier.Id != own.Tier))
            {
                throw new ArgumentException($"{owner} change a Tier \"{own.Tier}\" that isn't one.");
            }
        }

        for (int i = 0; i < rights.Tiers.Count; i++)
        {
            TierRecord tier = rights.Tiers[i];
            if (tier.UnitCap <= 0 || (tier.Bill.Count == 0) != (i == 0) || tier.Needs.Any(need => need.Kind == TierNeedKind.None || !Enum.IsDefined(need.Kind)))
            {
                throw new ArgumentException($"{owner} have \"{tier.Id}\" without a Unit cap, with a need that is none, or with a Bill where the first Tier, and only that, has none.");
            }

            HashSet<DefinitionId> asked = [];
            foreach (BillLineRecord line in tier.Bill)
            {
                if (line.Choices.Count == 0)
                {
                    throw new ArgumentException($"{owner} have a line on the Bill of \"{tier.Id}\" that nothing pays.");
                }

                foreach (GoodAmount choice in line.Choices)
                {
                    RequireGood(choice.Good, owner);
                    if (choice.Amount <= 0 || !asked.Add(choice.Good))
                    {
                        throw new ArgumentException($"{owner} ask for \"{choice.Good}\" twice or for none of it on the Bill of \"{tier.Id}\".");
                    }
                }
            }
        }
    }

    private void RequireOpenable(ValueList<DefinitionId> ids, string owner)
    {
        foreach (DefinitionId id in ids)
        {
            if (!IsOpenable(id))
            {
                throw new ArgumentException($"{owner} open \"{id}\", which is nothing one can build or make.");
            }
        }
    }

    private bool IsOpenable(DefinitionId id) => HasBuilding(id) || HasUnit(id) || _recipesById.ContainsKey(id) || BuildRights.IsWord(id);

    /// <summary>Adds what the Bills of <paramref name="tiers"/> may be paid with by <paramref name="faction"/>.</summary>
    private static void AddBills(HashSet<DefinitionId> goods, TiersRecord? tiers, FactionRecord faction)
    {
        foreach (TierRecord tier in tiers?.Steps ?? [])
        {
            ValueList<BillLineRecord> bill = faction.Tiers.FirstOrDefault(own => own.Tier == tier.Id)?.Bill ?? tier.Bill;
            foreach (BillLineRecord line in bill)
            {
                goods.UnionWith(line.Choices.Select(choice => choice.Good));
            }
        }
    }

    /// <summary><paramref name="tiers"/> naming only what a match holds, whose Goods, Units, buildings and recipes are given.</summary>
    private static TiersRecord TrimTiers(TiersRecord tiers, Func<DefinitionId, bool> isHeld, Func<DefinitionId, bool> isGood) => tiers with
    {
        Steps =
        [
            // The Bill of the mode stays only where a Faction of the match pays it: the others name their own.
            .. tiers.Steps.Select(tier => tier with { Opens = [.. tier.Opens.Where(isHeld)], Bill = [.. tier.Bill.Where(line => line.Choices.All(choice => isGood(choice.Good)))] }),
        ],
    };
}

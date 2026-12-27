using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Definitions;

/// <summary>Checks the Choices, effects and parts of Glades, each by itself. What goes together the generator asks <see cref="GladeFit"/>.</summary>
public sealed partial class MatchDefinitions
{
    private void ValidateChoices(MatchModeRecord mode, GladesRecord glades, IEnumerable<GladeChoiceRecord> all, bool hasClock, string name)
    {
        HashSet<DefinitionId> choices = [];
        foreach (GladeChoiceRecord choice in all)
        {
            RequireSane(Enum.IsDefined(choice.Manner), name);
            RequireSane(choices.Add(choice.Id) && choice is { Crew: >= 0, Seconds: >= 0, Fighters: >= 0, FightersReach: >= 0f, Times: >= 1 }
                && (glades.Camp == null || choice.BeatsCreatures || (choice.Seconds >= 1 && (choice.Fighters >= 1 || choice.Crew >= 1))), name);

            // Where nothing can be attacked, force is no answer.
            RequireSane(choice.IsPeaceful || (!mode.IsCombatOff && choice.Price.Count == 0), name);
            RequireSane(choice is { StormSeconds: >= 0, MostCrew: >= 0 } && (glades.Camp != null || choice is { KeepsCrew: false, NeedsStillness: false, StormSeconds: 0, NeedsSecondLane: false, MostCrew: 0 }), name);
            RequireSane((choice.StormSeconds == 0 || mode.Weather != null) && (!choice.NeedsStillness || hasClock) && (choice.MostCrew == 0 || choice.MostCrew >= choice.Crew), name);
            RequireSane(!choice.HoldsToClock || (hasClock && choice.IsPeaceful && glades.Camp != null), name);
            foreach (GladePriceRecord price in choice.Price)
            {
                RequireSane(price.Amount >= 1 && price.Otherwise is null or { Amount: >= 1 }, name);
                RequireGood(price.Good, name);
                foreach (DefinitionId good in price.Scarcest)
                {
                    RequireGood(good, name);
                }

                if (price.Otherwise is GoodAmount certain)
                {
                    RequireGood(certain.Good, name);
                }
            }

            // A cart holds one Good only.
            RequireSane(choice.LeastShare == 0 || (choice.LeastShare > 0 && glades.Survey != null && !choice.CanShare && choice.Price.Count == 1), name);
            RequireSane(glades.Survey == null || (choice.Price.Count <= 1 && choice.Price.All(price => price.Amount <= glades.Survey.CartLoad && !(price.Otherwise?.Amount > glades.Survey.CartLoad))), name);
        }
    }

    private void ValidateEffects(MatchModeRecord mode, IEnumerable<EventEffect> effects, GladeRecord? glade, string name)
    {
        foreach (EventEffect effect in effects)
        {
            effect.RequireSane(name, mode);
            foreach (BurdenRecord burden in effect.Burdens)
            {
                burden.Relic?.RequireSane(name, mode);
            }

            RequireSane(effect.Units.All(unit => Units.Any(each => each.Id == unit && each.Hero == null)), name);
            foreach (GoodAmount good in effect.Goods)
            {
                RequireGood(good.Good, name);
            }

            if (effect is Events.Effects.OpenWay { Gate: DefinitionId gate })
            {
                RequireSane(GetBuilding(gate).Gate != null, name);
            }

            if (effect is Events.Effects.SettleInGlade settle)
            {
                BuildingRecord building = GetBuilding(settle.Building);
                RequireSane(glade != null && building.WidthCells <= glade.WidthCells && building.DepthCells <= glade.DepthCells, name);
            }
        }
    }

    private void ValidateParts(MatchModeRecord mode, GladesRecord glades)
    {
        if (glades.Parts is not GladePartsRecord parts)
        {
            return;
        }

        string owner = $"The parts of Glades of Match mode \"{mode.Id}\"";
        RequireSane(parts is { CombinedPercent: >= 0 and <= 100, TwistPercent: >= 0 and <= 100, FavourPercent: >= 0 and <= 100, MostChoices: >= 1, LeastCamps: >= 0 } && parts.LeastValue <= parts.MostValue && parts.Prizes.Count > 0, owner);
        RequireSane(parts.All.Select(part => part.Id).Distinct().Count() == parts.All.Count() && parts.Hints.All(hint => hint.Tags.Count > 0) && parts.Clashes.All(clash => clash.One != clash.Other), owner);
        foreach (GladePartRecord part in parts.All)
        {
            string name = $"\"{part.Id}\", a part of Glades of Match mode \"{mode.Id}\",";
            RequireSane(part.Weight >= 0, name);
            foreach (DefinitionId environment in part.Environments)
            {
                EnvironmentOrDefault(environment);
            }

            ValidateEffects(mode, part.Effects.SelectMany(effect => effect.WithParts()), glade: null, name);
        }

        foreach (GladeTwistRecord twist in parts.Twists)
        {
            RequireSane(twist is { BegunPercent: >= 1 and <= 100, ClosesAfterSeconds: >= 0, StormSeconds: >= 0 } && (twist.StormSeconds == 0 || mode.Weather != null) && (!twist.HasTenant || parts.Tenants.Count > 0), $"Twist \"{twist.Id}\"");
        }

        foreach (GladeTenantRecord tenant in parts.Tenants)
        {
            string name = $"\"{tenant.Id}\", which moves into Glades,";
            RequireSane(tenant.TimePercent >= 100 && tenant.Choices.Any(choice => choice.IsPeaceful) && tenant.Choices.All(choice => choice.LeavesOthers && choice.Faction == null && choice.Times == 1), name);
            ValidateChoices(mode, glades, tenant.Choices, hasClock: false, name);
            ValidateEffects(mode, tenant.Choices.SelectMany(choice => choice.Effects).SelectMany(effect => effect.WithParts()), glade: null, name);
        }
    }
}

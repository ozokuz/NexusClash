using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Economy;

/// <summary>Something that affects buildings of a player for a while.</summary>
/// <param name="Source">The id of the card, or of the shock.</param>
/// <param name="IsShock">Whether it is a shock of the world rather than a card.</param>
/// <param name="Cards">The cards in play it stands for; none for a shock.</param>
/// <param name="Buildings">The buildings it affects; none for one at a stake or at a place that Freight passes.</param>
/// <param name="Place">Where to look for it: the first building, the stake or the place.</param>
/// <param name="StartsInSeconds">How long until it begins; 0 while it works.</param>
/// <param name="SecondsLeft">How long it still lasts; null for one that something has to end.</param>
/// <param name="IsAfter">True in its aftermath.</param>
public sealed record BuildingEffect(
    DefinitionId Source, bool IsShock, ValueList<EntityId> Cards, ValueList<EntityId> Buildings, Vector3 Place, float StartsInSeconds, float? SecondsLeft, bool IsAfter = false)
{
    /// <summary>Of how many buildings the Freight passes it, for a toll; 0 for anything else.</summary>
    public int Tolled { get; init; }

    /// <summary>True for one that begins later.</summary>
    public bool IsComing => StartsInSeconds > 0f;
}

/// <summary>
/// The list of everything that affects a player's buildings now, worked out from a <see cref="MatchView"/> alone. A Scheme that is there for the player to find stays out of it, though the player is sent it: the list would give its
/// Tell away. A Strike or a forged stake is no such secret, as its victim is told of it at once. A card without an end on a whole Side, which is a Patent, is a rule and no passing effect, and stays out too.
/// </summary>
public static class BuildingEffects
{
    /// <summary>What affects the buildings and stakes of <paramref name="own"/>, the Sides the viewer gives Orders for: what ends first comes first, and what doesn't run out last.</summary>
    public static IReadOnlyList<BuildingEffect> Of(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, IReadOnlyCollection<SideId> own)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(own);
        if (own.Count == 0 || definitions.ModeOrDefault(settings.Mode).Economy is not EconomyRecord economy)
        {
            return [];
        }

        BuildingView[] buildings = [.. view.Buildings.Where(building => own.Contains(building.Side))];
        List<BuildingEffect> effects = [];
        foreach (CardView card in view.Cards)
        {
            if (economy.FindCard(card.Card) is CardRecord record && EffectOf(view, definitions, settings, own, buildings, card, record) is BuildingEffect effect)
            {
                Add(effects, effect);
            }
        }

        if (view.Shocks?.Current is ShockView current && definitions.EnvironmentOrDefault(settings.Environment).Shocks.FirstOrDefault(each => each.Id == current.Shock) is ShockRecord shock)
        {
            BuildingView[] hit = [.. buildings.Where(building => ShockSources.IsHit(shock, current.IsHard, building, definitions) && !IsCovered(view, economy, building.Id))];
            if (hit.Length > 0)
            {
                effects.Add(new BuildingEffect(shock.Id, true, [], [.. hit.Select(building => building.Id)], hit[0].Position, 0f, current.SecondsLeft));
            }
        }

        return [.. effects.OrderBy(effect => effect.SecondsLeft ?? float.MaxValue)];
    }

    private static BuildingEffect? EffectOf(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, IReadOnlyCollection<SideId> own, BuildingView[] buildings, CardView card, CardRecord record)
    {
        BuildingEffect effect = new(card.Card, false, [card.Id], [], default, card.StartsInSeconds, card.SecondsLeft, card.IsAfter);
        CardTarget target = card.Target;
        if (!target.Building.IsNone)
        {
            return buildings.FirstOrDefault(building => building.Id == target.Building) is BuildingView on ? effect with { Buildings = [on.Id], Place = on.Position } : null;
        }

        if (!target.Stake.IsNone)
        {
            return view.Land?.Stakes.FirstOrDefault(stake => stake.Id == target.Stake) is StakeView stake && own.Contains(stake.Side) ? effect with { Place = stake.Position } : null;
        }

        if (target.Ground is Vector3 ground)
        {
            // A gate is found on the Map. Once somebody has found out who put it there, or for whoever did, it is no secret.
            bool isSecret = view.Tells.Any(tell => tell.Id == card.Id);
            int tolled = !isSecret && record.EffectOf<TollFreight>() is TollFreight toll ? own.Sum(side => LandPreview.FreightPassing(view, definitions, settings, side, ground, toll.Width).Own) : 0;
            return tolled > 0 ? effect with { Place = ground, Tolled = tolled } : null;
        }

        // One a rival played on the whole Side has its Tell at the HQ, and is only for the player to find.
        if (target.Side is not SideId whole || record.Target == CardTargetKind.RivalSide || card.SecondsLeft == null)
        {
            return null;
        }

        SideId owner = view.OwnerOf(whole);
        BuildingView[] changed = [.. buildings.Where(building => view.OwnerOf(building.Side) == owner && record.Effects.Any(each => each.ShowsAt(definitions.GetBuilding(building.Definition), definitions)))];
        return changed.Length > 0 ? effect with { Buildings = [.. changed.Select(building => building.Id)], Place = changed[0].Position } : null;
    }

    /// <summary>Puts <paramref name="effect"/> together with one that is the same at other buildings, such as a Cover at each Station.</summary>
    private static void Add(List<BuildingEffect> effects, BuildingEffect effect)
    {
        int same = effect.Buildings.Count == 0 ? -1 : effects.FindIndex(each => each.Buildings.Count > 0 && each.Source == effect.Source && each.IsAfter == effect.IsAfter
            && each.StartsInSeconds == effect.StartsInSeconds && each.SecondsLeft == effect.SecondsLeft);
        if (same < 0)
        {
            effects.Add(effect);
            return;
        }

        effects[same] = effects[same] with { Cards = [.. effects[same].Cards, .. effect.Cards], Buildings = [.. effects[same].Buildings, .. effect.Buildings] };
    }

    /// <summary>True while a card has <paramref name="building"/> work on through shocks, as the Cover does.</summary>
    public static bool IsCovered(MatchView view, EconomyRecord economy, EntityId building)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(economy);
        return view.Cards.Any(card => card.Target.Building == building && card.IsWorking && economy.FindCard(card.Card)?.EffectOf<WorkThroughShocks>() != null);
    }
}

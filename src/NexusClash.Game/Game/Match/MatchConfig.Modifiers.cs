using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;
using NexusClash.World.Environments;

namespace NexusClash.Match;

/// <summary>What the Host changed about the world of the match (ADR 0060).</summary>
public sealed partial class MatchConfig
{
    private static readonly Dictionary<(DefinitionId Environment, DefinitionId Mode), WorldModifier[]> _offeredModifiers = [];

    /// <summary>What the Host changed about the world of this match.</summary>
    public ValueList<WorldModifier> Modifiers = [];

    private ((EnvironmentDefinition World, ValueList<WorldModifier> Modifiers, int Seed) For, EnvironmentDefinition World)? _modifiedEnvironment;

    /// <summary>Every modifier that changes something in <paramref name="environment"/> in Match mode <paramref name="mode"/>; none where this build lacks one of them.</summary>
    public static IReadOnlyList<WorldModifier> OfferedModifiers(DefinitionId environment, DefinitionId mode)
    {
        if (_offeredModifiers.TryGetValue((environment, mode), out WorldModifier[]? known))
        {
            return known;
        }

        WorldModifier[] offered = FindEnvironment(environment) is { } world && FindMode(mode) is { } played
            ? [.. WorldModifiers.OfferedIn(world.ToRecord(), played.ToRecord(), GoodRecordsOf(FromRules(LoadDefaultRules())), [.. AvailableEnvironments.Select(each => each.ToRecord())])]
            : [];
        _offeredModifiers.Add((environment, mode), offered);
        return offered;
    }

    /// <summary>The words of <paramref name="modifier"/>; null when this build has none for it.</summary>
    public static WorldModifierDefinition? FindModifier(WorldModifier modifier) => Array.Find(LoadDefaultRules().EnvironmentCatalog?.Modifiers ?? [], known => known.Kind == modifier.Kind);

    /// <summary>The name of <paramref name="modifier"/> for the player.</summary>
    public static string GetModifierDisplayName(WorldModifier modifier) => string.Format(
        System.Globalization.CultureInfo.InvariantCulture,
        FindModifier(modifier)?.DisplayName ?? modifier.Kind.ToString(),
        modifier.Of is not DefinitionId of ? string.Empty : modifier.Kind == WorldModifierKind.OneVein ? FromRules(LoadDefaultRules()).Goods.GetDisplayName(of) : GetEnvironmentDisplayName(of));

    private static GoodRecord[] GoodRecordsOf(MatchConfig config) => [.. config.Goods.All.Select(config.GetGoodDefinition).OfType<GoodDefinition>().Select(good => good.ToRecord())];

    /// <summary>The world as it is authored, as the simulation plays it with this match's <see cref="Modifiers"/>.</summary>
    private EnvironmentRecord Modified(EnvironmentRecord authored) => Modifiers.Count == 0 ? authored
        : WorldModifiers.Apply(authored, Modifiers, AsPlayed(ModesOf(_rules ?? LoadDefaultRules()).First(mode => mode.Id == PlayedMode.Value)), GoodRecordsOf(this), [.. Worlds.Select(world => world.ToRecord())], MapSeed);

    private EnvironmentDefinition[] Worlds => EnvironmentsOf(_rules ?? LoadDefaultRules());

    /// <summary><paramref name="authored"/> with the words and the looks of the Storms that <see cref="Modifiers"/> brought it.</summary>
    private EnvironmentDefinition WithItsStorms(EnvironmentDefinition authored)
    {
        if (authored.Storm == null || !Modifiers.Any(modifier => modifier.Kind is WorldModifierKind.BorrowedStorm or WorldModifierKind.SilentOmen))
        {
            return authored;
        }

        if (_modifiedEnvironment is { } made && made.For.Equals((authored, Modifiers, MapSeed)))
        {
            return made.World;
        }

        if (Modified(authored.ToRecord()) is not { Storm: { } played } world)
        {
            return authored;
        }

        // The record says which Hazards there are, in which order and when.
        HazardDefinition[] known = [.. authored.Storm.Hazards, .. Worlds.SelectMany(each => each.Storm?.Hazards ?? [])];
        EnvironmentDefinition? lender = Modifiers.FirstOrDefault(modifier => modifier.Kind == WorldModifierKind.BorrowedStorm).Of is DefinitionId other ? Find(Worlds, other) : null;
        var storm = (StormDefinition)(lender?.Storm ?? authored.Storm).Duplicate();
        storm.Round = played.Round;
        storm.IsSilent = played.IsSilent;
        storm.DisplayName = played.IsSilent ? "Storm" : storm.DisplayName;
        storm.Hazards = [.. played.Hazards.Select(hazard => WithTurns(Array.Find(known, each => each.ToRecord() with { Turns = [] } == hazard with { Turns = [] })!, [.. hazard.Turns]))];
        CoverKindDefinition[] own = [.. authored.Covers, .. CoversOnlyIn(authored)];
        var changed = (EnvironmentDefinition)authored.Duplicate();
        changed.Storm = storm;
        changed.Covers = [.. authored.Covers, .. Worlds.SelectMany(each => each.Covers.Concat(CoversOnlyIn(each))).DistinctBy(kind => kind.Id).Where(kind => own.All(each => each.Id != kind.Id) && world.Covers.Any(each => each.Id == new DefinitionId(kind.Id)))];
        _modifiedEnvironment = ((authored, Modifiers, MapSeed), changed);
        return changed;
    }

    private IEnumerable<CoverKindDefinition> CoversOnlyIn(EnvironmentDefinition world) => world.Modes.Where(mode => mode.Mode == PlayedMode.Value).SelectMany(mode => mode.Covers);

    private static HazardDefinition WithTurns(HazardDefinition hazard, int[] turns)
    {
        if (hazard.Turns.SequenceEqual(turns))
        {
            return hazard;
        }

        var changed = (HazardDefinition)hazard.Duplicate();
        changed.Turns = turns;
        return changed;
    }
}

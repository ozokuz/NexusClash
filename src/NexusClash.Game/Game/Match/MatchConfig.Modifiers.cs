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

    private ((EnvironmentDefinition World, ValueList<WorldModifier> Modifiers) For, EnvironmentDefinition World)? _modifiedEnvironment;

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
        modifier.StormOf is DefinitionId world ? GetEnvironmentDisplayName(world) : string.Empty);

    private static GoodRecord[] GoodRecordsOf(MatchConfig config) => [.. config.Goods.All.Select(config.GetGoodDefinition).OfType<GoodDefinition>().Select(good => good.ToRecord())];

    /// <summary>The world as it is authored, as the simulation plays it with this match's <see cref="Modifiers"/>.</summary>
    private EnvironmentRecord Modified(EnvironmentRecord authored) => Modifiers.Count == 0 ? authored
        : WorldModifiers.Apply(authored, Modifiers, AsPlayed(ModesOf(_rules ?? LoadDefaultRules()).First(mode => mode.Id == PlayedMode.Value)), GoodRecordsOf(this), FindWorldRecord);

    private EnvironmentRecord? FindWorldRecord(DefinitionId id) => Find(EnvironmentsOf(_rules ?? LoadDefaultRules()), id)?.ToRecord();

    /// <summary><paramref name="authored"/> with the words and the looks of a borrowed Storm.</summary>
    private EnvironmentDefinition WithBorrowedStorm(EnvironmentDefinition authored)
    {
        if (Modifiers.FirstOrDefault(modifier => modifier.Kind == WorldModifierKind.BorrowedStorm).StormOf is not DefinitionId other
            || Find(EnvironmentsOf(_rules ?? LoadDefaultRules()), other) is not { Storm: { } storm } lender || Modified(authored.ToRecord()) is not { Storm: { } played } world)
        {
            return authored;
        }

        if (_modifiedEnvironment is { } made && made.For.Equals((authored, Modifiers)))
        {
            return made.World;
        }

        // The record says which Hazards there are, in which order and when.
        HazardDefinition[] known = [.. authored.Storm?.Hazards ?? [], .. storm.Hazards];
        var borrowed = (StormDefinition)storm.Duplicate();
        borrowed.Round = played.Round;
        borrowed.Hazards = [.. played.Hazards.Select(hazard => WithTurns(Array.Find(known, each => each.Id == hazard.Id.Value && each.FloodClosed != 0 == (hazard.Flood != null))!, [.. hazard.Turns]))];
        CoverKindDefinition[] covers = [.. lender.Covers, .. lender.Modes.Where(own => own.Mode == PlayedMode.Value).SelectMany(own => own.Covers)];
        CoverKindDefinition[] own = [.. authored.Covers, .. authored.Modes.Where(mode => mode.Mode == PlayedMode.Value).SelectMany(mode => mode.Covers)];
        var changed = (EnvironmentDefinition)authored.Duplicate();
        changed.Storm = borrowed;
        changed.Covers = [.. authored.Covers, .. covers.Where(kind => own.All(each => each.Id != kind.Id) && world.Covers.Any(each => each.Id == new DefinitionId(kind.Id)))];
        _modifiedEnvironment = ((authored, Modifiers), changed);
        return changed;
    }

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

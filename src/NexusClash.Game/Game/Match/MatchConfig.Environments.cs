using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Deposits;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Goods;
using NexusClash.World.Environments;
using NexusClash.World.MapGeneration;
using NexusClash.World.Places;

namespace NexusClash.Match;

public sealed partial class MatchConfig
{
    /// <summary>Every Environment this build has, the default one first.</summary>
    public static IReadOnlyList<EnvironmentDefinition> AvailableEnvironments => EnvironmentsOf(LoadDefaultRules());

    /// <summary>The Environment <paramref name="id"/>; null when this build has none.</summary>
    public static EnvironmentDefinition? FindEnvironment(DefinitionId id) => Find(EnvironmentsOf(LoadDefaultRules()), id);

    /// <summary>The Environment's name for the player, or its id when this build doesn't have it.</summary>
    public static string GetEnvironmentDisplayName(DefinitionId id) => FindEnvironment(id)?.DisplayName ?? id.Value;

    /// <summary>The Environment this match is played in; null plays in the default one.</summary>
    public DefinitionId? Environment;

    /// <summary>How the <see cref="Environment"/> of this match is authored, with the words and looks of a Storm it borrows.</summary>
    public EnvironmentDefinition PlayedEnvironment => Modifiers.Count == 0 ? AuthoredEnvironment : WithBorrowedStorm(AuthoredEnvironment);

    private EnvironmentDefinition AuthoredEnvironment
    {
        get
        {
            EnvironmentDefinition[] all = EnvironmentsOf(_rules ?? LoadDefaultRules());
            return (Environment is { } id ? Find(all, id) : all[0]) ?? throw new InvalidOperationException($"The match has no Environment \"{Environment}\".");
        }
    }

    /// <summary>How the Raw resources of this match's Maps are authored: those of its Environment in its Match mode.</summary>
    public IReadOnlyList<RawResourceDefinition> PlayedRawResources => PlayedEnvironment.RawResourcesIn(PlayedMode);

    /// <summary><see cref="PlayedEnvironment"/> as the simulation plays it in this match's Match mode.</summary>
    public EnvironmentRecord PlayedEnvironmentRecord => Modified(AuthoredEnvironment.ToRecord()).PlayedIn(PlayedMode);

    /// <summary>The clock by which ground of this match opens and closes, with its words and its look; null where all of it stays as it is.</summary>
    public TimedGroundDefinition? PlayedGround => PlayedEnvironment.TimedGroundIn(PlayedMode);

    /// <summary>The patience all Sides of this match share, with its words; null where nobody minds them.</summary>
    public PatienceDefinition? PlayedPatience => Array.Find(PlayedEnvironment.Modes, own => own.Mode == PlayedMode.Value)?.Patience;

    /// <summary>The fill of this match whose pieces every Storm moves; null where all stay.</summary>
    public FillDefinition? PlayedMovingFill => Array.Find(PlayedEnvironment.Modes, own => own.Mode == PlayedMode.Value)?.MovingFill?.Fill;

    /// <summary>The scene of this match's Deposits of <paramref name="good"/> when its Environment gives them one; null leaves them the Good's own.</summary>
    public PackedScene? EnvironmentDepositScene(DefinitionId good) => Array.Find([.. PlayedRawResources], raw => raw.Good == good.Value)?.DepositScene;

    /// <summary>What a Deposit of <paramref name="good"/> in this match looks like, and what its Good's definition says: as a piece of <paramref name="fill"/> when it is one.</summary>
    internal (GoodDefinition Definition, DepositLook Look) DepositLookOf(DefinitionId good, DefinitionId? fill)
    {
        GoodDefinition definition = GetGoodDefinition(good) ?? Deposit.GetGoodDefinition(good);
        PackedScene? scene = EnvironmentDepositScene(good);
        FillDefinition? piece = fill is { } id ? FindFill(id) : null;
        return (definition, piece != null ? DepositLook.Of(piece, scene ?? definition.DepositScene) : DepositLook.Of(Deposit.SceneOf(good, definition, scene)));
    }

    /// <summary>The fill <paramref name="id"/> of this match's Environment; null when it has no such one.</summary>
    public FillDefinition? FindFill(DefinitionId id) => Array.Find(PlayedEnvironment.FillsIn(PlayedMode), known => known.Id == id.Value);

    /// <summary>The special places of this match's Maps.</summary>
    public SpecialPlaceDefinition[] PlayedPlaces => PlayedEnvironment.PlacesIn(PlayedMode);

    /// <summary>The special place whose pieces are of <paramref name="fill"/>; null for what covers the Map.</summary>
    public SpecialPlaceDefinition? FindPlaceOf(DefinitionId fill) => Array.Find(PlayedPlaces, place => place.Fill == fill.Value);

    /// <summary>What a piece of what covers the Maps is called in any of the worlds, such as "tree" and "rock", in the order of the worlds.</summary>
    public static IEnumerable<string> PieceNames => AllFills.Where(fill => fill.CoversMap).Select(fill => fill.PieceName).Distinct();

    /// <summary>What the fill <paramref name="id"/> of any world is called; its id when none has it.</summary>
    public static string GetFillDisplayName(DefinitionId id) => AllFills.FirstOrDefault(fill => fill.Id == id.Value)?.DisplayName ?? id.Value;

    private static IEnumerable<FillDefinition> AllFills => AvailableEnvironments.SelectMany(world => world.Fills.Concat(world.Modes.SelectMany(mode => mode.Fills)));

    /// <summary>The colour of <paramref name="fill"/> on a Map drawn small: that of its look as one mass, or else of its Good.</summary>
    public static Color MapColourOf(FillRecord fill)
    {
        ArgumentNullException.ThrowIfNull(fill);
        return AllFills.FirstOrDefault(known => known.Id == fill.Id.Value)?.MassLook?.MapColour
            ?? GoodCatalog.GetMapColor(fill.Good);
    }

    /// <summary>The colour of the frozen ponds of a world with <paramref name="water"/> on a Map drawn small.</summary>
    public static Color MapColourOf(FrozenWaterRecord water) =>
        AvailableEnvironments.Select(world => world.Water).FirstOrDefault(known => known?.ToRecord() == water)?.MapColour ?? Colors.LightBlue;

    private static EnvironmentDefinition? Find(EnvironmentDefinition[] environments, DefinitionId id) => Array.Find(environments, environment => environment.Id == id.Value);

    /// <summary>The Environments of <paramref name="rules"/>; match rules that list none take the shipped ones.</summary>
    private static EnvironmentDefinition[] EnvironmentsOf(MatchRulesResource rules) =>
        (rules.EnvironmentCatalog ?? LoadDefaultRules().EnvironmentCatalog)?.Environments is { Length: > 0 } environments
            ? environments
            : throw new InvalidOperationException("The match rules have no Environments (EnvironmentCatalog).");
}

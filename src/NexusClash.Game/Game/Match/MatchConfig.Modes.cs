using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Match;

public sealed partial class MatchConfig
{
    /// <summary>Every Match mode this build has, the default one first, whether or not it is offered.</summary>
    public static IReadOnlyList<MatchModeDefinition> AvailableModes => ModesOf(LoadDefaultRules());

    /// <summary>The Match modes the Host may pick in Match setup.</summary>
    public static IReadOnlyList<MatchModeDefinition> OfferedModes => [.. Array.FindAll([.. AvailableModes], mode => mode.Offered)];

    /// <summary>The Match mode <paramref name="id"/>, offered or not; null when this build has none.</summary>
    public static MatchModeDefinition? FindMode(DefinitionId id) => Array.Find([.. AvailableModes], mode => mode.Id == id.Value);

    /// <summary>The Match mode's name for the player, or its id when this build doesn't have it.</summary>
    public static string GetModeDisplayName(DefinitionId id) => FindMode(id)?.DisplayName ?? id.Value;

    /// <summary>The characters a Bot can have in the Match mode <paramref name="mode"/>; empty when its Bots have none.</summary>
    public static IReadOnlyList<BotCharacterDefinition> CharactersIn(DefinitionId mode) => FindMode(mode) is { } found ? found.BusinessBot?.Characters ?? found.FieldBot?.Levels ?? [] : [];

    /// <summary>The character of a Bot that was given none in the Match mode <paramref name="mode"/>, where characters are levels; null where chance picks one.</summary>
    public static DefinitionId? UsualCharacterIn(DefinitionId mode) => FindMode(mode)?.FieldBot is { } levels ? new DefinitionId(levels.Usual) : null;

    /// <summary>The character of the Bot that plays <paramref name="side"/>; null for a player and for a Bot without one.</summary>
    public DefinitionId? CharacterOf(SideId side) => (int)side < Characters.Count ? Characters[(int)side] : null;

    /// <summary>The name of <see cref="CharacterOf"/> for the player; empty for none.</summary>
    public string CharacterNameOf(SideId side) =>
        CharacterOf(side) is DefinitionId id ? CharactersIn(PlayedMode).FirstOrDefault(character => character.Id == id.Value)?.DisplayName ?? id.Value : string.Empty;

    /// <summary>The Match mode this match is played in; null plays the default one.</summary>
    public DefinitionId? Mode;

    /// <summary>The id of the Match mode this match is played in, also when it is the default one.</summary>
    public DefinitionId PlayedMode => Mode ?? new DefinitionId(ModesOf(_rules ?? LoadDefaultRules())[0].Id);

    /// <summary>What that mode multiplies the numbers of Units by; null for nothing.</summary>
    public PaceDefinition? Pace => FindMode(PlayedMode)?.Pace;

    /// <summary>What the Host changed about the economy of that mode.</summary>
    public EconomySettings Economy = new();

    /// <summary>How many of that mode's Glades the Map has.</summary>
    public GladeAmount Glades = GladeAmount.Normal;

    /// <summary>How dangerous they may be.</summary>
    public GladeDangers GladeDangers = GladeDangers.All;

    /// <summary>That mode as this match plays it, with what the Host changed.</summary>
    public MatchModeRecord PlayedModeRecord => AsPlayed(ModesOf(_rules ?? LoadDefaultRules()).First(mode => mode.Id == PlayedMode.Value));

    /// <summary>What the prizes of Map events are worth in this match, in thousandths of what their cards say.</summary>
    public int PrizePerMille => (Economy.Events.Prizes, FindMode(PlayedMode)?.Events) switch
    {
        (EventPrizes.Small, { } events) => events.SmallPrizePerMille,
        (EventPrizes.Large, { } events) => events.LargePrizePerMille,
        _ => 1000,
    };

    private MatchModeRecord AsPlayed(MatchModeDefinition mode) => WorldModifiers.Apply(GladesRecord.Apply(Economy.Apply(mode.ToRecord()), Glades, GladeDangers), Modifiers);

    /// <summary>What the Factions as played were worked out for.</summary>
    private sealed record PlayedFor(DefinitionId Mode, DefinitionId? Environment, MapSettings Map, IReadOnlyList<DefinitionId> SideFactions, ValueList<WorldModifier> Modifiers);

    /// <summary>True when nobody can fight in this match.</summary>
    public bool IsCombatOff => Mode is DefinitionId mode && FindMode(mode) is { CombatOff: true };

    private (PlayedFor For, ValueList<FactionRecord> Factions)? _playedFactions;

    /// <summary><see cref="FactionOf"/> as this match plays it: with the buildings its Match mode adds, and without those that have no use in it, such as what is only for fighting when nobody can.</summary>
    public FactionRecord PlayedFactionOf(SideId side)
    {
        PlayedFor now = new(PlayedMode, Environment, MapSettings, SideFactions, Modifiers);
        if (_playedFactions is not { } played || played.For != now)
        {
            _playedFactions = played = (now, BuildMatchDefinitions().Factions);
        }

        DefinitionId id = FactionOf(side).Id;
        return played.Factions.First(one => one.Id == id);
    }

    /// <summary>What Heroes cost and count for in this match; null in a Match mode in which they are what they are elsewhere.</summary>
    public HeroRulesDefinition? HeroRules => Mode is DefinitionId mode ? FindMode(mode)?.Economy?.Heroes : null;

    /// <summary>What building <paramref name="id"/> costs in Credits in this match; 0 for one paid for in Goods.</summary>
    public int GetBuildingCredits(DefinitionId id) => Buildings.Find(id) is { IsHeroHome: true } ? HeroRules?.HomeCredits ?? 0 : 0;

    private readonly Dictionary<(AbilityDefinition Ability, float Cooldown), AbilityDefinition> _slowed = [];

    /// <summary>Whether each Match mode allows an ability in a slot, once asked: the HUD asks every frame.</summary>
    private readonly Dictionary<(MatchModeDefinition Mode, AbilityDefinition Ability, AbilitySlot Slot), bool> _allowed = [];

    /// <summary>
    /// The ability <paramref name="hero"/> has in <paramref name="slot"/> in this match, as it is in its Match mode; null for none, and for one the mode leaves out.
    /// </summary>
    public AbilityDefinition? AbilityOf(UnitDefinition hero, AbilitySlot slot)
    {
        AbilityDefinition? ability = hero.AbilityIn(slot);
        if (ability == null || Mode is not DefinitionId mode || FindMode(mode) is not { } played)
        {
            return ability;
        }

        ability = played.CombatOff ? ability.WithoutCombat ?? ability : ability;
        if (!_allowed.TryGetValue((played, ability, slot), out bool isAllowed))
        {
            isAllowed = played.ToRecord().Allows(ability.ToRecord(), slot);
            _allowed.Add((played, ability, slot), isAllowed);
        }

        if (!isAllowed)
        {
            return null;
        }

        return ability.Kind != AbilityKind.Passive && played.Economy?.Heroes is { } rules ? Slowed(ability, rules.SupportCooldownSeconds) : ability;
    }

    /// <summary><paramref name="ability"/> with the cooldown of the Match mode; the same one each time.</summary>
    private AbilityDefinition Slowed(AbilityDefinition ability, float cooldown)
    {
        if (!_slowed.TryGetValue((ability, cooldown), out AbilityDefinition? slowed))
        {
            slowed = (AbilityDefinition)ability.Duplicate();
            slowed.CooldownSeconds = cooldown;
            _slowed.Add((ability, cooldown), slowed);
        }

        return slowed;
    }

    /// <summary>The Match modes of <paramref name="rules"/>; match rules that list none take the shipped ones.</summary>
    private static MatchModeDefinition[] ModesOf(MatchRulesResource rules) => (rules.ModeCatalog ?? LoadDefaultRules().ModeCatalog)?.Modes ?? [];
}

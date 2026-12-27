using System.Linq;
using NexusClash.Cards;
using NexusClash.Glades;
using NexusClash.MapEvents;
using NexusClash.MapEvents.Stories;
using NexusClash.Peoples;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

public sealed partial class MatchConfig
{
    /// <summary>The Scheme <paramref name="id"/> of any Match mode; null when this build has none.</summary>
    public static SchemeDefinition? FindScheme(DefinitionId id) =>
        AvailableModes.SelectMany(mode => mode.Economy?.Schemes?.Catalogue ?? []).FirstOrDefault(scheme => scheme.Card?.Id == id.Value);

    /// <summary>The card <paramref name="id"/>, wherever it comes from; null when this build has none. The one place in the game that knows every catalogue.</summary>
    public static CardDefinition? FindCard(DefinitionId id) =>
        FindScheme(id)?.Card
            ?? AvailableModes.SelectMany(mode => mode.Economy?.Patents?.Catalogue ?? []).FirstOrDefault(patent => patent.Id == id.Value)
            ?? AvailableModes.Select(mode => mode.Economy?.Shocks?.Cover).FirstOrDefault(cover => cover?.Id == id.Value)
            ?? AvailableEnvironments.SelectMany(world => world.Shocks).SelectMany(shock => shock.AllCards).FirstOrDefault(card => card.Id == id.Value)
            ?? AvailableModes.SelectMany(mode => mode.Events?.Catalogue ?? []).SelectMany(each => each.Cards).FirstOrDefault(card => card.Id == id.Value)
            ?? AvailableModes.SelectMany(mode => mode.Glades?.Catalogue ?? []).SelectMany(each => each.Cards).FirstOrDefault(card => card.Id == id.Value);

    /// <summary>The Map event <paramref name="id"/> of any Match mode; null when this build has none.</summary>
    public static MapEventDefinition? FindMapEvent(DefinitionId id) => AvailableModes.SelectMany(mode => mode.Events?.Catalogue ?? []).FirstOrDefault(each => each.Id == id.Value);

    /// <summary>The chain of events <paramref name="id"/>; null when no mode has it.</summary>
    public static StoryDefinition? FindStory(DefinitionId id) => AvailableModes.SelectMany(mode => mode.Events?.Stories ?? []).FirstOrDefault(each => each.Id == id.Value);

    /// <summary>The event's name for the player, or its id when this build doesn't have it.</summary>
    public static string GetMapEventDisplayName(DefinitionId id) => FindMapEvent(id)?.DisplayName ?? id.Value;

    /// <summary>The neutral people <paramref name="id"/> of any Match mode; null when this build has none.</summary>
    public static NeutralPeopleDefinition? FindPeople(DefinitionId id) => AvailableModes.SelectMany(mode => mode.Events?.Peoples?.Catalogue ?? []).FirstOrDefault(each => each.Id == id.Value);

    /// <summary>The people's name for the player, or its id when this build doesn't have it.</summary>
    public static string GetPeopleDisplayName(DefinitionId id) => FindPeople(id)?.DisplayName ?? id.Value;

    /// <summary>The shock <paramref name="id"/> of any world; null when this build has none.</summary>
    public static ShockDefinition? FindShock(DefinitionId id) => AvailableEnvironments.SelectMany(world => world.Shocks).FirstOrDefault(shock => shock.Id == id.Value);

    /// <summary>The shock's name for the player, or its id when this build doesn't have it.</summary>
    public static string GetShockDisplayName(DefinitionId id) => FindShock(id)?.DisplayName ?? id.Value;

    /// <summary>The card's name for the player, or its id when this build doesn't have it.</summary>
    public static string GetCardDisplayName(DefinitionId id) => FindCard(id)?.DisplayName ?? id.Value;
}

using System.Linq;
using NexusClash.Cards;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

public sealed partial class MatchConfig
{
    /// <summary>The Scheme <paramref name="id"/> of any Match mode; null when this build has none.</summary>
    public static SchemeDefinition? FindScheme(DefinitionId id) =>
        AvailableModes.SelectMany(mode => mode.Economy?.Schemes?.Catalogue ?? []).FirstOrDefault(scheme => scheme.Card?.Id == id.Value);

    /// <summary>The card <paramref name="id"/>, wherever it comes from; null when this build has none. The one place in the game that knows every catalogue.</summary>
    public static CardDefinition? FindCard(DefinitionId id) =>
        FindScheme(id)?.Card ?? AvailableModes.SelectMany(mode => mode.Economy?.Patents?.Catalogue ?? []).FirstOrDefault(patent => patent.Id == id.Value);

    /// <summary>The card's name for the player, or its id when this build doesn't have it.</summary>
    public static string GetCardDisplayName(DefinitionId id) => FindCard(id)?.DisplayName ?? id.Value;
}

using System;
using System.Linq;
using NexusClash.Glades;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>What players see and read of the Glades of the mode that is played. Two modes may have a Glade of the same id with other Choices, so these ask the mode and not the whole build.</summary>
public sealed partial class MatchConfig
{
    private DefinitionId? _gladesOf;
    private GladesDefinition? _gladesPlayed;

    /// <summary>The Glades of <see cref="Mode"/>; null when it has none.</summary>
    public GladesDefinition? GladesPlayed
    {
        get
        {
            if (_gladesOf != Mode)
            {
                (_gladesOf, _gladesPlayed) = (Mode, Mode is DefinitionId mode ? FindMode(mode)?.Glades : null);
            }

            return _gladesPlayed;
        }
    }

    public GladeDefinition? FindGlade(DefinitionId id) => Array.Find(GladesPlayed?.Catalogue ?? [], each => each.Id == id.Value);

    public GladeCoverDefinition? FindGladeCover(DefinitionId id) => Array.Find(GladesPlayed?.Covers ?? [], each => each.Id == id.Value);

    public GladeSignDefinition? FindGladeSign(DefinitionId id) => GladesPlayed?.Catalogue.Select(each => each.Sign).FirstOrDefault(sign => sign?.Id == id.Value);

    /// <summary>Something one carries out of a Glade, by its id.</summary>
    public BurdenDefinition? FindBurden(DefinitionId id) => GladesPlayed?.Catalogue.SelectMany(each => each.Effects).OfType<HandOutDefinition>().Select(effect => effect.Burden).FirstOrDefault(burden => burden?.Id == id.Value);

    /// <summary>Who came to live on the steps of an HQ, by the id its effect gives.</summary>
    public LeaveGuestDefinition? FindGuest(DefinitionId id) =>
        GladesPlayed?.Catalogue.SelectMany(each => each.Effects).OfType<LeaveGuestDefinition>().FirstOrDefault(guest => guest.Guest == id.Value);
}

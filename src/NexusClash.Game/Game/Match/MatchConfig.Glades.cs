using System;
using System.Linq;
using Godot;
using NexusClash.Glades;
using NexusClash.MapEvents.Effects;
using NexusClash.Simulation.Definitions;
using NexusClash.World.Environments;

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

    /// <summary>What <paramref name="cover"/> looks like in the world of this match, and its gate if it has one.</summary>
    public (PackedScene? Look, PackedScene? Gate) GladeCoverLookOf(GladeCoverDefinition cover)
    {
        ArgumentNullException.ThrowIfNull(cover);
        EnvironmentLook? world = PlayedEnvironment.Look;
        return (
            world?.GladeCovers.TryGetValue(cover.Id, out PackedScene? look) == true ? look : cover.Look,
            world?.GladeGates.TryGetValue(cover.Id, out PackedScene? gate) == true ? gate : cover.Gate);
    }

    public GladeSignDefinition? FindGladeSign(DefinitionId id) => GladesPlayed?.Signs.FirstOrDefault(sign => sign.Id == id.Value);

    /// <summary>Something one carries out of a Glade, by its id.</summary>
    public BurdenDefinition? FindBurden(DefinitionId id) => GladesPlayed?.Effects.SelectMany(effect => effect.Burdens).FirstOrDefault(burden => burden.Id == id.Value);

    /// <summary>Who came to live on the steps of an HQ, by the id its effect gives.</summary>
    public LeaveGuestDefinition? FindGuest(DefinitionId id) =>
        GladesPlayed?.Effects.OfType<LeaveGuestDefinition>().FirstOrDefault(guest => guest.Guest == id.Value);
}

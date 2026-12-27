using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The characters of the Bots in Match setup: in a Match mode whose Bots have them, each Seat row lists every
/// character, after a Bot whose character is left to chance. Where characters are levels, nothing is left to chance.
/// </summary>
public sealed partial class MatchSetupPanel
{
    /// <summary>One item of a Seat row: who holds the Seat, and for a Bot its character, null when it has none or chance picks it.</summary>
    private readonly record struct SeatItem(SeatOccupant Occupant, BotCharacterDefinition? Character = null)
    {
        public DefinitionId? CharacterId => Character == null ? null : new DefinitionId(Character.Id);
    }

    /// <summary>Picks a Bot with <paramref name="character"/> (null: chance picks one) in <paramref name="side"/>'s Seat row, as the Host would.</summary>
    public void ChooseBot(SideId side, DefinitionId? character) =>
        SeatRow(side).Pick(SeatItems(side).FindIndex(item => item.Occupant == SeatOccupant.Bot && item.CharacterId == (character ?? MatchConfig.UsualCharacterIn(Settings.Mode))));

    /// <summary>The items of <paramref name="side"/>'s Seat row in the chosen Match mode, in order.</summary>
    private List<SeatItem> SeatItems(SideId side)
    {
        List<SeatItem> items = [];
        foreach (SeatOccupant occupant in SeatChoices(side))
        {
            if (occupant != SeatOccupant.Bot || MatchConfig.UsualCharacterIn(Settings.Mode) == null)
            {
                items.Add(new SeatItem(occupant));
            }

            if (occupant == SeatOccupant.Bot)
            {
                items.AddRange(Settings.CharacterChoices.Select(character => new SeatItem(occupant, character)));
            }
        }

        return items;
    }

    /// <summary>Lists who can hold <paramref name="side"/>'s Seat and selects who does.</summary>
    private void RefreshSeatRow(SideId side)
    {
        List<SeatItem> items = SeatItems(side);
        string[] names = [.. items.Select(NameOf)];
        if (!names.SequenceEqual(SeatRow(side).ItemNames))
        {
            SeatRow(side).SetItems(names);
            SeatRow(side).SetDescriptions(index => MatchSettingsDescriptions.Seat(side, SeatItems(side)[index].Occupant, SeatItems(side)[index].Character));
        }

        SeatRow(side).Select(Math.Max(0, items.FindIndex(item => item == ItemOf(side))));
    }

    /// <summary>Who holds <paramref name="side"/>'s Seat; a character this build doesn't have is left to chance.</summary>
    private SeatItem ItemOf(SideId side)
    {
        SeatOccupant occupant = Settings.Seats[side];
        return occupant != SeatOccupant.Bot ? new SeatItem(occupant)
            : new SeatItem(occupant, Settings.CharacterChoices.FirstOrDefault(character => character.Id == (Settings.CharacterOf(side) ?? MatchConfig.UsualCharacterIn(Settings.Mode))?.Value));
    }

    /// <summary>"Host", "Guest", "Bot", and in a Match mode with characters "Bot: Miller", "Bot: random" or "Bot: Hard".</summary>
    private string NameOf(SeatItem item)
    {
        string name = SeatOccupants.Name(item.Occupant);
        return item.Occupant != SeatOccupant.Bot || Settings.CharacterChoices.Count == 0 ? name : $"{name}: {item.Character?.DisplayName ?? "random"}";
    }
}

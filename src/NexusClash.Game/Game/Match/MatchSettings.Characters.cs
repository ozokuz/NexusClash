using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>The characters of the Bots in the Seats, for the Match modes whose Bots have one.</summary>
public sealed partial record MatchSettings
{
    private const string CharactersKey = "characters";

    /// <summary>
    /// The character of the Bot in each Seat, by id in Seat order. Null, like a Seat past its end, leaves it to
    /// chance, or is the usual one where characters are levels (<see cref="WithCharactersDrawn"/>). A Seat without a Bot, and a Match mode without characters, ignores it.
    /// </summary>
    public ValueList<DefinitionId?> Characters { get; init; } = [];

    /// <summary>True once chance has had its say: null in <see cref="Characters"/> now means that Seat has no character.</summary>
    public bool AreCharactersDrawn { get; init; }

    /// <summary>The characters a Bot can have in these settings' Match mode; empty when its Bots have none.</summary>
    public IReadOnlyList<BotCharacterDefinition> CharacterChoices => MatchConfig.CharactersIn(Mode);

    /// <summary>The character of the Bot in <paramref name="side"/>'s Seat; null while it is left to chance.</summary>
    public DefinitionId? CharacterOf(SideId side) => (int)side < Characters.Count ? Characters[(int)side] : null;

    /// <summary>These settings with <paramref name="character"/> for the Bot in <paramref name="side"/>'s Seat; null leaves it to chance.</summary>
    public MatchSettings WithCharacter(SideId side, DefinitionId? character)
    {
        var characters = new DefinitionId?[Math.Max(Characters.Count, (int)side + 1)];
        for (int i = 0; i < characters.Length; i++)
        {
            characters[i] = CharacterOf((SideId)i);
        }

        characters[(int)side] = character;
        return this with { Characters = [.. characters] };
    }

    /// <summary>
    /// These settings with a character for every Bot. Those left to chance are drawn from the Map seed, so Host and Guests
    /// draw the same without a message, and no two are alike while there are enough characters. Levels are not drawn: a Bot without one has the usual one.
    /// </summary>
    public MatchSettings WithCharactersDrawn()
    {
        if (AreCharactersDrawn)
        {
            return this;
        }

        DefinitionId? usual = MatchConfig.UsualCharacterIn(Mode);
        DefinitionId[] known = [.. CharacterChoices.Select(choice => new DefinitionId(choice.Id))];
        var drawn = new DefinitionId?[known.Length == 0 ? 0 : Seats.Count];
        for (int i = 0; i < drawn.Length; i++)
        {
            bool isBot = Seats[(SideId)i] == SeatOccupant.Bot;
            drawn[i] = isBot && CharacterOf((SideId)i) is DefinitionId named && known.Contains(named) ? named : isBot ? usual : null;
        }

        System.Random random = new(MapSeed);
        for (int i = 0; i < drawn.Length; i++)
        {
            if (Seats[(SideId)i] == SeatOccupant.Bot && drawn[i] == null)
            {
                int fewest = known.Min(one => drawn.Count(taken => taken == one));
                DefinitionId[] open = [.. known.Where(one => drawn.Count(taken => taken == one) == fewest)];
                drawn[i] = open[random.Next(open.Length)];
            }
        }

        return this with { Characters = [.. drawn], AreCharactersDrawn = true };
    }

    private static void WriteCharacters(ConfigFile file, string section, ValueList<DefinitionId?> characters) =>
        file.SetValue(section, CharactersKey, Array.ConvertAll<DefinitionId?, string>([.. characters], character => character?.Value ?? string.Empty));

    /// <summary>Reads the characters saved by <see cref="WriteCharacters"/>: one this build doesn't have is left to chance, and those past <paramref name="format"/>'s Seats are dropped.</summary>
    private static ValueList<DefinitionId?> ReadCharacters(ConfigFile file, string section, MatchFormat format, DefinitionId mode)
    {
        Variant value = file.GetValue(section, CharactersKey, Array.Empty<string>());
        if (value.VariantType != Variant.Type.PackedStringArray)
        {
            return [];
        }

        IReadOnlyList<BotCharacterDefinition> known = MatchConfig.CharactersIn(mode);
        return [.. value.AsStringArray().Take(MatchFormats.SideCount(format))
            .Select(id => known.Any(character => character.Id == id) ? new DefinitionId(id) : (DefinitionId?)null)];
    }
}

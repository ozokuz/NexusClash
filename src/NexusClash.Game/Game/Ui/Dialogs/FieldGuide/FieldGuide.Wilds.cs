using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Glades;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Peoples;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Ui.MapEvents;
using NexusClash.World.Places;

namespace NexusClash.Ui.Dialogs.FieldGuide;

/// <summary>
/// The pages about what nobody on the Map owns: Glades and their signs, Map events and neutral peoples. The signs, events and peoples are listed from the Resources, so a new one is in the guide by itself. A list
/// never says which Glade has a sign, what is inside one, or that an event is a later step of a story: all of that is for the player to find out.
/// </summary>
public sealed partial class FieldGuide
{
    private static Page[] WildPages() =>
    [
        new("Glades",
            "Behind a thick Cover lie Glades, with something inside that nobody has seen for a long time. White stones at the edge say how dangerous each is. One stone: nothing in there looks for a fight. Two: something begins once it is open, and a clock runs. Three: opening it changes the whole Map, and everybody hears who did it.\n\n"
            + "In Long Combined, click a Glade for its card. A Worker who listens at the edge for {Colony.Glades.ListenSeconds} seconds hears a sign. Then open a lane, pitch a Camp inside, and have brought what a Choice costs. The first bar that is full wins.\n\n"
            + "In Short Economy Glades are called, one at a time. Send one party with a loaded cart. The first {Market.Glades.Survey.MostAnswers} to arrive choose in that order and pay from the cart.\n\n"
            + "You can also leave a Glade shut. Some are better that way.",
            "Glades"),
        .. new[] { (GladeDanger.Quiet, "Glades", "one white stone", "Nothing in there looks for a fight. These tell you what to bring."), (GladeDanger.Perilous, "GladeCalled", "two white stones", "Think about who lives nearest before you open one: the clock doesn't ask who did."), (GladeDanger.Forbidden, "GladeBehindRocks", "three white stones", "No bird sings at any of them. Listen for what is there instead.") }
            .SelectMany(each => InParts($"Glade signs: {each.Item3}", each.Item2, $"{each.Item4} A sign belongs to the place, and rivals can hear it as well.", SignsOf(each.Item1), 4)),
        .. InParts("Glade signs: something is different", "GladeCalled", "Some Glades aren't as they usually are. One more sign says so, and never what it is: it can mean more than one thing. Leave room in your plan.", OddSigns(), 4),
        new("What comes out of Glades",
            "A creature does one thing, and its tooltip says what. Most don't look for a fight. Some can be fed, led away or sent home, which is cheaper than an army, and a few would stay with you.\n\n"
            + "Some things take both arms to carry. A Worker brings them home slowly and drops them when hurt, and then they are anybody's.\n\n"
            + "Relics come out of the worst Glades. Put one into a building and it works for you, and only from there. Each also has something you won't like. Anybody can come and carry it out again, or buy it if you put it on sale.\n\n"
            + "Where a Glade was, the ground stays. In Long Combined you can build something new there, if you know how.",
            "GladeBehindRocks"),
        .. InParts("Long Combined: animals", "Animals", "Animals belong to nobody. Each kind has one habit, and none attacks a base for sport. Click one to see what it does and what it leaves. Before a Storm they look for a safe place, some time before the Omen: watch where they go.", PlaceText.AnimalsOfEveryWorld(), 3),
        .. InParts("Long Combined: places worth moving for", "SpecialPlaces", "A few places change your plan when you find them. A Map has them about as far from every HQ. Once you have seen one, the Minimap shows a ring there for as long as something is left.", PlaceText.PlacesOfEveryWorld(), 3),
        new("Map events",
            "Now and then something happens on the Map, at a place that is as far for everybody. First you hear a Rumour: where it will be, and a line about what. Then the horn sounds. A notice at the right counts down, and a click on it opens the card, which says what to do, what you get, what happens if nobody does it, and how long there is.\n\n"
            + "You don't have to go. But look at what a rival would win.\n\n"
            + "Whoever won the last event hears no Rumour of the next. In Long Combined, nobody fights inside a ring of white stones, and an event lasts as long as the Calm. If it belongs to a story, it isn't over when it ends: the card remembers who did what.\n\n"
            + $"{KeyText.Of(GameActions.ToggleEvents)} shows the card and what can come in this match.",
            "MapEvents"),
        .. InParts("Map events: what can come", "MapEvents", "Which of these are in a match depends on the mode, the world and the Host. Nobody knows the order.", EventsByKind(), 4),
        new("Long Combined: neighbours",
            "Up to {Colony.Events.Peoples.Count} peoples live on the Map, and belong to nobody. {key:toggle_peoples} shows what each wants. Do all of it in a Weather cycle and they like you more.\n\n"
            + "From a liking of {Colony.Events.Peoples.FlagLiking} they fly the flag of the Side they like best. It brings {Colony.Events.Peoples.FlagRenown} Renown for as long as it flies, and what they give. Attack them, and all peoples hear of it.\n\n"
            + "With the right Technology a Worker can go there as your envoy, with a gift, and ask a favour. The richest gift stays, all others go home.\n\n"
            + "Whoever has {Colony.Events.Peoples.Victory.Renown} Renown and more than every rival, and keeps it through a whole Weather cycle, wins the match.",
            "Neighbours"),
        .. InParts("Long Combined: who the neighbours are", "NeighboursPanel", "Up to {Colony.Events.Peoples.Count} of these live on a Map.", ColonyPeoples().Select(people => $"{people.DisplayName}. {people.Fill(people.Description)}"), 3),
    ];

    /// <summary>As many pages as it takes to list <paramref name="entries"/>, so many on each, as the smallest screen has no room for more.</summary>
    private static IEnumerable<Page> InParts(string title, string picture, string intro, IEnumerable<string> entries, int most)
    {
        string[][] parts = [.. entries.Chunk(most)];
        return parts.Select((part, i) => new Page(parts.Length > 1 ? $"{title} {i + 1}/{parts.Length}" : title, string.Join("\n\n", part.Prepend(intro)), picture));
    }

    /// <summary>What can be heard at a Glade with that many stones, each once and by name.</summary>
    private static IEnumerable<string> SignsOf(GladeDanger danger) => MatchConfig.AvailableModes.SelectMany(mode => mode.Glades?.Catalogue ?? []).Where(glade => glade.Danger == danger)
        .Select(glade => glade.Sign).OfType<GladeSignDefinition>().DistinctBy(sign => sign.Id).OrderBy(sign => sign.DisplayName, StringComparer.Ordinal).Select(sign => $"{sign.DisplayName}: {sign.Meaning}");

    /// <summary>What tells that a Glade has a Twist, which never says which.</summary>
    private static IEnumerable<string> OddSigns() => MatchConfig.AvailableModes.SelectMany(mode => mode.Glades?.Parts?.Hints ?? []).Select(hint => hint.Sign).OfType<GladeSignDefinition>()
        .DistinctBy(sign => sign.Id).OrderBy(sign => sign.DisplayName, StringComparer.Ordinal).Select(sign => $"{sign.DisplayName}: {sign.Meaning}").Append("A stone in the grass: One white stone stands, and one lies beside it. Count again.");

    /// <summary>"Races: The Grain Fair, …" for each kind. Of a story only the first event is named.</summary>
    private static IEnumerable<string> EventsByKind()
    {
        List<MapEventsDefinition> modes = [.. MatchConfig.AvailableModes.Select(mode => mode.Events).OfType<MapEventsDefinition>()];
        HashSet<string> begins = [.. modes.SelectMany(events => events.Stories).Select(story => story.First?.Id ?? string.Empty)];
        return modes.SelectMany(events => events.Catalogue).Where(each => each.Kind != MapEventKind.Chain || begins.Contains(each.Id)).GroupBy(each => each.Kind).OrderBy(kind => kind.Key)
            .Select(kind => $"{MapEventText.KindName(kind.Key)}: {string.Join(", ", kind.Select(each => each.DisplayName).Distinct().Order(StringComparer.Ordinal))}");
    }

    private static IEnumerable<NeutralPeopleDefinition> ColonyPeoples() => MatchConfig.AvailableModes.SelectMany(mode => mode.Events?.Peoples?.Catalogue ?? []).DistinctBy(people => people.Id);
}

using System;
using System.Collections.Generic;
using NexusClash.Data;
using NexusClash.Factions;
using NexusClash.Match;

namespace NexusClash.Tools;

/// <summary>
/// Stand-ins for the planned Factions that aren't built yet, so screenshots and tests can show Match
/// setup with all 42. Each has the name, people, Rule in short and Heroes of
/// docs/ideas/factions-and-heroes.md on the roster of the default Faction. A stand-in is left out
/// once a Faction with its id ships.
/// </summary>
public static class PlannedFactions
{
    /// <summary>How many Factions the game is planned to have, the shipped ones included.</summary>
    public const int Total = 42;

    /// <summary>Lists the planned Factions after the shipped ones in the default match rules until the returned token is disposed.</summary>
    public static IDisposable Install()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        FactionCatalogResource? shipped = rules.FactionCatalog;
        List<FactionDefinition> factions = [.. MatchConfig.AvailableFactions];
        FactionDefinition roster = factions[0];
        foreach (FactionDefinition planned in CreateAll())
        {
            if (MatchConfig.IsAvailableFaction(new(planned.Id)))
            {
                continue;
            }

            planned.Hq = roster.Hq;
            planned.Buildings = roster.Buildings;
            planned.OpeningUnits = roster.OpeningUnits;
            planned.OpeningGoods = roster.OpeningGoods;
            planned.UnitCap = roster.UnitCap;
            planned.BotPlan = roster.BotPlan;
            factions.Add(planned);
        }

        rules.FactionCatalog = new FactionCatalogResource { Factions = [.. factions] };
        return new Restore(rules, shipped);
    }

    private static FactionDefinition[] CreateAll() =>
    [
        Planned("tailwrights", "Tailwrights", "Beavers", "Carve every weapon and wall from wood, and drop trees on enemies.", "Grandmother Bramble", "Skip Quicktail"),
        Planned("sylvaren", "Sylvaren", "Elves", "Buildings are grown and strengthen with age.", "Ithrenne Rootspeaker", "Caelith of the Last Arrow"),
        Planned("underkarn", "Underkarn", "Dwarves", "Dig buildings deeper instead of building more.", "Thane Brunhild Oathanvil", "Old Dregg Deepdelver"),
        Planned("snaggletooths", "Snaggletooths", "Goblins", "Build from the Scrap of everything destroyed.", "Boss Grizzik", "Auntie Fizz"),
        Planned("unresting", "Unresting", "Undead", "Raise the fallen of both sides.", "Marshal Oswin the Late", "Sister Pallor"),
        Planned("mycelate", "Mycelate", "Fungus folk", "Linked buildings share all damage.", "The Eldest Cap", "Mother Morel"),
        Planned("combhold", "Combhold", "Bees", "Buildings that touch power each other.", "Queen Amberlyn IV", "Sir Bumble of the Wax Gate"),
        Planned("windhoof", "Windhoof", "Centaurs", "The whole base packs up and moves.", "Khanra Swiftmane", "Old Tamsin Far-Road"),
        Planned("torrin", "Torrin", "Stone giants", "Six tall giants who sit down to become buildings.", "Mount Aldra", "Pebble"),
        Planned("brineguard", "Brineguard", "Octopuses in walking suits", "Losing the suit doesn't lose the pilot.", "Admiral Octavia Inkwell", "Doctor Mimsy"),
        Planned("echoveil", "Echoveil", "Bats", "See in pulses, through Cliffs.", "Duchess Noctelle", "Brother Sonar"),
        Planned("facetborn", "Facetborn", "Living crystals", "Triangles of Units form force fields.", "Vertex", "The Flawed One"),
        Planned("cogwick", "Cogwick", "Gnomes", "People never fight; their contraptions do.", "Professor Pim Sprocket", "Tilda Tock"),
        Planned("gorrakai", "Gorrakai", "Orcs", "Swear Oaths in public, get paid for keeping them.", "Warmother Ursha", "Skarn One-Drum"),
        Planned("blackquill", "Blackquill", "Crows", "Steal Goods from enemy Stockpiles.", "Captain Jackdaw Finch", "Madam Corvina"),
        Planned("gilded_mire", "Gilded Mire", "Toads", "Hire fighters on contracts that run out.", "Baron Bogsworth", "Lady Croakwell"),
        Planned("aeonshell", "Aeonshell", "Tortoises", "Build now, pay later.", "Elder Mossback", "Tempest Tock-Tock"),
        Planned("cinderhoard", "Cinderhoard", "Kobolds", "Unspent Goods make them stronger.", "Vexarra, the Waking Dream", "Skitch the Taxman"),
        Planned("rimefolk", "Rimefolk", "Penguins", "Stronger the closer they huddle.", "Emperor Augustin", "Pip Snowdrift"),
        Planned("pyrekin", "Pyrekin", "Living flame", "Units burn down and must be fed.", "Ashka Neverout", "Old Hearth"),
        Planned("gelatinate", "Gelatinate", "Slimes", "Eat a Good to change job, split on death.", "Big Glorp", "Duchess Aspic"),
        Planned("silkbound", "Silkbound", "Spiders", "Ride cables strung between Spindles.", "Matriarch Velisse", "Dapper Longlegs"),
        Planned("nine_courts", "Nine Courts", "Cats", "A shared pool of nine extra lives.", "Lord Whiskerton the Ninth", "Granny Marmalade"),
        Planned("masquerade", "Masquerade", "Mimics", "Pass as other things.", "The Impresario", "Nobody"),
        Planned("ratline_union", "Ratline Union", "Rats", "Trains leave on a timetable everyone can see.", "Conductor Marguerite Squeak", "Big Tony Threetails"),
        Planned("tempestari", "Tempestari", "Storm djinn", "Steer storm clouds over the Map.", "Zephyrine of the Open Sky", "Thunder-Uncle Bazhir"),
        Planned("athenaeum", "Athenaeum", "Owls", "Study enemy buildings, then build them.", "Headmistress Strixelle", "Hoot the Unready"),
        Planned("nullborn", "Nullborn", "Void beings", "Devour Deposits and travel between the Rifts left behind.", "The Unmaker", "Little Nothing"),
        Planned("larderfolk", "Larderfolk", "Halflings", "Choose the next Feast for the whole Side.", "Chef Odo Butterbarrow", "Rosie Underhedge"),
        Planned("thistledown", "Thistledown", "Rabbits", "The more there are, the faster more arrive.", "General Clover Longstride", "Hazelnut the Dread"),
        Planned("kilnborn", "Kilnborn", "Clay golems", "A fixed amount of Clay, recast at will.", "Mother Terracotta", "Crackle"),
        Planned("the_lingering", "The Lingering", "Ghosts", "Possess trees, rocks and wrecks.", "The Lady in the Lamp", "Old Clatter"),
        Planned("somnari", "Somnari", "Living dreams", "A Sleeper dreams free Units that fade.", "The Lullaby", "The Thing Under the Bed"),
        Planned("greyfall", "Greyfall", "Nanite swarm", "Buildings and Units turn into each other.", "Consensus", "Dissent"),
        Planned("the_gambit", "The Gambit", "Chess pieces", "Sixteen pieces, no more, but Pawns promote.", "The Black Queen", "The King's Fool"),
        Planned("fablefolk", "Fablefolk", "Living stories", "Three Acts, each with a new roster.", "The Narrator", "Red"),
        Planned("the_monoliths", "The Monoliths", "One creature in two bodies", "One Monolith walks, the other is the base.", "The Rider", "The Hatchling"),
        Planned("the_quiet_signal", "The Quiet Signal", "A thinking message", "Copies what enemy buildings make.", "Channel Zero", "The Hum"),
        Planned("afterimage", "Afterimage", "People in a loop", "Record Orders, and Echoes repeat them.", "Yesterday's Anya", "Tomorrow's Anya"),
        Planned("the_registry", "The Registry", "Demons", "Pay with permanent losses.", "Counsellor Malphas", "Temptation"),
    ];

    private static FactionDefinition Planned(string id, string name, string people, string rule, string firstHero, string secondHero) =>
        new() { Id = id, DisplayName = name, People = people, Rule = rule, Heroes = [firstHero, secondHero] };

    private sealed class Restore(MatchRulesResource rules, FactionCatalogResource? factions) : IDisposable
    {
        public void Dispose() => rules.FactionCatalog = factions;
    }
}

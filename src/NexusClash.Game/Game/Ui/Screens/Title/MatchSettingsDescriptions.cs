using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using NexusClash.Data;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;
using NexusClash.Ui.MapEvents;
using NexusClash.World.Environments;
using NexusClash.World.MapGeneration;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Tooltips for each Match settings level, giving the exact effect from the match rules
/// so the level names are never guesswork.
/// </summary>
public static class MatchSettingsDescriptions
{
    public static TooltipContent Mode(MatchModeDefinition mode) => Tooltip(mode.DisplayName, mode.Description);

    public static TooltipContent Environment(EnvironmentDefinition environment, DefinitionId mode) => Tooltip(
        environment.DisplayName,
        environment.HardFor.Length == 0 ? environment.DescriptionIn(mode)
            : $"{environment.DescriptionIn(mode)} Hard for {string.Join(", ", MatchConfig.AvailableFactions.Where(faction => environment.HardFor.Contains(faction.Id)).Select(faction => faction.DisplayName))}.");

    /// <summary>What picking a world by chance does.</summary>
    public static TooltipContent DrawnEnvironment(string name, bool sparesFactions) => Tooltip(
        name, sparesFactions ? "Draws a world now, and none that is hard for a Faction somebody plays. Pick the Factions first." : "Draws a world now, so that everybody sees which one it is before the match.");

    /// <summary>What <paramref name="modifier"/> changes about the world; null for nothing.</summary>
    public static TooltipContent Modifier(WorldModifier? modifier) => modifier is { } chosen
        ? Tooltip(MatchConfig.GetModifierDisplayName(chosen), MatchConfig.FindModifier(chosen)?.Description ?? string.Empty)
        : Tooltip("None", "The world is as it always is.");

    public static TooltipContent Format(MatchFormat format)
    {
        return format switch
        {
            MatchFormat.TwoVsTwo => Tooltip("2v2", "Four Sides in two Teams: Cyan and Orange against Lime and Magenta. Allies share their sight and never fight each other."),
            MatchFormat.FreeForAllThree => Tooltip("FFA (3)", "Three Sides, each on its own Team, all against all."),
            MatchFormat.FreeForAllFour => Tooltip("FFA (4)", "Four Sides, each on its own Team, all against all."),
            _ => Tooltip("1v1", "Two Sides, each on its own Team."),
        };
    }

    public static TooltipContent Seat(SideId side, SeatOccupant occupant, BotCharacterDefinition? character = null)
    {
        string colour = SideNames.Of(side);
        string description = occupant switch
        {
            SeatOccupant.Host => $"You play {colour} on this computer.",
            SeatOccupant.Guest => $"A Guest on your local network plays {colour}. Hosting starts at once; the Guest joins with Join Match and your address.",
            _ when character != null => $"The {character.DisplayName}, a Bot, plays {colour}. {character.Description}",
            _ => $"The Bot plays {colour}. With a Bot in every Seat, you watch the Bots play.",
        };
        return Tooltip(SeatOccupants.Name(occupant), description);
    }

    /// <summary>What <paramref name="definition"/> is about, and what a Side that plays it opens with, builds and may own in <paramref name="mode"/>.</summary>
    public static TooltipContent Faction(MatchRulesResource rules, FactionDefinition definition, MatchModeDefinition? mode = null)
    {
        FactionRecord faction = definition.ToRecord();
        var buildings = BuildingCatalog.For(rules.BuildingCatalog);
        List<string> buildable = [];
        foreach (DefinitionId building in faction.Buildings)
        {
            buildable.Add(buildings.GetDisplayName(building));
        }

        bool hasHousing = (buildings.Find(faction.Hq)?.Housing ?? 0) > 0;
        foreach (DefinitionId building in faction.Buildings)
        {
            hasHousing |= (buildings.Find(building)?.Housing ?? 0) > 0;
        }

        int CapAt(TierDefinition tier) => Array.Find(definition.Tiers, own => own.Tier == tier.Id) is { UnitCap: > 0 and int own } ? own : tier.UnitCap;
        string cap = mode?.Tiers?.Steps is { Length: > 0 } tiers ? $"Unit cap {CapAt(tiers[0])} to {CapAt(tiers[^1])}, by the Tier of its HQ"
            : hasHousing ? $"Unit cap from Housing, at most {faction.UnitCap}" : $"Unit cap {faction.UnitCap}";
        string heroes = definition.Heroes.Length > 0 ? $"Heroes: {JoinList([.. definition.Heroes])}.\n" : string.Empty;
        string about = definition.Rule.Length > 0 ? $"{definition.People}. {definition.Rule}\n{heroes}" : heroes;
        return Tooltip(definition.DisplayName,
            $"{about}Starts with {FormatUnits(faction.OpeningUnits, UnitCatalog.For(rules.UnitCatalog))}. Builds {JoinList(buildable)}. {cap}.");
    }

    /// <summary>What a Side that plays each of <paramref name="factions"/>, those in the Seats, starts with at <paramref name="level"/>.</summary>
    public static TooltipContent StartingResources(MatchRulesResource rules, IReadOnlyList<FactionDefinition> factions, StartingResourcesLevel level)
    {
        float multiplier = rules.GetStartingResourcesMultiplier(level);
        string scaling = level == StartingResourcesLevel.Standard
            ? "Each Stockpile starts with"
            : $"Every Good ×{FormatNumber(multiplier)}, rounded down. Each Stockpile starts with";
        List<string> openings = [];
        foreach (FactionDefinition definition in factions)
        {
            FactionRecord faction = definition.ToRecord();
            string name = factions.Count > 1 ? $"{definition.DisplayName}: " : string.Empty;
            openings.Add($"{name}{FormatGoods(faction.OpeningGoodsAt(multiplier))}. Each side still starts with {FormatUnits(faction.OpeningUnits, UnitCatalog.For(rules.UnitCatalog))}.");
        }

        return Tooltip(level.ToString(), $"{scaling} {string.Join('\n', openings)}");
    }

    /// <summary>The Yield of each Deposit of <paramref name="rawResources"/> at <paramref name="level"/>.</summary>
    public static TooltipContent DepositYield(MatchRulesResource rules, IReadOnlyList<RawResourceDefinition> rawResources, DepositYieldLevel level)
    {
        float multiplier = rules.GetDepositYieldMultiplier(level);
        int percent = (int)System.Math.Round(multiplier * 100f);
        List<string> yields = new();
        foreach (RawResourceDefinition raw in rawResources)
        {
            DefinitionId good = new(raw.Good);
            int yield = raw.Yield > 0 ? MatchSettings.Scale(raw.Yield, multiplier) : MatchConfig.ScaleDepositYield(GoodCatalog.GetDefinition(good), multiplier);
            yields.Add($"{yield} {GoodCatalog.GetDisplayName(good)}");
        }

        string share = percent == 100 ? "its normal Yield" : $"{percent}% of normal";
        return Tooltip(level.ToString(), $"Each Deposit holds {share}: {JoinList(yields)} per Deposit.");
    }

    /// <summary>"25 min", or "1:30 min" for one that isn't whole.</summary>
    public static string LengthName(int seconds) => seconds % 60 == 0 ? $"{seconds / 60} min" : $"{seconds / 60}:{seconds % 60:00} min";

    public static TooltipContent Length(int seconds) => Tooltip(
        LengthName(seconds),
        $"The Closing Bell ends the match after {LengthName(seconds)}, and the highest Worth wins. It ends sooner when only one Team is left that nobody has bought.");

    public static string CreditsName(int credits) => $"{credits.ToString("N0", CultureInfo.InvariantCulture)} Credits";

    public static TooltipContent OpeningCredits(int credits) => Tooltip(CreditsName(credits), $"Each Side starts with {CreditsName(credits)}. The opening Goods stay the same.");

    public static TooltipContent Claims => Tooltip(
        "Claims",
        "With Claims, a Side can only have as many buildings as it has Claims, stakes the ground first and buys more with Charters. Without them everybody builds wherever there is room, and nobody sells buildings.");

    public static TooltipContent Traders => Tooltip(
        "Traders",
        "Every few minutes a Trader lands somewhere on the Map and pays more than the Market, or sells for less, to the Workers who get there first.");

    public static TooltipContent Schemes => Tooltip(
        "Schemes",
        "The Back Market sells Schemes, which trouble a rival or help you. Most of those against a rival leave a Tell. Whoever finds it learns who sent the Scheme and gets paid by them.");

    public static TooltipContent Patents => Tooltip(
        "Patents",
        "A few times in a match the Auction House sells a Patent, which changes one rule for its owner, or a spare Claim. Without it neither is sold.");

    /// <summary>The numbers of Glades in the order Match setup shows them.</summary>
    public static ImmutableArray<GladeAmount> GladeAmounts { get; } = [GladeAmount.Off, GladeAmount.Few, GladeAmount.Normal, GladeAmount.Many];

    public static TooltipContent Glades(GladeAmount amount) => Tooltip(
        amount.ToString(),
        amount == GladeAmount.Off
            ? "The Map has no Glades."
            : $"The Map has {(amount == GladeAmount.Few ? "few" : amount == GladeAmount.Many ? "many" : "some")} closed places with something inside. Every side has as many at about the same distance, as far as there is room.");

    public static TooltipContent GladeDangers(GladeDangers dangers) => dangers switch
    {
        Simulation.Definitions.GladeDangers.OnlyQuiet => Tooltip("Only Quiet", "One white stone at every Glade. Nothing in there looks for a fight, and no clock runs."),
        Simulation.Definitions.GladeDangers.NoForbidden => Tooltip("No Forbidden", "One or two white stones. Nothing that somebody opens changes the match for everybody."),
        _ => Tooltip("All", "One, two or three white stones, and one or two Glades that change the match for everybody."),
    };

    public static TooltipContent EventKind(MapEventKind kind, bool comes)
    {
        string what = kind switch
        {
            MapEventKind.Race => "Whoever is there first gets most.",
            MapEventKind.Goods => "Whoever brings or offers the right Goods gets most.",
            MapEventKind.Force => "It is worth fighting about.",
            MapEventKind.Shared => "What it brings depends on what all Sides do together.",
            MapEventKind.World => "They only happen in this world.",
            _ => "A story in several events. A match has one at most.",
        };
        return Tooltip(MapEventText.KindName(kind), $"{what} {(comes ? "Click to leave them out." : "Left out. Click to put them back.")}");
    }

    public static TooltipContent Shocks => Tooltip(
        "Shocks",
        "Bad weather and other shocks make some Goods scarce for everybody for a while. A forecast names each before it comes.");

    public static TooltipContent MapEvents => Tooltip(
        "Map events",
        "A few times in a match something happens on the Map that every Side can answer. Click to change them and to see the deck.");

    public static TooltipContent EventPace(EventPace pace) => Tooltip(MapEventText.PaceName(pace), pace switch
    {
        Simulation.Definitions.EventPace.Off => "Nothing happens on the Map by itself.",
        Simulation.Definitions.EventPace.Rare => "Map events come late and seldom.",
        Simulation.Definitions.EventPace.Restless => "Map events come early, and the next is never far.",
        _ => "Map events come every few minutes, with time to work between them.",
    });

    public static TooltipContent EventPrizes(EventPrizes prizes) => Tooltip(MapEventText.PrizesName(prizes), prizes switch
    {
        Simulation.Definitions.EventPrizes.Small => $"The Goods, Credits, Renown and Knowledge that Map events bring are smaller. {WhatStays}",
        Simulation.Definitions.EventPrizes.Large => $"The Goods, Credits, Renown and Knowledge that Map events bring are larger. {WhatStays}",
        _ => "Winning a Map event brings what its card says.",
    });

    private const string WhatStays = "What lasts stays the same: Claims, medals, new Deposits, and what a story changes.";

    public static TooltipContent EventWarning(bool isCallOnly) => isCallOnly
        ? Tooltip("Call only", "Nobody hears of a Map event before it starts.")
        : Tooltip("Rumour and Call", "A Rumour names the place of each Map event before it starts. Whoever won the last one doesn't hear it.");

    public static TooltipContent Peoples(PeoplesChoice choice) => choice switch
    {
        PeoplesChoice.None => Tooltip("None", "Nobody else lives on the Map, and nobody wins by Renown."),
        PeoplesChoice.LiveHere => Tooltip("Live here", $"{LivingHere} Renown is only fame."),
        _ => Tooltip("Renown can win", $"{LivingHere} A flag gives Renown, and a Side that has enough of it, and the lead, for one whole Weather cycle wins the match. Without Map events there are none."),
    };

    private const string LivingHere = "Up to three neutral peoples live on the Map, and nobody knows before which. They want something in every Weather cycle, and fly the flag of whom they like best.";

    public static TooltipContent EventSeed => Tooltip(
        "Event seed",
        "Decides which Map events come, where and when. Everybody sees it when the match is over. Type one in to play the same events again on the same Map. It counts for one match.");

    public static TooltipContent HiddenMap => Tooltip(
        "Hidden map",
        "Hides the Map preview from both players, so you go into the match without having seen the Map. The Map seed stays visible.");

    private static TooltipContent Tooltip(string title, string body) => new() { Title = title, Body = body };

    private static string FormatGoods(GoodAmounts amounts)
    {
        List<string> parts = new();
        foreach (DefinitionId good in GoodCatalog.All)
        {
            int amount = amounts[good];
            if (amount > 0)
            {
                parts.Add($"{amount} {GoodCatalog.GetDisplayName(good)}");
            }
        }
        return parts.Count == 0 ? "nothing" : JoinList(parts);
    }

    private static string FormatUnits(ValueList<OpeningUnits> openings, UnitCatalog units)
    {
        List<string> parts = new();
        foreach (OpeningUnits opening in openings)
        {
            parts.Add($"{opening.Count} {units.GetDisplayName(opening.Unit)}{(opening.Count == 1 ? "" : "s")}");
        }

        return parts.Count == 0 ? "no Units" : JoinList(parts);
    }

    /// <summary>"Wood, Ore and Crystal".</summary>
    internal static string JoinList(List<string> parts)
    {
        if (parts.Count <= 1)
        {
            return string.Join(string.Empty, parts);
        }

        return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[^1];
    }

    private static string FormatNumber(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}

using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;

namespace NexusClash.Profiler;

/// <summary>Tells a developer what Glades hold: those of one Map and Event seed, or how often each kind comes over many. Everything in it is secret in a match, so it is only here and never in the game. See tools/list_glades.py.</summary>
internal static class GladeLists
{
    /// <summary>The Glades of one match with the shipped numbers. Returns 1 when any of them breaks a rule.</summary>
    public static int ListMatch(string modeId, string worldId, string formatName, int mapSeed, int eventSeed, string factions)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchFormat format = Enum.Parse<MatchFormat>(formatName);
        (DefinitionId mode, DefinitionId world) = (new(modeId), new(worldId));
        EnvironmentRecord environment = shipped.EnvironmentOrDefault(world);
        EnvironmentRecord played = environment.PlayedIn(mode);
        MapGenerationRules rules = shipped.ModeOrDefault(mode).ApplyTo(played.ApplyTo(TestMapRules.Shipped())) with { Format = format };
        MapGenerationResult made = MapGenerator.Generate(environment.Fit(TestMapSettings.Default, mode), mapSeed, rules);
        if (made.Map is not GeneratedMap map)
        {
            Console.Error.WriteLine($"Seed {mapSeed} makes no Map: {made.FailureReason}");
            return 2;
        }

        DefinitionId[] seats = SeatsOf(shipped, format, factions.Split(',', StringSplitOptions.RemoveEmptyEntries));
        Match match = new(
            new MatchStartSettings(format, map.Seed) { Mode = mode, Environment = world, Map = map, FogOfWar = false, EventSeed = eventSeed, Factions = seats },
            shipped.ReachableBy(seats, played.RawResources.Select(raw => raw.Good), mode, played),
            new DotRecastPathfinder(map.Terrain));
        Console.WriteLine($"{modeId}, {worldId}, {format}, Map seed {mapSeed}, Event seed {eventSeed}, {string.Join(" and ", seats)}\n");
        Console.WriteLine("| Glade | For | Danger | Cover | Content | Twist | Tenant | Begun | Ground | Prize | Sign of it | Twin | Value | Fault |");
        Console.WriteLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
        IReadOnlyList<GladeListing> all = match.ListGlades();
        foreach (GladeListing glade in all)
        {
            GladeParts parts = glade.Parts;
            Console.WriteLine($"| {glade.Id} | {(glade.For.Count == 1 ? glade.For[0] : "all")} | {glade.Danger} | {glade.Cover} | {glade.Content} | {parts.Twist} | {parts.Tenant} | {parts.Begun} | {parts.Ground} | {parts.Prize} | {parts.Hint} | {(glade.Twin.IsNone ? string.Empty : glade.Twin)} | {glade.Value} | {glade.Fault} |");
        }

        return all.Any(glade => glade.Fault != null) ? 1 : 0;
    }

    /// <summary>How often each kind comes in <paramref name="matches"/> matches of every world and Format, with every Faction in turn. Returns 1 when any breaks a rule.</summary>
    public static int CountKinds(string modeId, int matches)
    {
        MatchDefinitions shipped = ShippedDefinitions.Create();
        DefinitionId mode = new(modeId);
        DefinitionId[] factions = [.. shipped.Factions.Select(faction => faction.Id)];
        List<DrawnShippedGlade> all = [];
        foreach (EnvironmentRecord world in shipped.Environments)
        {
            foreach (MatchFormat format in Enum.GetValues<MatchFormat>())
            {
                for (int i = 0; i < factions.Length; i++)
                {
                    ShippedGladeDraws draws = new(shipped, mode, world.Id, format, [.. Enumerable.Range(i, MatchFormats.SideCount(format)).Select(at => factions[at % factions.Length])]);
                    for (int seed = i; seed < matches; seed += factions.Length)
                    {
                        all.AddRange(draws.Draw(seed + 1));
                    }
                }
            }
        }

        Console.WriteLine($"{modeId}: {matches} matches in each world and Format, {all.Count} Glades, {all.Count(glade => glade.Fault != null)} faults\n");
        Console.WriteLine("| Danger | Glades | Whole | Combined | With a Twist | With a Choice of a Faction |");
        Console.WriteLine("| --- | --- | --- | --- | --- | --- |");
        foreach (IGrouping<GladeDanger, DrawnShippedGlade> danger in all.GroupBy(glade => glade.Set.Danger).OrderBy(group => group.Key))
        {
            Console.WriteLine($"| {danger.Key} | {danger.Count()} | {Share(danger, glade => glade.Parts.IsWhole)} | {Share(danger, glade => !glade.Parts.IsWhole)} | {Share(danger, glade => glade.Parts.Twist != null)} | {Share(danger, glade => glade.Whole.Content.Choices.Any(choice => choice.Faction != null))} |");
        }

        DrawnShippedGlade[] combined = [.. all.Where(glade => !glade.Parts.IsWhole)];
        Print("Twist", combined, glade => glade.Parts.Twist);
        Print("Tenant", combined, glade => glade.Parts.Tenant);
        Print("Ground", combined, glade => glade.Parts.Ground);
        Print("Prize", combined, glade => glade.Parts.Prize);
        Print("Sign of it", combined, glade => glade.Parts.Hint);
        Print("Centre", all, glade => glade.Centre.Place);
        foreach (IGrouping<string?, DrawnShippedGlade> fault in all.Where(glade => glade.Fault != null).GroupBy(glade => glade.Fault))
        {
            Console.Error.WriteLine($"{fault.Count()} times: {fault.Key}, as with {fault.First().Centre.Id}, seed {fault.First().Seed}");
        }

        return all.Exists(glade => glade.Fault != null) ? 1 : 0;
    }

    private static void Print(string name, IReadOnlyCollection<DrawnShippedGlade> of, Func<DrawnShippedGlade, DefinitionId?> part)
    {
        Console.WriteLine($"\n| {name} | Glades | Share |\n| --- | --- | --- |");
        foreach (IGrouping<DefinitionId?, DrawnShippedGlade> kind in of.GroupBy(part).OrderByDescending(kind => kind.Count()))
        {
            Console.WriteLine($"| {kind.Key?.Value ?? "none"} | {kind.Count()} | {(double)kind.Count() / of.Count:P1} |");
        }
    }

    private static string Share(IGrouping<GladeDanger, DrawnShippedGlade> of, Func<DrawnShippedGlade, bool> which) => $"{(double)of.Count(which) / of.Count():P0}";

    private static DefinitionId[] SeatsOf(MatchDefinitions shipped, MatchFormat format, string[] asked)
    {
        DefinitionId[] names = asked.Length > 0 ? [.. asked.Select(name => new DefinitionId(name))] : [.. shipped.Factions.Select(faction => faction.Id)];
        return [.. Enumerable.Range(0, MatchFormats.SideCount(format)).Select(seat => names[seat % names.Length])];
    }
}

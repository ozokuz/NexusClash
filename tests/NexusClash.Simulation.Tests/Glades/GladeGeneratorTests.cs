using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>What is drawn for Glades with the shipped parts, over many Event seeds: the rules of the page of Glades (<see cref="GladeFit"/>) hold for all of it.</summary>
public sealed class GladeGeneratorTests
{
    private const int Seeds = 150;
    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();

    public static TheoryData<string> Modes() => [.. _shipped.Modes.Where(mode => mode.Glades != null).Select(mode => mode.Id.Value)];

    [Theory]
    [MemberData(nameof(Modes))]
    public void ABatchBreaksNoRule(string modeId)
    {
        DefinitionId mode = new(modeId);
        DefinitionId[] factions = [.. _shipped.Factions.Select(faction => faction.Id)];
        List<DrawnShippedGlade> all = [];
        foreach (EnvironmentRecord world in _shipped.Environments)
        {
            foreach (MatchFormat format in Enum.GetValues<MatchFormat>())
            {
                // Every Faction has its turn, each with its neighbour in the list.
                int sides = MatchFormats.SideCount(format);
                for (int i = 0; i < factions.Length; i++)
                {
                    ShippedGladeDraws draws = new(_shipped, mode, world.Id, format, [.. Enumerable.Range(i, sides).Select(at => factions[at % factions.Length])]);
                    for (int seed = 1; seed <= Seeds / factions.Length; seed++)
                    {
                        IReadOnlyList<DrawnShippedGlade> match = draws.Draw((i * 1000) + seed);
                        Assert.Equal(match.Count, match.Select(glade => glade.Centre.Place).Distinct().Count());
                        all.AddRange(match);
                    }
                }
            }
        }

        string[] faults = [.. all.Where(glade => glade.Fault != null).Select(glade => $"{glade.World}, {glade.Format}, seed {glade.Seed}: {glade.Centre.Id} with {glade.Parts}: {glade.Fault}")];
        Assert.True(faults.Length == 0, string.Join('\n', faults.Take(20)));

        // Every part has its turn, and so has every Glade that is one place with others. Some Glades stay as they were made, and Forbidden ones always do.
        GladePartsRecord rules = _shipped.ModeOrDefault(mode).Glades!.Parts!;
        HashSet<DefinitionId?> seen = [.. all.SelectMany(glade => new[] { glade.Parts.Twist, glade.Parts.Tenant, glade.Parts.Ground, glade.Parts.Prize })];
        Assert.All(rules.All, part => Assert.Contains(part.Id, seen));
        Assert.Empty(_shipped.ModeOrDefault(mode).Glades!.Catalogue.Select(glade => glade.Id).Except(all.Select(glade => glade.Centre.Id)));
        Assert.Contains(all, glade => glade.Set.Danger != GladeDanger.Forbidden && glade.Parts.IsWhole);
        Assert.DoesNotContain(all, glade => glade.Set.Danger == GladeDanger.Forbidden && !glade.Parts.IsWhole);

        // The same place can have different Twists. A sign hints at that and doesn't name it.
        ILookup<DefinitionId?, DefinitionId?> twistsOfHint = all.Where(glade => glade.Parts.Hint != null).ToLookup(glade => glade.Parts.Hint, glade => glade.Parts.Twist);
        Assert.All(twistsOfHint, hint => Assert.True(hint.Distinct().Count() > 1, $"{hint.Key} always means the same."));
        Assert.All(all.Where(glade => glade.Parts.Hint == null && glade.Parts.Twist != null), glade => Assert.True(glade.Whole.Twist!.HasFallenStone));
        Assert.Contains(all.Where(glade => glade.Parts.Twist != null).GroupBy(glade => glade.Centre.Id), centre => centre.Select(glade => glade.Parts.Twist).Distinct().Count() > 2);
    }

    /// <summary>What the Host had in its last matches comes last, and only one of several Glades that are one place is in a match.</summary>
    [Fact]
    public void CentresOfTheLastMatchesComeLast()
    {
        ShippedGladeDraws draws = new(_shipped, TestColonies.Mode, TestColonies.ForestWorld, MatchFormat.OneVsOne, ShippedElarans.Id, ShippedElarans.Id);
        for (int seed = 1; seed <= 20; seed++)
        {
            DefinitionId[] first = [.. draws.Draw(seed).Where(glade => glade.Set.Danger == GladeDanger.Perilous).Select(glade => glade.Centre.Place)];
            Assert.Empty(first.Intersect(draws.Draw(seed, first).Select(glade => glade.Centre.Place)));
        }
    }
}

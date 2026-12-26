using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestResearch;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>Which technologies a Side has to do with, and what they lock.</summary>
public sealed class ResearchTreeTests
{
    private static readonly DefinitionId _own = new("own");

    /// <summary>A Swap stands wherever the shared one is needed, and what only the shared one opens is not for its Faction.</summary>
    [Fact]
    public void ASwapTakesThePlaceOfASharedTechnology()
    {
        TechnologyRecord swap = Technology(_own, new("watchtower")) with { Place = FactionPlace.Swap, Swaps = First };
        Match match = Begin(Three(), [swap]);

        Assert.Equal(OrderRejection.NeedsOtherTechnology, Queue(match, Third));
        match.StageTechnologies(SideId.Cyan, _own);

        Assert.Equal(OrderRejection.None, Queue(match, Third));
        Assert.Equal(OrderRejection.BuildingNotInFaction, Place(match, Granary));
        Assert.Equal(3, NotesOf(match).Shown.Count);
    }

    /// <summary>On a Map with nothing to dig empty, the first is of no use: nobody sees it, and what needs it can still be learned.</summary>
    [Fact]
    public void ATechnologyThatCouldDoNothingHereIsNotShownAndNotNeeded()
    {
        TechnologyRecord digging = new() { Id = First, Knowledge = Knowledge, Effects = [new DigEmptyDeposits(500)] };
        Match match = Begin([digging, Technology(Second, Shelter, First)]);

        Assert.False(NotesOf(match).Shown.Contains(NumberOf(match, First)));
        Assert.Equal(OrderRejection.UnknownTechnology, Queue(match, First));
        Assert.Equal(OrderRejection.None, Queue(match, Second));
    }

    /// <summary>What is about Glades is in the tree that ships, but nobody sees it before a Map has any.</summary>
    [Fact]
    public void WhatIsAboutGladesIsHiddenWhereThereAreNone()
    {
        Match match = TestColonies.Begin();
        ResearchTree tree = match.ResearchOf(SideId.Cyan)!.Tree;
        TechnologySet glades = default;
        for (int number = 0; number < tree.Technologies.Count; number++)
        {
            glades = tree.Technologies[number].Effects.Any(effect => effect is ReadClosedGlades or AddGladeWay or KeepGuardians or RebuildGlades or SendEnvoys) ? glades.With(number) : glades;
        }

        Assert.Equal(6, glades.Count);
        Assert.True(NotesOf(match).Shown.And(glades).IsEmpty);
        MatchFacts facts = new(match.Definitions, match.Mode, [match.FactionOf(SideId.Cyan)], null, true, true, false, 2, HasGlades: true, HasSettlements: true);
        Assert.Equal(glades, tree.UsefulIn(facts).And(glades));
    }

    /// <summary>Where the mode has no research, nothing is locked by it.</summary>
    [Fact]
    public void TheTreeLocksWhatItOpensOnlyWhereThereIsResearch()
    {
        MatchDefinitions with = With(ShippedDefinitions.Create(), Three());
        MatchDefinitions without = with.With(modes: [.. with.Modes.Select(mode => mode with { Research = null })]);
        var start = new SideProgress(LongTiers.Outpost);

        Assert.Equal(new Permission(LockReason.NeedsTechnology, Technology: First), with.RightsOf(ShippedElarans.Id, TestColonies.Mode).Of(Granary, start));
        Assert.True(with.RightsOf(ShippedElarans.Id, TestColonies.Mode).Of(Granary, start with { Known = default(TechnologySet).With(0) }).IsAllowed);
        Assert.True(without.RightsOf(ShippedElarans.Id, TestColonies.Mode).Of(Granary, start).IsAllowed);
    }

    [Fact]
    public void ATreeThatCouldNeverBeLearnedIsRefused()
    {
        TechnologyRecord[] three = Three();
        TechnologyRecord[][] wrong =
        [
            [three[2], three[0]],
            [three[0] with { ForkPartner = Second }, three[1]],
            [three[0] with { Tier = 4 }],
            [three[0] with { Effects = [new OpenContent([new("nonsense")])] }],
        ];

        Assert.All(wrong, technologies => Assert.Throws<ArgumentException>(() => With(ShippedDefinitions.Create(), technologies)));
    }
}

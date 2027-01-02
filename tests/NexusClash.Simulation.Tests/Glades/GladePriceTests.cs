using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades;

/// <summary>No Choice asks for a Good that a Side can't make, whatever its Faction and world.</summary>
public sealed class GladePriceTests
{
    private static readonly MatchDefinitions _shipped = ShippedDefinitions.Create();

    [Fact]
    public void EveryPriceCanBeMadeInEveryWorldByEveryFaction()
    {
        List<string> impossible = [];
        foreach (MatchModeRecord mode in _shipped.Modes.Where(mode => mode.Glades != null))
        {
            foreach (EnvironmentRecord world in _shipped.Environments)
            {
                EnvironmentRecord here = world.PlayedIn(mode.Id);
                HashSet<DefinitionId> raws = [.. here.RawResources.Select(raw => raw.Good), .. here.Fills.Where(fill => fill.IsGathered).SelectMany(fill => fill.Goods)];
                foreach (DefinitionId faction in _shipped.Factions.Select(each => each.Id))
                {
                    MatchDefinitions played = _shipped.ReachableBy([faction], raws, mode.Id, world);
                    HashSet<DefinitionId> made = [.. MakeableGoods.Of(played, played.GetFaction(faction), raws)];
                    impossible.AddRange(from glade in _shipped.ModeOrDefault(mode.Id).Glades!.Catalogue
                                        where glade.Environments.Count == 0 || glade.Environments.Contains(world.Id)
                                        from choice in glade.Choices
                                        from price in choice.Price
                                        where !made.Contains(price.Good) && (price.Otherwise is not { } certain || !made.Contains(certain.Good))
                                        select $"{mode.Id}, {world.Id}, {faction}: {glade.Id}.{choice.Id} asks for {price.Good}");
                }
            }
        }

        Assert.True(impossible.Count == 0, string.Join('\n', impossible));
    }
}

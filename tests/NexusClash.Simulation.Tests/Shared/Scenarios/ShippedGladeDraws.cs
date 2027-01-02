using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Shared.Scenarios;

/// <summary>One Glade as it was drawn, and why it shouldn't be there; null when all is well.</summary>
internal sealed record DrawnShippedGlade(DefinitionId World, MatchFormat Format, int Seed, GladeSetRecord Set, IReadOnlyList<DefinitionId> Covers, GladeRecord Centre, WholeGlade Whole, GladeParts Parts, int Value, string? Fault);

/// <summary>Draws the Glades of many matches with the shipped numbers, without a Map: as many of each kind as a Map has at most. For tests and for tools/list_glades.py.</summary>
internal sealed class ShippedGladeDraws
{
    private readonly GladesRecord _glades;
    private readonly GladeFit _fit;
    private readonly EnvironmentRecord _world;
    private readonly MatchFormat _format;
    private readonly DefinitionId[] _factions;

    /// <param name="factions">What the Sides play.</param>
    public ShippedGladeDraws(MatchDefinitions shipped, DefinitionId mode, DefinitionId world, MatchFormat format, params DefinitionId[] factions)
    {
        (_world, _format, _factions) = (shipped.EnvironmentOrDefault(world).PlayedIn(mode), format, factions);
        HashSet<DefinitionId> raws = [.. _world.RawResources.Select(raw => raw.Good), .. _world.Fills.Where(fill => fill.IsGathered).SelectMany(fill => fill.Goods)];
        MatchDefinitions played = shipped.ReachableBy(factions, raws, mode, _world);
        _glades = played.ModeOrDefault(mode).Glades!;
        HashSet<DefinitionId>[] made = [.. factions.Distinct().Select(faction => new HashSet<DefinitionId>(MakeableGoods.Of(played, played.GetFaction(faction), raws)))];
        int campCells = _glades.Camp is GladeCampRecord camp ? played.GetBuilding(camp.Building).WidthCells : 0;
        _fit = new GladeFit(_glades, new GladeSetting(world, format, [.. factions], [.. made[0].Where(good => made.All(side => side.Contains(good)))], format != MatchFormat.FreeForAllThree, campCells));
    }

    public GladesRecord Glades => _glades;

    /// <summary>The Glades of one match, those that Sides have each for themselves once.</summary>
    public IReadOnlyList<DrawnShippedGlade> Draw(int seed, IReadOnlyList<DefinitionId>? used = null)
    {
        GladeGenerator generator = new(_glades, _fit, _factions, used ?? [], seed);
        var looks = MatchRandom.ForGlades(seed);
        List<DrawnShippedGlade> all = [];
        foreach (GladeSetRecord set in _glades.Sets)
        {
            GladeCoverRecord[] covers = [.. _glades.Covers.Where(cover => (cover.Environments.Count == 0 || cover.Environments.Contains(_world.Id)) && (set.LeastOpenSeconds == 0 || !cover.CarriesPeople))];
            GladeCoverRecord[] looksOf = [.. Enumerable.Range(0, set.Places.Sets).Select(_ => looks.Pick(covers))];
            foreach (GladeCoverRecord own in looksOf)
            {
                GladeCoverRecord[] behind = set.Places.Sharing == PlaceSharing.OnePerSide ? looksOf : [own];
                if (generator.Draw(set, behind) is DrawnGlade drawn)
                {
                    GladeRecord centre = _glades.Get(drawn.Content);
                    var whole = WholeGlade.Of(centre, drawn.Parts, _glades.Parts, _factions.Contains);
                    all.Add(new DrawnShippedGlade(_world.Id, _format, seed, set, [.. behind.Select(cover => cover.Id)], centre, whole, drawn.Parts, GladeFit.ValueOf(own, centre, whole), _fit.WhyNot(set, behind, centre, drawn.Parts)));
                }
            }
        }

        return all;
    }
}

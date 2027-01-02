using System;
using System.Linq;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.World.Environments;

namespace NexusClash.Tests.Shared;

/// <summary>
/// The worlds without what fills them until disposed, for tests of something else that need open ground or Wood Clusters: the Forest World is a meadow.
/// Make it before the scene, and dispose of it after.
/// </summary>
internal sealed class OpenCountry : IDisposable
{
    private readonly MatchRulesResource _rules = MatchConfig.LoadDefaultRules();
    private readonly EnvironmentCatalogResource? _usual;

    public OpenCountry()
    {
        _usual = _rules.EnvironmentCatalog;
        _rules.EnvironmentCatalog = new EnvironmentCatalogResource { Environments = [.. _usual!.Environments.Select(Cleared)] };
    }

    public void Dispose() => _rules.EnvironmentCatalog = _usual;

    private static EnvironmentDefinition Cleared(EnvironmentDefinition world)
    {
        var open = (EnvironmentDefinition)world.Duplicate();
        open.Fills = [];
        open.Places = [];
        open.Modes =
        [
            .. world.Modes.Select(mode =>
            {
                var changed = (EnvironmentModeDefinition)mode.Duplicate();
                changed.Fills = [];
                changed.Places = [];
                changed.ComingDeposits = null;
                changed.MovingFill = null;
                return changed;
            }),
        ];
        return open;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades.Relics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Power;

/// <summary>
/// The wires of a Side as a view shows them, before and after another Pylon stands: what a picture of them asks. It answers by
/// <see cref="PowerWires"/>, like the match.
/// </summary>
public sealed class PowerForecast
{
    private readonly MatchDefinitions _definitions;
    private readonly FactionRecord _faction;
    private readonly List<BuildingView> _pylons = [];
    private readonly List<PowerNode> _nodes = [];
    private readonly List<BuildingView> _others = [];
    private readonly EntityId _relicAt;
    private readonly int _relicReach;

    /// <param name="glades">The Glades of the mode, whose Relics may carry power; null without any.</param>
    /// <param name="withSites">True to count what is still being built as if it stood, for who plans ahead.</param>
    public PowerForecast(MatchView view, SideId side, FactionRecord faction, MatchDefinitions definitions, GladesRecord? glades, bool withSites)
    {
        ArgumentNullException.ThrowIfNull(view);
        (_definitions, _faction) = (definitions, faction);
        (_relicAt, _relicReach) = RelicOf(view, side, glades);
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Side != side || building.IsRemembered || !(building.IsUnderConstruction == true ? withSites && MayUsePower(building.Definition) : building.Power != null || building.Id == _relicAt))
            {
                continue;
            }

            BuildingPowerRecord? power = PowerOf(building);
            if (power?.Drive != null || building.KnowHow is { DrivenPercent: > 0 })
            {
                // A drive and what it drives hang on no wires.
                continue;
            }

            if (power is not { HasWires: true })
            {
                _others.Add(building);
            }
            else if (Carries(building))
            {
                _pylons.Add(building);
                _nodes.Add(new PowerNode(building.Position, building.Footprint, power));
            }
        }
    }

    /// <summary>The Pylons, and the HQ that does their work.</summary>
    public IReadOnlyList<BuildingView> Pylons => _pylons;

    /// <summary>The wires that hang now: from Pylon to Pylon, then from a Pylon to each building it feeds.</summary>
    public IEnumerable<(BuildingView From, BuildingView To)> Wires()
    {
        foreach ((int from, int to) in PowerWires.WiresOf(_nodes))
        {
            yield return (_pylons[from], _pylons[to]);
        }

        foreach (BuildingView building in _others)
        {
            if (PylonFor(building.Position, building.Footprint) is BuildingView pylon)
            {
                yield return (pylon, building);
            }
        }
    }

    /// <summary>The Pylon that would feed a building at <paramref name="place"/>; null when none reaches it.</summary>
    public BuildingView? PylonFor(Vector3 place, Vector2 footprint)
    {
        int index = PowerWires.FeederOf(PowerGround.Of(place, footprint), _nodes);
        return index < 0 ? null : _pylons[index];
    }

    /// <summary>What <paramref name="building"/> does for a network, with what a Relic in it adds; null for nothing.</summary>
    public BuildingPowerRecord? PowerOf(BuildingView building)
    {
        BuildingPowerRecord? power = _definitions.GetBuilding(building.Definition).Power;
        return building.Id == _relicAt && !_relicAt.IsNone ? (power ?? new BuildingPowerRecord()).ReachingAtLeast(_relicReach) : power;
    }

    /// <summary>What <paramref name="pylon"/> hangs on, and what it feeds.</summary>
    public PylonReach ReachOf(EntityId pylon)
    {
        int index = _pylons.FindIndex(each => each.Id == pylon);
        return index < 0 ? new PylonReach([], []) : ReachOf(_nodes, index);
    }

    /// <summary>What one more Pylon at <paramref name="place"/> would hang on, and what it would feed: what has no Pylon now, and what it is nearer to.</summary>
    public PylonReach ReachFrom(Vector3 place, Vector2 footprint, BuildingPowerRecord power) => ReachOf([.. _nodes, new PowerNode(place, footprint, power)], _nodes.Count);

    /// <summary>True when a building of this kind has a part in a network once it stands.</summary>
    public bool MayUsePower(DefinitionId building)
    {
        BuildingRecord record = _definitions.GetBuilding(building);
        return record.Power != null
            || ((record.HasMachines || record.WeaponDamage > 0) && record is { IsHq: false, Ruin: null } && (_faction.Power is { StandsStillWithout: true } || _definitions.CrewOf(_faction, building) != null));
    }

    /// <summary>False for a Pylon that is broken or being taken apart: no wires hang on it, though it stands.</summary>
    public static bool Carries(BuildingView pylon) => pylon.IsDeconstructing != true && !pylon.Conditions.HasFlag(BuildingConditionFlags.Broken);

    /// <summary>The building in which a Relic of <paramref name="side"/> gives power now, and how far.</summary>
    private static (EntityId At, int Reach) RelicOf(MatchView view, SideId side, GladesRecord? glades)
    {
        foreach (GladeBurdenView burden in view.Glades?.Burdens ?? [])
        {
            if (burden.IsAtWork && burden.Side == side && glades?.FindBurden(burden.Kind)?.Relic?.PowerOf<GivePower>() is GivePower power)
            {
                return (burden.At, power.Reach);
            }
        }

        return (EntityId.None, 0);
    }

    private PylonReach ReachOf(IReadOnlyList<PowerNode> nodes, int index)
    {
        List<BuildingView> joined = [];
        foreach ((int from, int to) in PowerWires.WiresOf(nodes))
        {
            if (from == index || to == index)
            {
                joined.Add(_pylons[from == index ? to : from]);
            }
        }

        return new PylonReach(joined, _others.FindAll(building => PowerWires.FeederOf(PowerGround.Of(building.Position, building.Footprint), nodes) == index));
    }
}

/// <summary>What a Pylon reaches: the Pylons a wire leads to, and the buildings it feeds.</summary>
public sealed record PylonReach(IReadOnlyList<BuildingView> Joined, IReadOnlyList<BuildingView> Fed);

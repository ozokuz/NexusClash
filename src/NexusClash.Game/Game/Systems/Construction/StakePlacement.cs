using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>When placing a building takes a stake first, and who goes to set it, as the player's match view tells.</summary>
public static class StakePlacement
{
    /// <summary>True when <paramref name="type"/> needs a Claim in this match and <paramref name="side"/> has no stake on the ground it would take near <paramref name="near"/>.</summary>
    public static bool IsNeeded(MatchController? match, SideId side, DefinitionId type, Vector3 near, BuildRotation rotation)
    {
        if (match?.Definitions is not MatchDefinitions definitions || match.LastView?.Land is not LandView land
            || !definitions.HasBuilding(type) || definitions.GetBuilding(type) is not { NeedsClaim: true } record)
        {
            return false;
        }

        var grid = BuildGrid.For(match.StartSettings());
        System.Numerics.Vector3 center = grid.CenterOf(record, grid.Near(record, near.ToNumerics(), rotation));
        System.Numerics.Vector2 half = BuildGrid.FootprintOf(record, rotation) * 0.5f;
        return !land.Stakes.Any(stake => stake.Side == side && stake.Overlaps(center, half.X, half.Y));
    }

    /// <summary>
    /// The Units to send: those of <paramref name="selected"/> that build, or else the Side's Idle ones, or else all of them. The match picks the
    /// nearest that can get there.
    /// </summary>
    public static IReadOnlyList<EntityId> SettersOf(MatchController match, SideId side, IReadOnlyCollection<EntityId> selected)
    {
        if (match.LastView is not MatchView view || match.Definitions is not MatchDefinitions definitions)
        {
            return [];
        }

        List<UnitView> able = [.. view.Units.Where(unit => unit.Side == side && definitions.GetUnit(unit.Definition).CanBuild)];
        List<UnitView> chosen = able.FindAll(unit => selected.Contains(unit.Id));
        if (chosen.Count == 0)
        {
            chosen = able.FindAll(unit => unit.Detail?.Activity.Kind == UnitActivityKind.Idle);
        }

        return [.. (chosen.Count > 0 ? chosen : able).Select(unit => unit.Id)];
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// The pieces of a fill that would be cleared, worked out from a player's <see cref="MatchView"/> alone: a LAN Guest sees the same as the Host, and nobody is told
/// of a piece their Team hasn't found. More may stand there.
/// </summary>
/// <param name="Pieces">The known pieces that stand, as far as the viewer knows.</param>
/// <param name="Seconds">How long one Worker takes to clear them, without the ways between and those home.</param>
public sealed record ClearingPreview(IReadOnlyList<DepositView> Pieces, float Seconds)
{
    /// <summary>True where Workers bring home each load of it before they go on, which <see cref="Seconds"/> leaves out.</summary>
    public bool IsCarriedHome { get; init; }

    /// <summary>What Workers of <paramref name="side"/> have to clear first for a <paramref name="building"/> at <paramref name="placement"/>: what stands on its ground, and on the way they cut to it.</summary>
    /// <param name="ways">What the viewer knows of the ways, kept by whoever asks often.</param>
    /// <param name="chosen">The Units that are to be sent there: where they can't get to the way from the HQ, it shows the one they would cut. None for anybody.</param>
    public static ClearingPreview ForBuilding(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, DefinitionId building, BuildPlacement placement, SiteWays ways, IReadOnlyList<EntityId>? chosen = null)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(ways);
        BuildingRecord record = definitions.GetBuilding(building);
        NavFootprint ground = new(BuildGrid.For(settings).CenterOf(record, placement), BuildGrid.FootprintOf(record, placement.Rotation));
        bool isCleared = Match.IsClearedFor(definitions.WorldOf(settings), record, PlacementPurpose.Site);
        return ForGround(view, definitions, settings, record, ground, isCleared ? ways.WayTo(view, definitions, settings, side, ground, chosen) ?? [] : []);
    }

    /// <summary>What still stands in the way of the Construction <paramref name="site"/>, on its ground and on the way to it.</summary>
    public static ClearingPreview ForSite(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, BuildingView site)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(site);
        return ForGround(view, definitions, settings, definitions.GetBuilding(site.Definition), new NavFootprint(site.Position, site.Footprint), site.Way);
    }

    private static ClearingPreview ForGround(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, BuildingRecord record, NavFootprint ground, ValueList<EntityId> way)
    {
        float padding = definitions.Rules.PlacementDepositClearancePadding;
        return Of(view, definitions, settings, piece => Match.IsClearedFor(definitions.WorldOf(settings), record, PlacementPurpose.Site)
            && (way.Contains(piece.Id) || Match.IsInWayOf(ground, piece.Position, piece.Footprint, padding)));
    }

    /// <summary>What they have to clear for a road on the cells of <paramref name="draft"/> that can take one.</summary>
    public static ClearingPreview ForRoad(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, IReadOnlyList<DraftCell> draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var grid = BuildGrid.For(settings);
        HashSet<int> cells = [.. draft.Where(cell => cell.Answer == RoadAnswer.Free).Select(cell => cell.Cell)];
        return Of(view, definitions, settings, piece => RoadGround.CellsUnder(grid, new NavFootprint(piece.Position, piece.Footprint)).Any(cells.Contains));
    }

    /// <summary>True for a piece that Workers can take apart instead of tearing it, which <see cref="ForPiece"/> tells the time of when asked.</summary>
    public static bool CanBeTakenApart(MatchDefinitions definitions, MatchStartSettings settings, DepositView piece)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(piece);
        EnvironmentRecord world = definitions.WorldOf(settings);
        return world.FindFill(piece.Fill) is FillRecord fill && Match.CanBeTakenApart(world, fill);
    }

    /// <summary>What a Clear Order for <paramref name="piece"/> takes; nothing when it isn't one the viewer knows of.</summary>
    public static ClearingPreview ForPiece(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, EntityId piece, bool withCare = false) =>
        Of(view, definitions, settings, known => known.Id == piece, withCare);

    /// <summary>What a Clear Order for <paramref name="area"/> begins with.</summary>
    public static ClearingPreview ForArea(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, ClearArea area) =>
        Of(view, definitions, settings, piece => area.Contains(piece.Position));

    private static ClearingPreview Of(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, Func<DepositView, bool> isMeant, bool withCare = false)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(definitions);
        EnvironmentRecord world = definitions.WorldOf(settings);
        List<DepositView> pieces = [];
        float seconds = 0f;
        if (world.Fills.Count == 0)
        {
            return new ClearingPreview(pieces, seconds);
        }

        foreach (DepositView deposit in view.Deposits)
        {
            if (deposit is { CanBeCleared: true, Fill: DefinitionId id } && !deposit.IsDepleted && isMeant(deposit) && world.FindFill(id) is FillRecord fill)
            {
                pieces.Add(deposit);
                seconds += (withCare ? fill.SecondsToRemove : fill.SecondsToClear) * (deposit.ClearedPercent > 0 ? 1f - (deposit.ClearedPercent / 100f) : deposit.MaxYield > 0 ? (float)deposit.Yield / deposit.MaxYield : 1f);
            }
        }

        return new ClearingPreview(pieces, seconds) { IsCarriedHome = withCare || (definitions.ModeOrDefault(settings.Mode).CarriesClearedGoods && pieces.Exists(piece => piece.Yield > 0 && world.FindFill(piece.Fill)?.Rough == null)) };
    }
}

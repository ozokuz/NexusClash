using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.World.Carts;
using NexusClash.World.Depots;
using NexusClash.World.Roads;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The tools for Carts. A line: drag from one of the Side's HQs or Depots to another, or click the two. It starts with the Good there is most of
/// at the first, whose panel then opens to choose another, how many Carts and what comes back. A right-of-way sign: click a crossing.
/// </summary>
public sealed partial class BuildingPlacementController
{
    /// <summary>How far beside a building the cursor still means it, in metres.</summary>
    private const float SnapsWithin = 1f;

    private DepotCircle? _drawnLine;
    private EntityId _lineStart;
    private EntityId _lineEnd;
    private int _signCell = -1;

    /// <summary>What to do with the tool for Carts in hand; empty with any other.</summary>
    public string CartToolText { get; private set; } = string.Empty;

    /// <summary>The line under the cursor while one is dragged; null or hidden otherwise.</summary>
    public DepotCircle? DrawnLine => _drawnLine;

    private void PutCartToolDown()
    {
        (_lineStart, _lineEnd, _signCell) = (EntityId.None, EntityId.None, -1);
        CartToolText = string.Empty;
    }

    private void HideLine()
    {
        if (_drawnLine != null)
        {
            _drawnLine.Visible = false;
        }
    }

    /// <summary>Takes the line tool in hand with one end at <paramref name="depot"/> already: a click on another draws the line.</summary>
    public void BeginLineFrom(EntityId depot)
    {
        if (!IsPlacing || _activeBuildingType != RoadTools.Line)
        {
            BeginPlacement(RoadTools.Line);
        }

        _lineStart = IsDrawingRoad ? depot : EntityId.None;
    }

    private void StartCartTool()
    {
        if (_lineStart.IsNone)
        {
            _lineStart = _lineEnd;
        }
    }

    private void MoveCartTool(MatchController match, MatchView view, RoadViews views)
    {
        if (_activeBuildingType == RoadTools.Sign)
        {
            MoveSign(match, view, views);
            return;
        }

        BuildingView? under = DepotAt(view, match.LocalSide, _lastGroundPoint);
        _lineEnd = under?.Id ?? EntityId.None;
        bool isDragged = view.TryGetBuilding(_lineStart, out BuildingView from);
        CartToolText = isDragged ? "Now to another HQ or Depot" : "Drag from an HQ or Depot to another";
        RoadText = !isDragged || under == null || under.Id == from.Id ? string.Empty
            : $"{match.Config.Buildings.GetDisplayName(from.Definition)} to {match.Config.Buildings.GetDisplayName(under.Definition)}";
        BuildingView? ringed = isDragged ? from : under;
        if (ringed == null)
        {
            HideLine();
            return;
        }

        _drawnLine ??= DepotCircle.Create(this);
        Vector3 end = under != null && under.Id != ringed.Id ? under.Position.ToGodot() : _lastGroundPoint;
        _drawnLine.Show(ringed.Position.ToGodot(), Mathf.Max(ringed.Footprint.X, ringed.Footprint.Y) * 0.5f + 0.5f, isDragged ? [end] : [], match.Map?.Terrain);
    }

    private void FinishCartTool(MatchController match, Vector2 screenPos)
    {
        if (_activeBuildingType == RoadTools.Sign)
        {
            PlaceSign(match, screenPos);
            return;
        }

        (EntityId from, EntityId to) = (_lineStart, _lineEnd);
        if (from == to && !from.IsNone)
        {
            // Only clicked: the next click is on the other end.
            return;
        }

        _lineStart = EntityId.None;
        HideLine();
        if (from.IsNone || to.IsNone || match.LastView is not MatchView view || !view.TryGetBuilding(from, out BuildingView start))
        {
            return;
        }

        match.Submit(MatchOrder.DrawLine(match.LocalSide, from, to, FirstGoodOf(match, view, start, to)), outcome =>
        {
            if (!outcome.Succeeded)
            {
                PlacementRefusedAtCursor?.Invoke(OrderRejectionText.Format(outcome), screenPos);
                return;
            }

            NexusClashAudio.PlayCue(this, AudioCue.Build);
            CancelPlacement();
            if (match.TryGetBuilding(from, out Entities.Buildings.Building? node))
            {
                Selection?.SelectSingleBuilding(node);
            }
        });
    }

    /// <summary>What a new line starts with: what there is most of at its first end and no line brings there yet.</summary>
    private static DefinitionId FirstGoodOf(MatchController match, MatchView view, BuildingView start, EntityId to)
    {
        HashSet<DefinitionId> taken = [.. (view.Carts?.Lines ?? []).Where(line => line.From == start.Id && line.To == to).Select(line => line.Good)];
        GoodAmounts held = start.StoreFor(StoreRole.Depot)?.Held ?? [];
        IReadOnlyList<DefinitionId> goods = match.Config.Goods.All;
        return goods.Where(good => !taken.Contains(good)).OrderByDescending(good => held[good]).FirstOrDefault(goods[0]);
    }

    private static BuildingView? DepotAt(MatchView view, SideId side, Vector3 point) => view.Buildings
        .Where(building => building.Side == side && building.Detail?.Haulers != null)
        .Select(building => (building, distance: (building.Position.ToGodot() - point) with { Y = 0f }))
        .Where(each => each.distance.Length() <= Mathf.Max(each.building.Footprint.X, each.building.Footprint.Y) * 0.5f + SnapsWithin)
        .OrderBy(each => each.distance.LengthSquared())
        .Select(each => each.building).FirstOrDefault();

    private void MoveSign(MatchController match, MatchView view, RoadViews views)
    {
        CartToolText = "Click where roads cross";
        _signCell = CrossingAt(match, view, views);
        if (_signCell < 0)
        {
            RoadText = string.Empty;
            HideLine();
            return;
        }

        RoadText = NextSign(view, _signCell) is bool alongX ? $"{Name(alongX)} goes first" : "Take the sign down";
        _drawnLine ??= DepotCircle.Create(this);
        _drawnLine.Show(CartViews.CenterOf(match, _signCell), 0.9f, [], match.Map?.Terrain);

        static string Name(bool alongX) => alongX ? "West to east" : "North to south";
    }

    private void PlaceSign(MatchController match, Vector2 screenPos)
    {
        if (_signCell < 0 || match.LastView is not MatchView view)
        {
            PlacementRefusedAtCursor?.Invoke(OrderRejectionText.Format(MatchOrderKind.SetRightOfWay, OrderRejection.NoCrossingThere), screenPos);
            return;
        }

        var grid = BuildGrid.For(match.StartSettings());
        MatchOrder order = MatchOrder.SetRightOfWay(match.LocalSide, new BuildPlacement(_signCell % grid.CellsX, _signCell / grid.CellsX), NextSign(view, _signCell));
        match.Submit(order, outcome =>
        {
            if (outcome.Succeeded)
            {
                NexusClashAudio.PlayCue(this, AudioCue.Build);
                return;
            }

            PlacementRefusedAtCursor?.Invoke(OrderRejectionText.Format(outcome), screenPos);
        });
    }

    /// <summary>What a click does to the sign at <paramref name="cell"/>: along X, then along Z, then none.</summary>
    private static bool? NextSign(MatchView view, int cell) => (view.Carts?.Crossings ?? []).FirstOrDefault(crossing => crossing.Cell == cell)?.FirstAlongX switch
    {
        null => true,
        true => false,
        false => null,
    };

    /// <summary>The crossing under the cursor or beside it; -1 without one.</summary>
    private int CrossingAt(MatchController match, MatchView view, RoadViews views)
    {
        if (view.Roads is not RoadsView roads)
        {
            return -1;
        }

        var grid = BuildGrid.For(match.StartSettings());
        RoadCells cells = views.CellsOf(match);
        int found = -1;
        float nearest = float.MaxValue;
        for (int z = Math.Max(0, _roadEnd.Z - 1); z <= Math.Min(grid.CellsZ - 1, _roadEnd.Z + 1); z++)
        {
            for (int x = Math.Max(0, _roadEnd.X - 1); x <= Math.Min(grid.CellsX - 1, _roadEnd.X + 1); x++)
            {
                int cell = (z * grid.CellsX) + x;
                float distance = (grid.CellCenter(x, z).ToGodot() - _lastGroundPoint with { Y = 0f }).LengthSquared();
                if (distance < nearest && RoadLinks.IsJunction(roads.Codes, cells, cell))
                {
                    (found, nearest) = (cell, distance);
                }
            }
        }

        return found;
    }
}

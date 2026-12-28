using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.World.Roads;

namespace NexusClash.Systems.Construction;

/// <summary>
/// Drawing roads: press where one starts, drag, and let go where it ends. It turns once on the way, first along the side it was dragged off
/// to; R has it turn at the other corner. The tool stays in hand until it is put down. Everything shown comes from the view, as for a LAN Guest.
/// </summary>
public sealed partial class BuildingPlacementController
{
    /// <summary>A preview is worked out again after so many ticks, as Units and Goods come and go.</summary>
    private const int StaleAfterTicks = 6;

    private bool _isRoadTool;
    private bool _isRoadShown;

    /// <summary>Where the road being dragged starts; null while the button isn't held.</summary>
    private (int X, int Z)? _roadStart;
    private (int X, int Z) _roadEnd;
    private bool _roadAlongXFirst = true;
    private (List<int> Line, long Tick) _previewed = ([], -1);

    /// <summary>True while a road tool is in hand (<see cref="RoadTools"/>).</summary>
    public bool IsDrawingRoad => _isPlacing && _isRoadTool;

    /// <summary>The road that would be laid now; null without one, and for the tool that tears them up.</summary>
    public RoadOffer? RoadOffer { get; private set; }

    /// <summary>"12 cells for 3 Ore", or how much would be torn up; empty when nothing would happen.</summary>
    public string RoadText { get; private set; } = string.Empty;

    /// <summary>What the Side lacks for the road under the cursor.</summary>
    private string MissingForRoad => RoadOffer is { Refusal: OrderRejection.NotAffordable } offer && ActiveMatch is MatchController match
        ? match.Config.Goods.FormatMissing(offer.Cost, match.LastView is MatchView view ? RoadPreview.GoodsToPay(view, match.LocalSide) : default)
        : string.Empty;

    /// <summary>Draws a road from <paramref name="from"/> to <paramref name="to"/> as if the mouse did it, and lets go there. For verifiers.</summary>
    public void DrawRoad(Vector3 from, Vector3 to, bool letGo = true)
    {
        MoveRoadTo(from, _lastScreenPos);
        StartRoad();
        MoveRoadTo(to, _lastScreenPos);
        if (letGo)
        {
            FinishRoad(_lastScreenPos);
        }
    }

    private void BeginRoad(Simulation.Definitions.DefinitionId tool)
    {
        MatchController? match = ActiveMatch;
        if (match == null || !RoadTools.Of(match.Config).Contains(tool) || match.HasMatchEnded || match.IsSpectating)
        {
            return;
        }

        bool wasInHand = _isPlacing && _activeBuildingType == tool;
        CancelPlacement();
        if (wasInHand)
        {
            return;
        }

        _activeBuildingType = tool;
        _isRoadTool = true;
        _isPlacing = true;
        _roadAlongXFirst = true;
        PlacementModeChanged?.Invoke(true, tool);
    }

    private void PutRoadToolDown()
    {
        _isRoadTool = false;
        _roadStart = null;
        PutCartToolDown();
        HideRoad();
    }

    private void HideRoad()
    {
        HideLine();
        ClearChargeReach();
        if (!_isRoadShown)
        {
            return;
        }

        _isRoadShown = false;
        RoadOffer = null;
        RoadText = string.Empty;
        ForgetClearing();
        _previewed = ([], -1);
        RoadViews.FindFor(ActiveMatch)?.ShowDraft(null, []);
    }

    private void StartRoad()
    {
        _roadStart = _hasGroundPoint ? _roadEnd : null;
        if (RoadTools.IsForCarts(_activeBuildingType))
        {
            StartCartTool();
        }
    }

    private void TurnRoad()
    {
        _roadAlongXFirst = !_roadAlongXFirst;
        if (_hasGroundPoint)
        {
            MoveRoadTo(_lastGroundPoint, _lastScreenPos);
        }
    }

    private void MoveRoadTo(Vector3 groundPoint, Vector2 screenPos)
    {
        _lastGroundPoint = groundPoint;
        _lastScreenPos = screenPos;
        if (ActiveMatch is not { LastView: MatchView view, IsInitialized: true } match || RoadViews.FindFor(match) is not RoadViews views)
        {
            return;
        }

        var grid = BuildGrid.For(match.StartSettings());
        _hasGroundPoint = grid.TryCellAt(groundPoint.ToNumerics(), out int x, out int z);
        if (!_hasGroundPoint)
        {
            HideRoad();
            return;
        }

        if (RoadTools.IsForCarts(_activeBuildingType))
        {
            _roadEnd = (x, z);
            _isRoadShown = true;
            MoveCartTool(match, view, views);
            return;
        }

        ShowChargeReach(match, match.LocalSide, groundPoint);

        // The first cell it is dragged to says which way it goes first.
        if (_roadStart is (int, int) start && _roadEnd == start && (x, z) != start)
        {
            _roadAlongXFirst = Math.Abs(x - start.X) >= Math.Abs(z - start.Z);
        }

        _roadEnd = (x, z);
        List<int> line = RoadGround.CellsBetween(grid, _roadStart ?? _roadEnd, _roadEnd, _roadAlongXFirst);
        if (line.SequenceEqual(_previewed.Line) && view.Tick - _previewed.Tick is >= 0 and < StaleAfterTicks)
        {
            return;
        }

        _previewed = (line, view.Tick);
        _isRoadShown = true;
        Preview(match, view, views, line);
    }

    private void Preview(MatchController match, MatchView view, RoadViews views, List<int> line)
    {
        RoadKind kind = RoadTools.KindOf(_activeBuildingType);
        ForgetClearing();
        if (kind == RoadKind.None)
        {
            HashSet<int> planned = [.. (view.Roads?.Plans ?? []).Where(plan => plan.Side == match.LocalSide).Select(plan => plan.Cell)];
            List<int> found = line.FindAll(cell => view.Roads?.Codes[cell] != 0 || planned.Contains(cell));
            views.ShowDraft(null, found);
            RoadText = found.Count > 0 ? $"Tear up {CellsText(found.Count)}" : string.Empty;
            CursorMessageHidden?.Invoke(false);
            return;
        }

        RoadOffer offer = RoadPreview.Of(view, match.Definitions!, match.StartSettings(), views.CellsOf(match), match.LocalSide, kind, line);
        RoadOffer = offer;
        Clearing = ClearingPreview.ForRoad(view, match.Definitions!, match.StartSettings(), offer.Cells);
        views.ShowDraft(offer, []);
        int free = offer.Cells.Count(cell => cell.Answer == RoadAnswer.Free);
        RoadText = free == 0 ? string.Empty
            : offer.Cost.IsEmpty ? CellsText(free)
            : $"{CellsText(free)} for {string.Join(" and ", offer.Cost.Select(cost => $"{cost.Amount} {match.Config.Goods.GetDisplayName(cost.Good)}"))}";
        if (free == 0)
        {
            CursorMessageShown?.Invoke(match.LockTextOf(match.LocalSide, _activeBuildingType, place: BuildGrid.For(match.StartSettings()).CellCenter(line[0] % view.Roads!.CellsX, line[0] / view.Roads.CellsX)) ?? OrderRejectionText.Format(MatchOrderKind.PlaceRoad, offer.Refusal), _lastScreenPos);
        }
        else
        {
            CursorMessageHidden?.Invoke(false);
        }
    }

    private static string CellsText(int cells) => cells == 1 ? "1 cell" : $"{cells} cells";

    private void FinishRoad(Vector2 screenPos)
    {
        (int X, int Z)? from = _roadStart;
        _roadStart = null;
        if (from is not (int, int) start || ActiveMatch is not MatchController match || LanSession.From(this) is { IsLanMatch: true, IsGameplayReady: false })
        {
            return;
        }

        if (RoadTools.IsForCarts(_activeBuildingType))
        {
            FinishCartTool(match, screenPos);
            return;
        }

        SideId side = match.LocalSide;
        RoadKind kind = RoadTools.KindOf(_activeBuildingType);
        EntityId[] workers = [.. WorkersFor(match, side)];
        MatchOrder order = kind == RoadKind.None
            ? MatchOrder.TearUpRoad(side, start, _roadEnd, _roadAlongXFirst, workers)
            : MatchOrder.PlaceRoad(side, kind, start, _roadEnd, _roadAlongXFirst, workers);
        match.Submit(order, outcome =>
        {
            if (outcome.Succeeded)
            {
                NexusClashAudio.PlayCue(this, AudioCue.Build);
                return;
            }

            PlacementRefusedAtCursor?.Invoke(OrderRejectionText.Format(outcome), screenPos);
        });
        _previewed = ([], -1);
    }

    /// <summary>Who goes to work on it: the selected Units that build, or else the nearest Idle one.</summary>
    private IEnumerable<EntityId> WorkersFor(MatchController match, SideId side)
    {
        if (match.LastView is not MatchView view || match.Definitions is not { } definitions)
        {
            return [];
        }

        List<UnitView> able = [.. view.Units.Where(unit => unit.Side == side && definitions.GetUnit(unit.Definition).CanBuild)];
        IReadOnlyCollection<EntityId> selected = Selection?.SelectedUnitIds ?? [];
        return able.Exists(unit => selected.Contains(unit.Id))
            ? able.Where(unit => selected.Contains(unit.Id)).Select(unit => unit.Id)
            : able.Where(unit => unit.Detail?.Activity.Kind == UnitActivityKind.Idle)
                .OrderBy(unit => unit.Position.ToGodot().DistanceSquaredTo(_lastGroundPoint)).Take(1).Select(unit => unit.Id);
    }
}

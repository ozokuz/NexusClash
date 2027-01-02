using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.World.Environments;

namespace NexusClash.World.Roads;

/// <summary>Draws the roads a viewer knows, what their Team has planned, and the road being drawn under the cursor.</summary>
public sealed partial class RoadViews : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private RoadLayer _laid = null!;
    [Export] private RoadLayer _planned = null!;
    [Export] private RoadLayer _tornUp = null!;
    [Export] private RoadLayer _drawn = null!;
    [Export] private RoadLayer _refused = null!;
    /// <summary>The look of a drawn road that can be laid, and of one the Side can't pay.</summary>
    [Export] private Material _affordableLook = null!;
    [Export] private Material _tooDearLook = null!;
    /// <summary>What lies over a road that is muddy.</summary>
    [Export] private Material _mud = null!;

    private RoadsView? _shown;
    private RoadCells? _cells;
    private BuildGrid _grid;

    public RoadLayer Laid => _laid;

    public RoadLayer Planned => _planned;

    public RoadLayer TornUp => _tornUp;

    public RoadLayer Drawn => _drawn;

    /// <summary>The road views of <paramref name="match"/>, if it has a scene.</summary>
    public static RoadViews? FindFor(MatchController? match) => match?.GetNodeOrNull<RoadViews>("%Roads");

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }
    }

    /// <summary>Which cells lie next to each other in this match, for whoever previews a road.</summary>
    public RoadCells CellsOf(MatchController match)
    {
        if (_cells == null)
        {
            _grid = BuildGrid.For(match.StartSettings());
            _cells = new RoadCells(_grid, match.Map?.Terrain);
        }

        return _cells;
    }

    /// <summary>What the player is drawing: <paramref name="offer"/>, or with none the cells of <paramref name="tornUp"/> that would go.</summary>
    public void ShowDraft(RoadOffer? offer, IReadOnlyList<int> tornUp)
    {
        if (_matchController is not MatchController match || _shown is not RoadsView roads)
        {
            return;
        }

        DraftCell[] free = [.. (offer?.Cells ?? []).Where(cell => cell.Answer == RoadAnswer.Free)];
        DraftCell[] bad = [.. (offer?.Cells ?? []).Where(cell => cell.Answer is RoadAnswer.Blocked or RoadAnswer.Unknown or RoadAnswer.NotStraight)];
        byte[] codes = roads.WithPlansOf(match.LocalSide);
        foreach (DraftCell cell in free)
        {
            codes[cell.Cell] = cell.Becomes.Code;
        }

        _drawn.Look = offer?.Refusal == OrderRejection.NotAffordable ? _tooDearLook : _affordableLook;
        DrawOn(_drawn, codes, free.Select(cell => cell.Cell));
        foreach (DraftCell cell in bad)
        {
            codes[cell.Cell] = RoadCell.Of(RoadKind.Dirt).Code;
        }

        DrawOn(_refused, tornUp.Count > 0 ? roads.WithPlansOf(match.LocalSide) : codes, tornUp.Count > 0 ? tornUp : bad.Select(cell => cell.Cell));
    }

    /// <summary>Shows the roads that a Hazard of this world turns to mud as muddy while they are, and in the Omen where that will be.</summary>
    private void ShowMud(MatchView view)
    {
        if (view.Weather is not { } weather || _matchController?.Config?.PlayedEnvironment.Storm is not { } storm)
        {
            return;
        }

        bool isOmen = weather.Phase == WeatherPhase.Omen;
        foreach (HazardDefinition hazard in storm.Hazards)
        {
            if (hazard.MudRoad != RoadKind.None)
            {
                _laid.Cover(hazard.MudRoad, weather.IsMuddy ? hazard.MudLook ?? _mud : isOmen && storm.HazardsOf(weather.KnownNumber).Contains(hazard) ? hazard.MudOmenLook : null);
            }
        }
    }

    private void Draw(MatchView view)
    {
        ShowMud(view);
        if (view.Roads is not RoadsView roads || ReferenceEquals(roads, _shown) || _matchController is not MatchController match)
        {
            return;
        }

        CellsOf(match);
        bool isNews = _shown == null || !roads.Equals(_shown);
        _shown = roads;
        if (!isNews)
        {
            return;
        }

        DrawOn(_laid, roads.Codes, CellsWithRoad(roads));
        byte[] planned = roads.Codes.ToArray();
        foreach (RoadPlanView plan in roads.Plans)
        {
            if (plan.Becomes.Kind != RoadKind.None)
            {
                planned[plan.Cell] = plan.Becomes.Code;
            }
        }

        DrawOn(_planned, planned, roads.Plans.Where(plan => plan.Becomes.Kind != RoadKind.None).Select(plan => plan.Cell).Distinct());
        DrawOn(_tornUp, roads.Codes, roads.Plans.Where(plan => plan.Becomes.Kind == RoadKind.None).Select(plan => plan.Cell).Distinct());
    }

    private static List<int> CellsWithRoad(RoadsView roads)
    {
        List<int> cells = [];
        for (int cell = 0; cell < roads.Codes.Length; cell++)
        {
            if (roads.Codes[cell] != 0)
            {
                cells.Add(cell);
            }
        }

        return cells;
    }

    private void DrawOn(RoadLayer layer, System.ReadOnlySpan<byte> codes, IEnumerable<int> shown) =>
        layer.Draw(codes, shown, _cells!, _grid, _matchController!.Map?.Terrain);
}

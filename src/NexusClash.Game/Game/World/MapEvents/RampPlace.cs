using System;
using System.Linq;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;

namespace NexusClash.World.MapEvents;

/// <summary>The Ramp that begins the match closed, authored in ramp_place.tscn: half a bridge that nobody can cross, with a board of who gave what. Once it is whole its sign says what it costs to build behind it, and who gets that.</summary>
public sealed partial class RampPlace : EventPlace
{
    [Export] private Node3D _bridge = null!;
    [Export] private Node3D _slope = null!;
    [Export] private Node3D _rest = null!;
    [Export] private Node3D _blocks = null!;
    [Export] private Node3D _board = null!;
    [Export] private Node3D[] _bars = [];

    private EventWork? _work;
    private string _note = string.Empty;

    /// <summary>True once Units can cross it.</summary>
    public bool IsWhole => _rest.Visible;

    protected override string Note => _note;

    public override void Begin(EventGroundView ground, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(match);
        base.Begin(ground, match);
        MapTerrain terrain = match.Map!.Terrain;
        terrain.TryWorldToCell(ground.Position, out int x, out int z);
        MapRamp ramp = terrain.Ramps.First(each => each.Contains(x, z));

        // Its models lead up from +Z, on the ground at the foot.
        (int upX, int upZ) = ramp.UphillStep;
        _bridge.Rotation = _slope.Rotation = new Vector3(0f, Mathf.Atan2(-upX, -upZ), 0f);
        _bridge.Position = new Vector3(0f, (ramp.LowLevel * MapTerrain.LevelHeight) - ground.Position.Y, 0f);
    }

    /// <summary>Shows how the Ramp is, and the work on it, whether its event is open or was left open.</summary>
    public void ShowRamp(ClosedRampView ramp, MapEventView? mapEvent, MatchController match)
    {
        ArgumentNullException.ThrowIfNull(ramp);
        ArgumentNullException.ThrowIfNull(match);
        (_rest.Visible, _blocks.Visible) = (ramp.IsOpen, !ramp.IsOpen);
        var work = mapEvent?.Contest as ShareWorkView;
        _work = work == null || work.IsDone ? null : new BringWork(MostMissing(work), mapEvent!.Id);
        _note = work == null ? string.Empty : string.Join(", ", work.Needs.Select((need, i) => $"{match.Config.Goods.GetDisplayName(need.Good)} {work.Come(i)}/{need.Amount}"));
        ShowBoard(work == null ? [.. ramp.Shares.Select(share => (share.Side, share.PerMille))] : [.. work.Given.Select(given => (given.Side, given.PerMille))]);
        ShowEvent(mapEvent, 0, match);
        if (mapEvent == null && ramp.IsOpen && ramp.Toll.Hundredths > 0)
        {
            int own = ramp.Shares.FirstOrDefault(share => share.Side == match.LocalSide).PerMille;
            Say($"Toll: {CreditsText.Whole(ramp.Toll)} for each building up there{(own > 0 ? $"\nYou get {own / 10f:0.#}% of it" : string.Empty)}");
        }
    }

    /// <summary>Brings what is missing most.</summary>
    public override EventWork? WorkAt(Vector3 point) => _work;

    private void ShowBoard((SideId Side, int PerMille)[] shares)
    {
        _board.Visible = shares.Length > 0;
        for (int i = 0; i < _bars.Length; i++)
        {
            _bars[i].Visible = i < shares.Length;
            if (i >= shares.Length)
            {
                continue;
            }

            _bars[i].Scale = new Vector3(Mathf.Max(0.02f, shares[i].PerMille / 1000f), 1f, 1f);
            foreach (MeshInstance3D part in _bars[i].FindChildren("*SideColor*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
            {
                part.MaterialOverride = SidePaletteResource.Default.Of(shares[i].Side).BuildingMaterial;
            }
        }
    }

    private static Simulation.Definitions.DefinitionId MostMissing(ShareWorkView work) =>
        work.Needs[Enumerable.Range(0, work.Needs.Count).MaxBy(i => (work.Needs[i].Amount - work.Come(i)) / (float)work.Needs[i].Amount)].Good;
}

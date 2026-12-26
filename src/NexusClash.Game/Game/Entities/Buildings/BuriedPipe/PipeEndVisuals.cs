using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.BuriedPipe;

/// <summary>The end of a pipe turns its flange to the building it belongs to, and shows in its window what flows through it.</summary>
public sealed partial class PipeEndVisuals : KnowHowVisuals
{
    [Export] private Node3D _model = null!;
    [Export] private MeshInstance3D _window = null!;
    [Export] private Material _empty = null!;

    private StandardMaterial3D? _tint;
    private bool _isTurned;

    protected override void Show(BuildingView building)
    {
        LinkDetail? detail = LinkEnds.At(Match, building)?.Detail;
        if (!_isTurned)
        {
            _isTurned = true;
            EntityId known = detail == null ? EntityId.None : detail.A == building.Id ? detail.HostA : detail.HostB;
            foreach (BuildingView host in Match!.LastView!.Buildings)
            {
                if ((known.IsNone || host.Id == known) && host.Side == building.Side && host.Id != building.Id && PipeSites.AreFlush(building.Position, building.Footprint, host.Position, host.Footprint))
                {
                    TurnTo(building, host);
                    break;
                }
            }
        }

        Color? color = detail?.Good is { } good ? Match!.Config.Goods.Find(good)?.BarColor ?? Colors.White : null;
        if (color is not Color shown)
        {
            _window.MaterialOverride = _empty;
            return;
        }

        _tint ??= new StandardMaterial3D { Roughness = 0.4f };
        _tint.AlbedoColor = shown;
        _window.MaterialOverride = _tint;
    }

    private void TurnTo(BuildingView building, BuildingView host)
    {
        float x = host.Position.X - building.Position.X;
        float z = host.Position.Z - building.Position.Z;
        bool isBesideX = Mathf.Abs(x) - ((host.Footprint.X + building.Footprint.X) * 0.5f) > Mathf.Abs(z) - ((host.Footprint.Y + building.Footprint.Y) * 0.5f);
        // Its flange looks to -Z.
        _model.GlobalRotation = new Vector3(0f, isBesideX ? (x > 0f ? -Mathf.Pi / 2f : Mathf.Pi / 2f) : (z > 0f ? Mathf.Pi : 0f), 0f);
    }
}

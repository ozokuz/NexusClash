using Godot;
using NexusClash.Entities.Parcels;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings.CliffHoist;

/// <summary>The moving parts of a Cliff Hoist: its jib swings from behind it out over the edge, and then the rope lets the platform down to its foot.</summary>
public sealed partial class HoistVisuals : KnowHowVisuals
{
    /// <summary>The part of a trip in which the jib swings; the rest is for the rope.</summary>
    private const float SwingShare = 0.35f;

    [Export] private Node3D _jib = null!;
    [Export] private Node3D _rope = null!;
    [Export] private Node3D _platform = null!;
    [Export] private Node3D _loadPoint = null!;

    private CarriedLoad? _load;
    private float _shown = -1f;

    /// <summary>How far down the platform is, from 0 behind the crane to 1 at the foot of the Cliff.</summary>
    public float Lowered => _shown;

    /// <summary>What hangs in it now.</summary>
    public DefinitionId? Load => _load?.Good;

    protected override void Show(BuildingView building)
    {
        if (LinkEnds.At(Match, building) is not LinkView link)
        {
            return;
        }

        _load ??= CarriedLoad.Create(_loadPoint);
        _load.Transform = Transform3D.Identity;
        _load.Show(link.Load?.Good, Match!.Config.Goods);
        if (Mathf.IsEqualApprox(link.Share, _shown))
        {
            return;
        }

        _shown = link.Share;
        _jib.Rotation = new Vector3(0f, Mathf.Pi * (1f - Mathf.SmoothStep(0f, SwingShare, _shown)), 0f);
        float down = Mathf.SmoothStep(SwingShare, 1f, _shown) * (link.From.Y - link.To.Y);
        _platform.Position = _platform.Position with { Y = 0.37f - down };
        _rope.Scale = _rope.Scale with { Y = _rope.Position.Y - _platform.Position.Y };
    }
}

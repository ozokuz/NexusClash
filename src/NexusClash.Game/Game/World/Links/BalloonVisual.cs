using Godot;
using NexusClash.Data;
using NexusClash.Entities.Parcels;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;

namespace NexusClash.World.Links;

/// <summary>One balloon, authored in balloon_visual.tscn: at its Mast, on its way with a parcel below it, or as a heap of cloth where the next one is sewn. It can be clicked while it flies.</summary>
public sealed partial class BalloonVisual : Node3D
{
    /// <summary>One that is further away than this in the next view didn't fly there.</summary>
    private const float LongestStep = 4f;

    /// <summary>How much of its way it takes to rise from a Mast, and to come down to the other.</summary>
    private const float Climb = 0.12f;

    [Export] private Node3D _whole = null!;
    [Export] private Node3D _fallen = null!;
    [Export] private Node3D _loadPoint = null!;
    [Export] private CollisionShape3D _hitShape = null!;
    [Export] private MeshInstance3D[] _sideColored = [];

    /// <summary>Where it hangs at a Mast, above the ground in the middle of that.</summary>
    [Export] private Vector3 _moored;

    /// <summary>Where the heap of cloth lies beside its Mast.</summary>
    [Export] private Vector3 _fallenOffset;

    private CarriedLoad? _load;
    private Vector3 _from;
    private Vector3 _to;
    private float _span = 1f;
    private float _elapsed = 1f;

    public LinkView? View { get; private set; }

    public bool IsFlying => View?.InAir != null;

    public bool IsDown => _fallen.Visible;

    public void ShowView(LinkView link, MatchGoods goods, float seconds)
    {
        bool isNew = View == null;
        View = link;
        if (isNew)
        {
            _load = CarriedLoad.Create(_loadPoint);
            _load.Transform = Transform3D.Identity;
            Material? colour = SidePaletteResource.Default.Of(link.Side).BuildingMaterial;
            foreach (MeshInstance3D part in _sideColored)
            {
                part.MaterialOverride = colour;
            }
        }

        bool isDown = link.Trouble == LinkTrouble.ShotDown;
        (_whole.Visible, _fallen.Visible) = (!isDown, isDown);
        _hitShape.Disabled = !IsFlying;
        _load!.Show(link.Load?.Good, goods);

        Vector3 ground = link.From.ToGodot().Lerp(link.To.ToGodot(), link.Share);
        Vector3 place = isDown ? ground + _fallenOffset
            : link.InAir is { } air ? (ground + _moored).Lerp(air.ToGodot(), Mathf.SmoothStep(0f, Climb, Mathf.Min(link.Share, 1f - link.Share)))
            : ground + _moored;
        bool jumps = isNew || seconds <= 0f || Position.DistanceTo(place) > LongestStep;
        (_from, _to, _span, _elapsed) = (jumps ? place : Position, place, Mathf.Max(seconds, 0.001f), 0f);
        if (jumps)
        {
            Position = place;
        }
    }

    public override void _Process(double delta)
    {
        if (_elapsed < _span && _from != _to)
        {
            _elapsed += (float)delta;
            Position = _from.Lerp(_to, Mathf.Clamp(_elapsed / _span, 0f, 1f));
        }
    }
}

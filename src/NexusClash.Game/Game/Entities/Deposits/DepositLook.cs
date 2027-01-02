using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits.Growth;
using NexusClash.World.Environments;

namespace NexusClash.Entities.Deposits;

/// <summary>One of the ways a Deposit can look.</summary>
/// <param name="Young">What it looks like at each step of its growth; empty for one that doesn't grow up.</param>
internal sealed record DepositVariant(DepositShape Grown, IReadOnlyDictionary<TreeStep, DepositShape> Young);

/// <summary>What the Deposits of one Good, or the pieces of one fill, look like. Each is made once and shared by all of them.</summary>
internal sealed class DepositLook
{
    /// <summary>The footprint that the art of the Goods was modelled for: a scene draws it that much larger as its own footprint is.</summary>
    private const float ArtFootprint = 1.3f;

    /// <summary>The footprint of the trees that the steps of growth were modelled for.</summary>
    private const float GrownFootprint = 2f;

    /// <summary>How wide the room is that a click takes for a piece of a fill at its foot, as a share of its footprint: about what a trunk and its roots take.</summary>
    private const float FootShare = 0.6f;

    private static readonly Dictionary<Resource, DepositLook> _made = [];

    private readonly DepositVariant[] _variants;
    private readonly Vector3 _foot;
    private readonly Func<Vector2, int, float> _scaleOf;
    private readonly float? _youngScale;

    private DepositLook(DepositVariant[] variants, Vector2 footprint, Vector3 foot, Vector2 growthSteps, PackedScene? fallenIn, Func<Vector2, int, float> scaleOf, float? youngScale = null)
    {
        _variants = variants;
        Footprint = footprint;
        _foot = foot;
        GrowthSteps = growthSteps;
        FallenIn = fallenIn;
        _scaleOf = scaleOf;
        _youngScale = youngScale;
    }

    /// <summary>The width and depth of one that nobody gave another.</summary>
    public Vector2 Footprint { get; }

    /// <summary>From how much of its Yield on a young one looks like the second and the third step.</summary>
    public Vector2 GrowthSteps { get; }

    /// <summary>What stays where a Deep Pit fell in on it.</summary>
    public PackedScene? FallenIn { get; }

    /// <summary>What Deposits of <paramref name="scene"/> look like.</summary>
    public static DepositLook Of(PackedScene scene)
    {
        if (!_made.TryGetValue(scene, out DepositLook? look))
        {
            DepositScene library = scene.Instantiate<DepositScene>();
            look = new DepositLook([.. library.Variants()], library.FootprintSize, library.Foot, library.GrowthSteps, library.FallenIn, (footprint, _) => footprint.X / ArtFootprint);
            library.Free();
            _made[scene] = look;
        }

        return look;
    }

    /// <summary>What the pieces of <paramref name="fill"/> look like: its own models, or without any those of <paramref name="scene"/>, its Good's. A Good that is only ever found in such pieces has none.</summary>
    public static DepositLook Of(FillDefinition fill, PackedScene? scene)
    {
        FillModelDefinition[] models = [.. fill.Models.Where(model => model.Model != null)];
        if (models.Length == 0)
        {
            return Of(scene ?? throw new InvalidOperationException($"The fill {fill.Id} has neither models nor a Good with a DepositScene."));
        }

        if (!_made.TryGetValue(fill, out DepositLook? look))
        {
            DepositLook? ofGood = scene == null ? null : Of(scene);
            Vector2 footprint = fill.FootprintSize;
            look = new DepositLook(
                [.. models.Select(VariantOf)], footprint, new Vector3(footprint.X, footprint.X, footprint.Y) * FootShare, ofGood?.GrowthSteps ?? Vector2.One, ofGood?.FallenIn,
                (_, variant) => models[variant].Scale, GrownFootprint / ArtFootprint);
            _made[fill] = look;
        }

        return look;
    }

    /// <summary>Which of its ways to look one turned by <paramref name="yawDegrees"/> has. The turn is as good as luck, and every player draws the same one from the Map seed.</summary>
    public int VariantAt(float yawDegrees) => Mathf.PosMod((int)(yawDegrees * 10f), _variants.Length);

    public bool GrowsUp(int variant) => _variants[variant].Young.Count > 0;

    public DepositShape ShapeOf(int variant, TreeStep step) => step == TreeStep.Grown ? _variants[variant].Grown : _variants[variant].Young[step];

    /// <summary>How large one is drawn that takes <paramref name="footprint"/>.</summary>
    public float ScaleOf(int variant, TreeStep step, Vector2 footprint) =>
        _scaleOf(footprint, variant) * (step == TreeStep.Grown ? 1f : _youngScale ?? 1f);

    /// <summary>The room at the foot of one that takes <paramref name="footprint"/>, from the middle of its footprint.</summary>
    public Aabb FootOf(Vector2 footprint)
    {
        Vector3 size = _foot * (footprint.X / Footprint.X);
        return new Aabb(new Vector3(size.X * -0.5f, 0f, size.Z * -0.5f), size);
    }

    private static DepositVariant VariantOf(FillModelDefinition model)
    {
        Node3D made = model.Model!.Instantiate<Node3D>();
        DepositVariant variant = new(DepositShape.Join(made, made.Transform), TreeGrowth.ShapesOf(model.Growth));
        made.Free();
        return variant;
    }
}

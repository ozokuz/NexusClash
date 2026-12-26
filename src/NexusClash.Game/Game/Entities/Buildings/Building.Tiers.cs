using System;
using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

/// <summary>An HQ in a Match mode with Tiers: it looks like the Tier it has, and wears scaffolding while it is closed for the next.</summary>
public sealed partial class Building
{
    private TierLook? _tierLook;
    private PackedScene? _tierLookScene;
    private UpgradeVisuals? _tierScaffold;

    /// <summary>What it looks like at its Tier; null while it wears its own meshes.</summary>
    public TierLook? TierLook => _tierLook;

    /// <summary>True while scaffolding shows that it is closed for its next Tier.</summary>
    public bool ShowsTierScaffold => _tierScaffold is { ShowsScaffold: true };

    private void ShowTier(BuildingView view)
    {
        if (view.Tier is not int tier)
        {
            return;
        }

        if (Config?.TierLookOf(Side, tier) is PackedScene look && look != _tierLookScene)
        {
            WearLook(look);
        }

        bool isClosed = view.Conditions.HasFlag(BuildingConditionFlags.ClosedForTier);
        if (isClosed)
        {
            _tierScaffold ??= UpgradeVisuals.Create(this, _footprintSize);
        }

        _tierScaffold?.ShowScaffold(isClosed);
    }

    /// <summary>Puts <paramref name="scene"/> in place of its own meshes, or of the Tier before. What a Rule state piles up around the HQ stays, and so do its lamps.</summary>
    private void WearLook(PackedScene scene)
    {
        if (_operationalVisuals == null)
        {
            return;
        }

        _tierLookScene = scene;
        foreach (Node part in _operationalVisuals.GetChildren())
        {
            if (part != PowerVisuals && !Array.Exists(_levelVisuals, level => part == level || part.IsAncestorOf(level)))
            {
                part.QueueFree();
            }
        }

        _tierLook = scene.Instantiate<TierLook>();
        _operationalVisuals.AddChild(_tierLook);
        _sideMaterialSlots = _tierLook.SideMeshes;
        ApplySideMaterials(Side);
        if (_healthBarAnchor != null)
        {
            _healthBarAnchor.Position = _healthBarAnchor.Position with { Y = _tierLook.HealthBarHeight };
        }

        ReapplyPlayerVisibility();
    }
}

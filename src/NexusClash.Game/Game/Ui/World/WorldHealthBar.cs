using Godot;
using NexusClash.App;
using NexusClash.Entities;

namespace NexusClash.Ui.World;

/// <summary>
/// Lightweight world-space health bar rendered over selected or damaged visible Robots,
/// Buildings, and Construction sites. Authored in world_health_bar.tscn and instanced at
/// each entity's HealthBarAnchor.
/// </summary>
public sealed partial class WorldHealthBar : Node3D
{
    public const string ScenePath = "res://Game/Ui/World/world_health_bar.tscn";

    [Export] private Node3D barRoot = null!;
    [Export] private MeshInstance3D backgroundMesh = null!;
    [Export] private MeshInstance3D fillMesh = null!;
    [Export] private StandardMaterial3D fillHighMaterial = null!;
    [Export] private StandardMaterial3D fillMidMaterial = null!;
    [Export] private StandardMaterial3D fillLowMaterial = null!;
    [Export] private float barHeight = 0.16f;
    [Export] private float borderPadding = 0.05f;

    private SideEntity? entity;
    private float barWidth = 1.3f;
    private bool isVisible;

    public new bool IsVisible => isVisible;

    /// <summary>Instantiates the authored world_health_bar.tscn under <paramref name="parent"/>.</summary>
    public static WorldHealthBar Create(Node parent, string name = "WorldHealthBar")
    {
        WorldHealthBar bar = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<WorldHealthBar>();
        bar.Name = name;
        parent.AddChild(bar);
        return bar;
    }

    public void BindEntity(SideEntity owner)
    {
        entity = owner;
    }

    public bool OwnsNode(Node? node)
    {
        return barRoot != null && node != null && (node == barRoot || barRoot.IsAncestorOf(node));
    }

    public override void _Ready()
    {
        ResolveEntity();
        Refresh();
    }

    public override void _Process(double delta)
    {
        SideEntity? owner = ResolveEntity();
        bool shouldShow = ShouldBeVisible(owner);
        if (shouldShow != isVisible)
        {
            Refresh();
        }

        if (!isVisible || barRoot == null || !IsInsideTree())
        {
            return;
        }

        Camera3D? cam = GetViewport()?.GetCamera3D();
        if (cam != null && GodotObject.IsInstanceValid(cam))
        {
            barRoot.GlobalBasis = cam.GlobalBasis;
        }
    }

    public void Refresh()
    {
        SideEntity? owner = ResolveEntity();
        bool shouldShow = ShouldBeVisible(owner);
        isVisible = shouldShow;

        if (!shouldShow || owner == null)
        {
            if (barRoot != null && GodotObject.IsInstanceValid(barRoot))
            {
                barRoot.Visible = false;
            }
            return;
        }

        if (barRoot == null || !GodotObject.IsInstanceValid(barRoot))
        {
            return;
        }

        barWidth = Mathf.Max(0.9f, owner.HealthBarWidth);
        barRoot.Visible = true;
        barRoot.Position = GetParent() == owner
            ? new Vector3(0f, owner.HealthBarHeight, 0f)
            : Vector3.Zero;

        if (backgroundMesh != null && GodotObject.IsInstanceValid(backgroundMesh))
        {
            backgroundMesh.Position = Vector3.Zero;
            backgroundMesh.Scale = new Vector3(barWidth + borderPadding * 2f, barHeight + borderPadding * 2f, 1f);
        }

        float fraction = owner.HealthFraction;
        float fillWidth = Mathf.Max(0.01f, barWidth * fraction);
        if (fillMesh != null && GodotObject.IsInstanceValid(fillMesh))
        {
            fillMesh.Scale = new Vector3(fillWidth, barHeight, 1f);
            fillMesh.Position = new Vector3((fillWidth - barWidth) * 0.5f, 0f, 0.01f);
            fillMesh.MaterialOverride = GetFillMaterial(fraction);
        }
    }

    private SideEntity? ResolveEntity()
    {
        if (entity != null && GodotObject.IsInstanceValid(entity))
        {
            return entity;
        }

        Node? current = GetParent();
        while (current != null)
        {
            if (current is SideEntity owner)
            {
                entity = owner;
                return entity;
            }
            current = current.GetParent();
        }

        return null;
    }

    private static bool ShouldBeVisible(SideEntity? owner)
    {
        return owner != null
            && GodotObject.IsInstanceValid(owner)
            && owner.IsAlive
            && owner.IsVisibleToPlayer
            && owner.Visible
            && (owner.IsSelected || owner.IsDamaged);
    }

    private StandardMaterial3D GetFillMaterial(float fraction)
    {
        if (fraction > 0.55f)
        {
            return fillHighMaterial;
        }

        if (fraction > 0.25f)
        {
            return fillMidMaterial;
        }

        return fillLowMaterial;
    }
}

using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation;
using NexusClash.Systems.FogOfWar;

namespace NexusClash.Systems.Combat;

/// <summary>
/// Short-lived unlit shot tracer beam for Combat unit and Turret fire.
/// Drawn as a primitive MeshInstance3D BoxMesh and auto-cleaned up after its lifetime expires.
/// Ported 1:1 from Unity's CombatTracer.
/// </summary>
public sealed partial class CombatTracer : Node3D
{
    private static readonly Dictionary<(SideId Side, bool IsMiss), StandardMaterial3D> _materials = new();
    private static BoxMesh? _sharedUnitBox;
    private static readonly StringName _group = "combat_tracers";

    private static BoxMesh SharedUnitBox => _sharedUnitBox ??= new BoxMesh { Size = Vector3.One };

    /// <summary>How many shot tracers were asked for since the app started, whether or not one could be shown.</summary>
    public static int SpawnedCount { get; private set; }

    /// <summary>How many of <see cref="SpawnedCount"/> were missed shots.</summary>
    public static int MissedSpawnedCount { get; private set; }

    /// <summary>How many of <see cref="SpawnedCount"/> were shots a shield blocked.</summary>
    public static int BlockedSpawnedCount { get; private set; }

    private static readonly Color _shieldFlashColour = new(0.75f, 0.92f, 1f);
    private static StandardMaterial3D? _shieldFlashMaterial;

    private float _lifetime = 0.12f;

    public float RemainingLifetime => _lifetime;
    public ShotResult Result { get; private set; }

    public static CombatTracer? Spawn(Vector3 start, Vector3 end, SideId side, Node? parent = null, ShotResult result = ShotResult.Hit)
    {
        bool isMiss = result == ShotResult.Missed;
        var match = MatchController.FindFor(parent);
        FogOfWarSystem? fog = match?.FogOfWar ?? FogOfWarSystem.FindFor(parent);
        if (fog != null && fog.IsInitialized
            && !fog.IsPositionInLocalView(start)
            && !fog.IsPositionInLocalView(end))
        {
            return null;
        }

        Vector3 delta = end - start;
        float length = delta.Length();
        if (length < 0.05f)
        {
            return null;
        }

        SpawnedCount++;
        if (isMiss)
        {
            MissedSpawnedCount++;
        }
        else if (result == ShotResult.Blocked)
        {
            BlockedSpawnedCount++;
        }

        Node? container = parent
            ?? (Node?)match?.BuildingsContainer
            ?? match?.GetParent()
            ?? match;
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.IsInsideTree())
        {
            return null;
        }

        CombatTracer tracer = new()
        {
            Name = result switch
            {
                ShotResult.Missed => "MissedShotTracer",
                ShotResult.Blocked => "BlockedShotTracer",
                _ => "ShotTracer",
            },
            Result = result,
            _lifetime = result == ShotResult.Hit ? 0.12f : 0.18f
        };

        Vector3 dir = delta / length;
        Vector3 up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.99f ? Vector3.Right : Vector3.Up;
        var basis = Basis.LookingAt(dir, up);
        tracer.Transform = new Transform3D(basis, (start + end) * 0.5f);

        float thickness = isMiss ? 0.06f : 0.09f;
        StandardMaterial3D material = GetMaterial(side, isMiss);
        BoxMesh unitBox = SharedUnitBox;
        MeshInstance3D mesh = new()
        {
            Name = "Beam",
            Mesh = unitBox,
            Scale = new Vector3(thickness, thickness, length),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        tracer.AddChild(mesh);

        if (isMiss)
        {
            MeshInstance3D missImpact = new()
            {
                Name = "MissImpact",
                Position = new Vector3(0f, 0f, -length * 0.5f),
                Mesh = unitBox,
                Scale = new Vector3(0.24f, 0.24f, 0.24f),
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            tracer.AddChild(missImpact);
        }
        else if (result == ShotResult.Blocked)
        {
            // A flat plate across the shot, where the shield stopped it.
            MeshInstance3D shieldFlash = new()
            {
                Name = "ShieldFlash",
                Position = new Vector3(0f, 0f, -length * 0.5f),
                Mesh = unitBox,
                Scale = new Vector3(0.6f, 0.6f, 0.06f),
                MaterialOverride = _shieldFlashMaterial ??= CreateUnlitMaterial("ShieldFlash", _shieldFlashColour),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            tracer.AddChild(shieldFlash);
        }

        container.AddChild(tracer);
        tracer.AddToGroup(_group);
        return tracer;
    }

    /// <summary>Takes away every tracer still showing (a Replay seek drops the effects of the moment it left).</summary>
    public static void ClearAll(SceneTree tree)
    {
        System.ArgumentNullException.ThrowIfNull(tree);
        foreach (Node tracer in tree.GetNodesInGroup(_group))
        {
            tracer.QueueFree();
        }
    }

    public override void _Process(double delta)
    {
        _lifetime -= (float)delta;
        if (_lifetime <= 0f)
        {
            QueueFree();
        }
    }

    private static StandardMaterial3D GetMaterial(SideId side, bool isMiss)
    {
        SideLookDefinition look = SidePaletteResource.Default.Of(side);
        Color colour = isMiss ? look.MissTracerColour : look.TracerColour;
        if (!_materials.TryGetValue((side, isMiss), out StandardMaterial3D? material))
        {
            material = CreateUnlitMaterial($"{side}{(isMiss ? "Miss" : string.Empty)}Tracer", colour);
            _materials[(side, isMiss)] = material;
        }

        // The player may have chosen other colours since.
        material.AlbedoColor = colour;
        return material;
    }

    private static StandardMaterial3D CreateUnlitMaterial(string name, Color color)
    {
        return new StandardMaterial3D
        {
            ResourceName = name,
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
    }
}

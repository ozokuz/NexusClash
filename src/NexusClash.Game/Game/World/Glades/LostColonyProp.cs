using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Glades;

/// <summary>A base of the player's own Faction as it would look after a very long time: its HQ and rubble round it. Everybody sees their own.</summary>
public sealed partial class LostColonyProp : GladeProp
{
    /// <summary>What age leaves of a colour.</summary>
    private const float ColourLeft = 0.25f;

    /// <summary>How wide it is at most, in metres, so that it fits between the Camps.</summary>
    [Export] private float _width = 3.6f;

    private bool _isBuilt;

    public override void Show(GladeView glade, MatchController match)
    {
        if (_isBuilt)
        {
            return;
        }

        _isBuilt = true;
        SideId side = match.LocalSide;
        BuildingDefinition? hq = match.Config.Buildings.Find(match.Config.FactionOf(side).Hq);
        if (hq == null || (match.Config.TierLookOf(side, 0)?.Instantiate<Node3D>() ?? LookOf(hq)) is not Node3D look)
        {
            return;
        }

        AddChild(look);
        look.Visible = true;
        look.Scale = Vector3.One * (_width / Mathf.Max(hq.FootprintCells.X, hq.FootprintCells.Y));
        look.RotationDegrees = new Vector3(0f, 0f, 3f);
        foreach (MeshInstance3D mesh in look.FindChildren("*", nameof(MeshInstance3D), owned: false).OfType<MeshInstance3D>())
        {
            Fade(mesh);
        }
    }

    /// <summary>Only what one sees of it: the rest is a building of the match.</summary>
    private static Node3D? LookOf(BuildingDefinition hq)
    {
        Node? building = hq.Scene?.Instantiate();
        Node3D? look = building?.GetNodeOrNull<Node3D>("OperationalVisuals");
        building?.RemoveChild(look);
        building?.QueueFree();
        return look;
    }

    private static void Fade(MeshInstance3D mesh)
    {
        mesh.MaterialOverride = null;
        for (int i = 0; mesh.Mesh != null && i < mesh.Mesh.GetSurfaceCount(); i++)
        {
            Color was = (mesh.Mesh.SurfaceGetMaterial(i) as BaseMaterial3D)?.AlbedoColor ?? Colors.Gray;
            float grey = was.Luminance * 0.8f;
            mesh.SetSurfaceOverrideMaterial(i, new StandardMaterial3D { AlbedoColor = new Color(grey, grey, grey).Lerp(was, ColourLeft), Roughness = 1f });
        }
    }
}

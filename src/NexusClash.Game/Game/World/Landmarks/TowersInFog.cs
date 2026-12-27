using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Landmarks;

/// <summary>
/// Shows the clock tower of every HQ of a Tier that nobody can hide (<see cref="TierRecord.IsSeenThroughFog"/>) above the Fog of war, where the viewer has nobody to see the HQ itself.
/// Only its top looks out, as it is known: whether the HQ is hurt, closed or busy doesn't show, and nothing can be aimed at it.
/// </summary>
public sealed partial class TowersInFog : Node3D
{
    /// <summary>Over the Fog of war, which is drawn with a priority of -10.</summary>
    private const int OverTheFog = 5;

    [Export] private MatchController? _matchController;
    [Export] private Shader _shader = null!;

    private readonly Dictionary<EntityId, (int Tier, Node3D Tower)> _towers = [];

    /// <summary>The HQs whose tower looks out of the Fog now.</summary>
    public IEnumerable<EntityId> Shown => _towers.Keys;

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }

        SidePaletteResource.Default.ColoursChanged += Recolour;
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }

        SidePaletteResource.Default.ColoursChanged -= Recolour;
    }

    private void Recolour()
    {
        foreach (EntityId hq in _towers.Keys.ToList())
        {
            Take(hq);
        }

        if (_matchController?.LastView is MatchView view)
        {
            Draw(view);
        }
    }

    private void Draw(MatchView view)
    {
        if (_matchController?.Definitions is not MatchDefinitions definitions || definitions.ModeOrDefault(_matchController.Config.Mode).Tiers is not TiersRecord tiers)
        {
            return;
        }

        HashSet<EntityId> seen = [];
        foreach (BuildingView hq in view.Buildings)
        {
            if (hq is not { IsRemembered: true, Tier: int tier } || tier >= tiers.Steps.Count || !tiers.Steps[tier].IsSeenThroughFog)
            {
                continue;
            }

            seen.Add(hq.Id);
            if (_towers.TryGetValue(hq.Id, out (int Tier, Node3D Tower) shown) && shown.Tier == tier)
            {
                continue;
            }

            Take(hq.Id);
            if (Make(hq, tier) is Node3D tower)
            {
                AddChild(tower);
                _towers[hq.Id] = (tier, tower);
            }
        }

        foreach (EntityId gone in _towers.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            Take(gone);
        }
    }

    private void Take(EntityId hq)
    {
        if (_towers.Remove(hq, out (int Tier, Node3D Tower) shown))
        {
            shown.Tower.QueueFree();
        }
    }

    private Node3D? Make(BuildingView hq, int tier)
    {
        if (_matchController!.Config.TierLookOf(hq.Side, tier)?.Instantiate<TierLook>() is not TierLook look)
        {
            return null;
        }

        look.Position = hq.Position.ToGodot();
        look.Rotation = new Vector3(0f, hq.Yaw, 0f);
        foreach (MeshInstance3D mesh in look.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
        {
            mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            bool isSideColour = look.SideMeshes.Contains(mesh);
            for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                Color colour = isSideColour ? SidePaletteResource.Default.Of(hq.Side).Colour : (mesh.Mesh.SurfaceGetMaterial(surface) as BaseMaterial3D)?.AlbedoColor ?? Colors.Gray;
                ShaderMaterial hazy = new() { Shader = _shader, RenderPriority = OverTheFog };
                hazy.SetShaderParameter("colour", colour);
                mesh.SetSurfaceOverrideMaterial(surface, hazy);
            }
        }

        return look;
    }
}

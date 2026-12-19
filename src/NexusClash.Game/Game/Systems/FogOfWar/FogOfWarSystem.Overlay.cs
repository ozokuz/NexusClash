using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;

namespace NexusClash.Systems.FogOfWar;

public sealed partial class FogOfWarSystem
{
    private void CreateOverlayVisual()
    {
        fogImage = Image.CreateEmpty(gridWidth, gridHeight, useMipmaps: false, Image.Format.R8);
        fogTexture = ImageTexture.CreateFromImage(fogImage);

        Shader? shader = fogOverlayShader;
        if (shader == null && ResourceLoader.Exists(DefaultShaderPath))
        {
            shader = ResourceCache.LoadOrNull<Shader>(DefaultShaderPath);
        }

        if (shader == null)
        {
            return;
        }

        fogMaterial = new ShaderMaterial
        {
            Shader = shader,
            RenderPriority = -10
        };
        fogMaterial.SetShaderParameter("fog_tex", fogTexture);
        fogMaterial.SetShaderParameter("fog_color", fogColor);
        fogMaterial.SetShaderParameter("unexplored_alpha", unexploredAlpha);
        fogMaterial.SetShaderParameter("explored_alpha", exploredAlpha);
        fogMaterial.SetShaderParameter("fog_origin", arenaOrigin);
        fogMaterial.SetShaderParameter("fog_size", arenaSize);

        fogVolumeMesh = new MeshInstance3D
        {
            Name = "FogOfWarOverlay",
            Mesh = new QuadMesh
            {
                Size = new Vector2(2f, 2f),
                FlipFaces = true
            },
            MaterialOverride = fogMaterial,
            ExtraCullMargin = 16384f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(fogVolumeMesh);
    }

    /// <summary>Defers GPU fog texture uploads until <see cref="EndTickBatch"/> so multi-tick frames upload once.</summary>
    internal void BeginTickBatch()
    {
        deferTextureUpload = true;
    }

    /// <summary>Flushes any deferred GPU fog texture upload from the completed tick batch.</summary>
    internal void EndTickBatch()
    {
        deferTextureUpload = false;
        if (textureUploadPending)
        {
            UploadFogTextureNow();
        }
    }

    private void UploadFogTexture()
    {
        if (deferTextureUpload)
        {
            textureUploadPending = true;
            return;
        }

        UploadFogTextureNow();
    }

    private void UploadFogTextureNow()
    {
        textureUploadPending = false;
        bool fullRevealActive = IsFullMapRevealEnabled || (spectatorView?.IsFullReveal ?? false);
        if (fogVolumeMesh != null && GodotObject.IsInstanceValid(fogVolumeMesh))
        {
            fogVolumeMesh.Visible = !fullRevealActive;
        }

        if (fogImage == null || fogTexture == null || playerGrid == null || textureBytes == null)
        {
            visualVersion++;
            return;
        }

        bool changed = !hasUploadedTexture;
        for (int i = 0; i < playerGrid.Length; i++)
        {
            VisibilityState renderedState = GetRenderedPlayerCell(i);
            byte value = renderedState switch
            {
                VisibilityState.Visible => (byte)255,
                VisibilityState.Explored => (byte)128,
                _ => (byte)0
            };
            if (textureBytes[i] != value)
            {
                textureBytes[i] = value;
                changed = true;
            }
        }

        if (spectatorView != null)
        {
            if (!spectatorView.IsFullReveal)
            {
                for (int i = 0; i < spectatorView.Sides.Count; i++)
                {
                    changed |= StampRevealedEnemyHolesOnTexture(spectatorView.Sides[i]);
                }
            }
        }
        else if (!IsFullMapRevealEnabled)
        {
            changed |= StampRevealedEnemyHolesOnTexture(LocalViewerSide);
        }

        if (!changed)
        {
            return;
        }

        fogImage.SetData(gridWidth, gridHeight, useMipmaps: false, Image.Format.R8, textureBytes);
        fogTexture.Update(fogImage);
        hasUploadedTexture = true;
        visualVersion++;
    }

    private bool StampRevealedEnemyHolesOnTexture(SideId localSide)
    {
        if (textureBytes == null)
        {
            return false;
        }

        bool changed = false;
        Dictionary<SideEntity, float> revealed = GetRevealedEnemiesMap(localSide);
        foreach (KeyValuePair<SideEntity, float> pair in revealed)
        {
            SideEntity entity = pair.Key;
            if (pair.Value <= 0f || entity == null || !GodotObject.IsInstanceValid(entity) || !entity.IsAlive)
            {
                continue;
            }

            changed |= StampCircleOnTextureBytes(GetWorldPosition(entity), RevealFogHoleRadius);
        }

        if (IsHostFilteredFor(localSide) && match != null)
        {
            foreach (SideId enemy in match.EnemiesOf(localSide))
            {
                IReadOnlyList<Robot> enemyRobots = match.GetRobots(enemy);
                for (int i = 0; i < enemyRobots.Count; i++)
                {
                    Robot r = enemyRobots[i];
                    if (r != null && GodotObject.IsInstanceValid(r) && r.IsAlive && r.Visible && r.IsNetworkProxy)
                    {
                        changed |= StampCircleOnTextureBytes(GetWorldPosition(r), RevealFogHoleRadius);
                    }
                }

                IReadOnlyList<Building> enemyBuildings = match.GetBuildings(enemy);
                for (int i = 0; i < enemyBuildings.Count; i++)
                {
                    Building b = enemyBuildings[i];
                    if (b != null && GodotObject.IsInstanceValid(b) && b.IsAlive && b.Visible && b.IsNetworkProxy)
                    {
                        changed |= StampCircleOnTextureBytes(GetWorldPosition(b), RevealFogHoleRadius);
                    }
                }
            }
        }

        return changed;
    }

    private bool StampCircleOnTextureBytes(Vector3 worldCenter, float radius)
    {
        if (textureBytes == null || radius <= 0f)
        {
            return false;
        }

        bool changed = false;
        float radiusSqr = radius * radius;
        int minX = Mathf.Max(0, Mathf.FloorToInt((worldCenter.X - radius - arenaOrigin.X) / cellSize));
        int maxX = Mathf.Min(gridWidth - 1, Mathf.CeilToInt((worldCenter.X + radius - arenaOrigin.X) / cellSize));
        int minZ = Mathf.Max(0, Mathf.FloorToInt((worldCenter.Z - radius - arenaOrigin.Y) / cellSize));
        int maxZ = Mathf.Min(gridHeight - 1, Mathf.CeilToInt((worldCenter.Z + radius - arenaOrigin.Y) / cellSize));

        for (int z = minZ; z <= maxZ; z++)
        {
            float cellWorldZ = arenaOrigin.Y + (z + 0.5f) * cellSize;
            float dz = cellWorldZ - worldCenter.Z;
            float dzSqr = dz * dz;
            int rowOffset = z * gridWidth;

            for (int x = minX; x <= maxX; x++)
            {
                float cellWorldX = arenaOrigin.X + (x + 0.5f) * cellSize;
                float dx = cellWorldX - worldCenter.X;
                if (dx * dx + dzSqr <= radiusSqr)
                {
                    int idx = rowOffset + x;
                    if (textureBytes[idx] != 255)
                    {
                        textureBytes[idx] = 255;
                        changed = true;
                    }
                }
            }
        }

        return changed;
    }

    private void CleanupRenderingResources(bool deferred = false)
    {
        if (fogVolumeMesh != null && GodotObject.IsInstanceValid(fogVolumeMesh))
        {
            if (deferred)
            {
                if (!fogVolumeMesh.IsQueuedForDeletion())
                {
                    fogVolumeMesh.QueueFree();
                }
            }
            else
            {
                fogVolumeMesh.GetParent()?.RemoveChild(fogVolumeMesh);
                fogVolumeMesh.Free();
            }
        }
        fogVolumeMesh = null;
        fogMaterial = null;
        fogTexture = null;
        fogImage = null;
    }
}

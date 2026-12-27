using System;
using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Systems.FogOfWar;

public sealed partial class FogOfWarSystem
{
    /// <summary>How far the Fog reaches over the highest ground of a Map: over the tallest tree or building on it.</summary>
    private const float OverHighestGround = 8f;

    /// <summary>No Fog ends lower, as the land beyond a flat Map rises that far.</summary>
    private const float LeastTop = 10f;

    /// <summary>How high the Fog covers what stands on a Map, in metres. Above it hangs what everybody sees, such as a Trader's skyship on its way down.</summary>
    public static float TopOver(MapTerrain terrain)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        return Mathf.Max(LeastTop, (terrain.MaxLevel * MapTerrain.LevelHeight) + OverHighestGround);
    }

    private void CreateOverlayVisual()
    {
        _fogImage = Image.CreateEmpty(_gridWidth, _gridHeight, useMipmaps: false, Image.Format.R8);
        _fogTexture = ImageTexture.CreateFromImage(_fogImage);

        Shader? shader = _fogOverlayShader;
        if (shader == null && ResourceLoader.Exists(DefaultShaderPath))
        {
            shader = ResourceCache.LoadOrNull<Shader>(DefaultShaderPath);
        }

        if (shader == null)
        {
            return;
        }

        _fogMaterial = new ShaderMaterial
        {
            Shader = shader,
            RenderPriority = -10
        };
        _fogMaterial.SetShaderParameter("fog_tex", _fogTexture);
        _fogMaterial.SetShaderParameter("fog_color", _fogColor);
        _fogMaterial.SetShaderParameter("unexplored_alpha", _unexploredAlpha);
        _fogMaterial.SetShaderParameter("explored_alpha", _exploredAlpha);
        _fogMaterial.SetShaderParameter("fog_origin", _arenaOrigin);
        _fogMaterial.SetShaderParameter("fog_size", _arenaSize);
        _fogMaterial.SetShaderParameter("fog_top", _match?.Map is { } map ? TopOver(map.Terrain) : LeastTop);

        _fogVolumeMesh = new MeshInstance3D
        {
            Name = "FogOfWarOverlay",
            Mesh = new QuadMesh
            {
                Size = new Vector2(2f, 2f),
                FlipFaces = true
            },
            MaterialOverride = _fogMaterial,
            ExtraCullMargin = 16384f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_fogVolumeMesh);
    }

    private void UploadFogTexture()
    {
        bool fullRevealActive = IsFullMapRevealEnabled || (_spectatorView?.IsFullReveal ?? false);
        if (_fogVolumeMesh != null && GodotObject.IsInstanceValid(_fogVolumeMesh))
        {
            _fogVolumeMesh.Visible = !fullRevealActive;
        }

        if (_fogImage == null || _fogTexture == null || _playerGrid == null || _textureBytes == null)
        {
            _visualVersion++;
            return;
        }

        bool changed = !_hasUploadedTexture;
        for (int i = 0; i < _playerGrid.Length; i++)
        {
            VisibilityState renderedState = GetRenderedPlayerCell(i);
            byte value = renderedState switch
            {
                VisibilityState.Visible => (byte)255,
                VisibilityState.Explored => (byte)128,
                _ => (byte)0
            };
            if (_textureBytes[i] != value)
            {
                _textureBytes[i] = value;
                changed = true;
            }
        }

        if (_spectatorView != null)
        {
            if (!_spectatorView.IsFullReveal)
            {
                for (int i = 0; i < _spectatorView.Sides.Count; i++)
                {
                    changed |= StampRevealedEnemyHolesOnTexture(_spectatorView.Sides[i]);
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

        _fogImage.SetData(_gridWidth, _gridHeight, useMipmaps: false, Image.Format.R8, _textureBytes);
        _fogTexture.Update(_fogImage);
        _hasUploadedTexture = true;
        _visualVersion++;
    }

    /// <summary>
    /// Opens a hole in the fog around every enemy the last view shows standing outside the Team's
    /// sight (a timed reveal: a shot from below the cliff gives the shooter away).
    /// </summary>
    private bool StampRevealedEnemyHolesOnTexture(SideId localSide)
    {
        if (_textureBytes == null || _match == null)
        {
            return false;
        }

        if (!TryGetTeamView(localSide, out MatchView? view))
        {
            return StampMatchRevealHoles(localSide);
        }

        bool changed = false;
        foreach (UnitView unit in view.Units)
        {
            changed |= StampHoleIfRevealed(localSide, unit.Side, unit.Position.ToGodot());
        }

        foreach (BuildingView building in view.Buildings)
        {
            if (!building.IsRemembered)
            {
                changed |= StampHoleIfRevealed(localSide, building.Side, building.Position.ToGodot());
            }
        }

        return changed;
    }

    /// <summary>A Spectator's view of <paramref name="side"/>'s Team: holes around its timed reveals in the match.</summary>
    private bool StampMatchRevealHoles(SideId side)
    {
        bool changed = false;
        if (MatchFog is Simulation.Fog.FogOfWar fog && _match != null && IsPlaying(side))
        {
            foreach (KeyValuePair<EntityId, float> pair in fog.TeamOf(side).Reveals)
            {
                if (pair.Value > 0f && _match.TryGetEntity(pair.Key, out SideEntity? entity) && GodotObject.IsInstanceValid(entity) && entity.IsAlive)
                {
                    changed |= StampCircleOnTextureBytes(GetWorldPosition(entity), RevealFogHoleRadius);
                }
            }
        }

        return changed;
    }

    private bool StampHoleIfRevealed(SideId localSide, SideId side, Vector3 position)
    {
        if (MatchController.AreAllied(_match, side, localSide) || GetPlayerVisibilityAt(position) == VisibilityState.Visible)
        {
            return false;
        }

        return StampCircleOnTextureBytes(position, RevealFogHoleRadius);
    }

    private bool StampCircleOnTextureBytes(Vector3 worldCenter, float radius)
    {
        if (_textureBytes == null || radius <= 0f)
        {
            return false;
        }

        bool changed = false;
        float radiusSqr = radius * radius;
        int minX = Mathf.Max(0, Mathf.FloorToInt((worldCenter.X - radius - _arenaOrigin.X) / _cellSize));
        int maxX = Mathf.Min(_gridWidth - 1, Mathf.CeilToInt((worldCenter.X + radius - _arenaOrigin.X) / _cellSize));
        int minZ = Mathf.Max(0, Mathf.FloorToInt((worldCenter.Z - radius - _arenaOrigin.Y) / _cellSize));
        int maxZ = Mathf.Min(_gridHeight - 1, Mathf.CeilToInt((worldCenter.Z + radius - _arenaOrigin.Y) / _cellSize));

        for (int z = minZ; z <= maxZ; z++)
        {
            float cellWorldZ = _arenaOrigin.Y + (z + 0.5f) * _cellSize;
            float dz = cellWorldZ - worldCenter.Z;
            float dzSqr = dz * dz;
            int rowOffset = z * _gridWidth;

            for (int x = minX; x <= maxX; x++)
            {
                float cellWorldX = _arenaOrigin.X + (x + 0.5f) * _cellSize;
                float dx = cellWorldX - worldCenter.X;
                if (dx * dx + dzSqr <= radiusSqr)
                {
                    int idx = rowOffset + x;
                    if (_textureBytes[idx] != 255)
                    {
                        _textureBytes[idx] = 255;
                        changed = true;
                    }
                }
            }
        }

        return changed;
    }

    private void CleanupRenderingResources(bool deferred = false)
    {
        if (_fogVolumeMesh != null && GodotObject.IsInstanceValid(_fogVolumeMesh))
        {
            if (deferred)
            {
                if (!_fogVolumeMesh.IsQueuedForDeletion())
                {
                    _fogVolumeMesh.QueueFree();
                }
            }
            else
            {
                _fogVolumeMesh.GetParent()?.RemoveChild(_fogVolumeMesh);
                _fogVolumeMesh.Free();
            }
        }
        _fogVolumeMesh = null;
        _fogMaterial = null;
        _fogTexture = null;
        _fogImage = null;
    }
}

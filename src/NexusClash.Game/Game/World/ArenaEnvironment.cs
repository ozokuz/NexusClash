using System;
using Godot;
using NexusClash.App;
using NexusClash.World.Environments;

namespace NexusClash.World;

/// <summary>Environment, directional lighting, and vignette overlay nodes built for an arena or title diorama.</summary>
public sealed class ArenaEnvironmentResult
{
    public required WorldEnvironment WorldEnvironment { get; init; }
    public required DirectionalLight3D DirectionalLight { get; init; }
    public required CanvasLayer VignetteLayer { get; init; }
    public required ColorRect VignetteRect { get; init; }
    public required ShaderMaterial VignetteMaterial { get; init; }
}

/// <summary>
/// Builds the lighting and post-processing rig of an arena or the title diorama in the look of an Environment:
/// its atmosphere, one shadow-casting sun with 4-cascade soft shadows, and a full-screen vignette on
/// CanvasLayer 0 (above the 3D world, below the HUD).
/// </summary>
public static class ArenaEnvironmentBuilder
{
    public const string VignetteShaderPath = "res://Game/World/vignette_overlay.gdshader";
    public const int VignetteCanvasLayer = 0;

    // Unity PC_RPAsset shadow config
    public const float ShadowMaxDistance = 160f;
    public const float ShadowSplit1 = 0.123f;
    public const float ShadowSplit2 = 0.293f;
    public const float ShadowSplit3 = 0.536f;

    // Unity SampleSceneProfile Vignette config
    public const float VignetteIntensity = 0.25f;
    public const float VignetteSmoothness = 0.40f;

    public static ArenaEnvironmentResult Build(Node parent, EnvironmentLook look)
    {
        ArgumentNullException.ThrowIfNull(look);
        // A copy, as the graphics quality changes it (ApplyQuality).
        var env = (Godot.Environment)(look.Atmosphere ?? throw new ArgumentException("The look has no Atmosphere.", nameof(look))).Duplicate();
        WorldEnvironment worldEnv = new()
        {
            Name = "WorldEnvironment",
            Environment = env
        };
        parent.AddChild(worldEnv);

        DirectionalLight3D sun = CreateDirectionalLight(look);
        parent.AddChild(sun);

        EnvironmentQualityBinder qualityBinder = new() { Name = "EnvironmentQualityBinder" };
        qualityBinder.Bind(worldEnv, sun);
        worldEnv.AddChild(qualityBinder);

        CanvasLayer vignetteLayer = new()
        {
            Name = "VignetteLayer",
            Layer = VignetteCanvasLayer
        };
        parent.AddChild(vignetteLayer);

        ShaderMaterial vignetteMat = CreateVignetteMaterial();
        ColorRect vignetteRect = new()
        {
            Name = "VignetteOverlay",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Color = Colors.White,
            Material = vignetteMat
        };
        vignetteRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        vignetteLayer.AddChild(vignetteRect);

        return new ArenaEnvironmentResult
        {
            WorldEnvironment = worldEnv,
            DirectionalLight = sun,
            VignetteLayer = vignetteLayer,
            VignetteRect = vignetteRect,
            VignetteMaterial = vignetteMat
        };
    }

    /// <summary>
    /// Configures SSAO, Glow, and DirectionalLight3D shadow quality/distance
    /// according to the active QualityPreset.
    /// </summary>
    public static void ApplyQuality(WorldEnvironment? worldEnv, DirectionalLight3D? light, QualityPreset preset)
    {
        Godot.Environment? env = worldEnv != null && GodotObject.IsInstanceValid(worldEnv)
            ? worldEnv.Environment
            : null;
        light = light != null && GodotObject.IsInstanceValid(light) ? light : null;

        switch (preset)
        {
            case QualityPreset.Low:
                if (env != null)
                {
                    env.SsaoEnabled = false;
                    env.GlowEnabled = false;
                }
                if (light != null)
                {
                    light.ShadowEnabled = true;
                    light.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal;
                    light.DirectionalShadowMaxDistance = 96f;
                    light.DirectionalShadowBlendSplits = false;
                    light.ShadowBlur = 0.5f;
                }
                break;

            case QualityPreset.High:
                if (env != null)
                {
                    env.SsaoEnabled = true;
                    env.SsaoRadius = 0.75f;
                    env.SsaoIntensity = 1.5f;
                    env.GlowEnabled = true;
                    env.GlowIntensity = 0.65f;
                }
                if (light != null)
                {
                    light.ShadowEnabled = true;
                    light.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits;
                    light.DirectionalShadowMaxDistance = 220f;
                    light.DirectionalShadowBlendSplits = true;
                    light.ShadowBlur = 2.0f;
                }
                break;

            case QualityPreset.Medium:
            default:
                if (env != null)
                {
                    env.SsaoEnabled = true;
                    env.SsaoRadius = 0.5f;
                    env.SsaoIntensity = 1.2f;
                    env.GlowEnabled = true;
                    env.GlowIntensity = 0.5f;
                }
                if (light != null)
                {
                    light.ShadowEnabled = true;
                    light.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits;
                    light.DirectionalShadowMaxDistance = ShadowMaxDistance;
                    light.DirectionalShadowBlendSplits = true;
                    light.ShadowBlur = 1.5f;
                }
                break;
        }
    }

    public static DirectionalLight3D CreateDirectionalLight(EnvironmentLook look)
    {
        return new DirectionalLight3D
        {
            Name = "DirectionalLight",
            LightColor = look.SunColor,
            LightEnergy = look.SunEnergy,
            RotationDegrees = look.SunRotationDegrees,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = ShadowMaxDistance,
            DirectionalShadowSplit1 = ShadowSplit1,
            DirectionalShadowSplit2 = ShadowSplit2,
            DirectionalShadowSplit3 = ShadowSplit3,
            DirectionalShadowBlendSplits = true,
            ShadowBias = 0.05f,
            ShadowNormalBias = 1.0f,
            ShadowBlur = 1.5f
        };
    }

    public static ShaderMaterial CreateVignetteMaterial()
    {
        Shader shader = ResourceCache.Load<Shader>(VignetteShaderPath);
        ShaderMaterial mat = new()
        {
            Shader = shader
        };
        mat.SetShaderParameter("vignette_color", new Color(0f, 0f, 0f, 1f));
        mat.SetShaderParameter("center", new Vector2(0.5f, 0.5f));
        mat.SetShaderParameter("intensity", VignetteIntensity);
        mat.SetShaderParameter("smoothness", VignetteSmoothness);
        return mat;
    }
}

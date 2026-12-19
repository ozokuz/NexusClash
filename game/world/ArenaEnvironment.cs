using Godot;
using NexusClash.App;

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
/// Builds the shared lighting, environment, and post-processing rig matched to
/// Unity's NavScene + SampleSceneProfile 1.asset + PC_RPAsset / PC_Renderer:
/// - WorldEnvironment with ProceduralSkyMaterial ambient (Unity default skybox),
///   SSAO, Glow (Bloom), and Filmic tonemapping (matching URP Neutral).
/// - One DirectionalLight3D with 4-cascade soft shadows over 160 m and matching direction.
/// - Full-screen Vignette post overlay on CanvasLayer 0 (above 3D world, below HUD).
/// </summary>
/// <summary>Creates the shared sky environment, shadow-casting directional light, and vignette post-process overlay.</summary>
public static class ArenaEnvironmentBuilder
{
    public const string VignetteShaderPath = "res://game/world/vignette_overlay.gdshader";
    public const int VignetteCanvasLayer = 0;

    // Matches Unity NavScene's 50° elevation and 10 o'clock screen-space shadow direction
    // (accounting for Godot's right-handed -Z light forward vs Unity's left-handed +Z).
    public static readonly Vector3 SunRotationDegrees = new(-50f, -60f, 0f);
    public static readonly Color SunColor = new(1.0f, 0.965f, 0.915f, 1.0f); // ~5000K warm-neutral sunlight
    public const float SunEnergy = 1.45f;

    // Unity PC_RPAsset shadow config
    public const float ShadowMaxDistance = 160f;
    public const float ShadowSplit1 = 0.123f;
    public const float ShadowSplit2 = 0.293f;
    public const float ShadowSplit3 = 0.536f;

    // Unity SampleSceneProfile Vignette config
    public const float VignetteIntensity = 0.25f;
    public const float VignetteSmoothness = 0.40f;

    public static ArenaEnvironmentResult Build(Node parent)
    {
        Godot.Environment env = CreateEnvironment();
        WorldEnvironment worldEnv = new()
        {
            Name = "WorldEnvironment",
            Environment = env
        };
        parent.AddChild(worldEnv);

        DirectionalLight3D sun = CreateDirectionalLight();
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

    public static Godot.Environment CreateEnvironment()
    {
        ProceduralSkyMaterial skyMat = new()
        {
            // Matched to Unity's default Procedural Skybox hemisphere ambient
            SkyTopColor = new Color(0.385f, 0.454f, 0.550f, 1.0f),
            SkyHorizonColor = new Color(0.646f, 0.656f, 0.670f, 1.0f),
            GroundBottomColor = new Color(0.200f, 0.169f, 0.133f, 1.0f),
            GroundHorizonColor = new Color(0.646f, 0.656f, 0.670f, 1.0f),
            SkyEnergyMultiplier = 1.0f
        };

        Sky sky = new() { SkyMaterial = skyMat };

        return new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = ArenaBuilder.BackgroundColor,
            Sky = sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 1.0f,
            AmbientLightEnergy = 0.85f,

            // Tonemapping matched to Unity URP Neutral (mode = 1)
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.0f,
            TonemapWhite = 1.0f,

            // SSAO matched to Unity PC_Renderer ScreenSpaceAmbientOcclusion
            SsaoEnabled = true,
            SsaoRadius = 0.5f,
            SsaoIntensity = 1.2f,
            SsaoPower = 1.5f,
            SsaoLightAffect = 0.25f,

            // Glow standing in for Unity URP Bloom (threshold 1.0, intensity 1.0)
            GlowEnabled = true,
            GlowHdrThreshold = 1.0f,
            GlowIntensity = 0.5f,
            GlowStrength = 0.8f,
            GlowBloom = 0.12f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive
        };
    }

    public static DirectionalLight3D CreateDirectionalLight()
    {
        return new DirectionalLight3D
        {
            Name = "DirectionalLight",
            LightColor = SunColor,
            LightEnergy = SunEnergy,
            RotationDegrees = SunRotationDegrees,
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

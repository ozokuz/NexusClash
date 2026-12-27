using System.IO;
using System.Threading.Tasks;
using System;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World;

[TestSuite]
public sealed class EnvironmentGraphicsTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task ArenaEnvironment_HasSsaoGlowTonemappingSoftShadowsAndVignette()
    {
        Node3D host = new() { Name = "EnvTestHost" };
        ISceneRunner runner = ISceneRunner.Load(host);

        ArenaBuildResult arena = ArenaBuilder.BuildArena(host, initializeMatch: false);
        try
        {
            await runner.SimulateFrames(2);

            ArenaEnvironmentResult envResult = arena.Environment;
            AssertThat(envResult).IsNotNull();
            AssertThat(envResult.WorldEnvironment).IsNotNull();
            AssertThat(envResult.WorldEnvironment.Environment).IsNotNull();

            Godot.Environment env = envResult.WorldEnvironment.Environment;
            AssertThat(env.BackgroundMode).IsEqual(Godot.Environment.BGMode.Color);
            AssertThat(env.BackgroundColor).IsEqual(arena.Config.PlayedEnvironment.Look!.Atmosphere!.BackgroundColor);
            AssertThat(env.AmbientLightSource).IsEqual(Godot.Environment.AmbientSource.Sky);
            AssertThat(env.Sky).IsNotNull();
            AssertThat(env.Sky.SkyMaterial).IsInstanceOf<ProceduralSkyMaterial>();

            AssertThat(env.SsaoEnabled).IsTrue();
            AssertThat(env.GlowEnabled).IsTrue();
            AssertThat(env.GlowHdrThreshold).IsEqualApprox(1.0f, 0.01f);
            AssertThat(env.TonemapMode).IsEqual(Godot.Environment.ToneMapper.Filmic);

            DirectionalLight3D sun = envResult.DirectionalLight;
            AssertThat(sun).IsNotNull();
            AssertThat(sun.ShadowEnabled).IsTrue();
            AssertThat(sun.DirectionalShadowMode).IsEqual(DirectionalLight3D.ShadowMode.Parallel4Splits);
            AssertThat(sun.DirectionalShadowMaxDistance).IsEqualApprox(160f, 0.1f);
            AssertThat(sun.DirectionalShadowBlendSplits).IsTrue();
            AssertThat(sun.ShadowBlur).IsGreater(0.5f);

            // Light direction should match 50° elevation and 10 o'clock screen-space shadow azimuth (+0.557, -0.766, -0.321)
            Vector3 lightDir = (-sun.GlobalBasis.Z).Normalized();
            AssertThat(lightDir.X).IsEqualApprox(0.557f, 0.02f);
            AssertThat(lightDir.Y).IsEqualApprox(-0.766f, 0.02f);
            AssertThat(lightDir.Z).IsEqualApprox(-0.321f, 0.02f);

            AssertThat(envResult.VignetteLayer).IsNotNull();
            AssertThat(envResult.VignetteLayer.Layer).IsEqual(ArenaEnvironmentBuilder.VignetteCanvasLayer);
            AssertThat(envResult.VignetteRect).IsNotNull();
            AssertThat(envResult.VignetteRect.MouseFilter).IsEqual(Control.MouseFilterEnum.Ignore);
            AssertThat(envResult.VignetteMaterial).IsNotNull();
            AssertThat(envResult.VignetteMaterial.Shader).IsNotNull();
            AssertThat(envResult.VignetteMaterial.Shader.ResourcePath).IsEqual(ArenaEnvironmentBuilder.VignetteShaderPath);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
            await runner.SimulateFrames(1);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TitleScene_UsesSharedEnvironmentAndVignette()
    {
        TitleSceneRoot titleRoot = UiTestHelper.CreateTitleScene(out Node3D host);
        try
        {
            AssertThat(titleRoot.Environment).IsNotNull();
            AssertThat(titleRoot.Environment!.WorldEnvironment.Environment.SsaoEnabled).IsTrue();
            AssertThat(titleRoot.Environment.WorldEnvironment.Environment.GlowEnabled).IsTrue();
            AssertThat(titleRoot.Environment.DirectionalLight.ShadowEnabled).IsTrue();
            AssertThat(titleRoot.Environment.VignetteMaterial.Shader).IsNotNull();
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task QualityPresets_LiveUpdateEnvironmentAndShadowSettings()
    {
        GameSettings settings = GameSettings.From(null)!;
        string previousPath = settings.SettingsPath;
        string tempPath = Path.Combine(Path.GetTempPath(), $"nexusclash_quality_test_{Guid.NewGuid():N}.cfg");

        Node3D host = new() { Name = "QualityTestHost" };
        ISceneRunner runner = ISceneRunner.Load(host);
        ArenaBuildResult? arena = null;

        try
        {
            settings.UseSettingsPath(tempPath);
            settings.Reload();
            settings.Quality.Value = QualityPreset.Medium;

            arena = ArenaBuilder.BuildArena(host, initializeMatch: false);
            await runner.SimulateFrames(1);

            Godot.Environment env = arena.Environment.WorldEnvironment.Environment;
            DirectionalLight3D sun = arena.Environment.DirectionalLight;

            // Medium baseline
            AssertThat(env.SsaoEnabled).IsTrue();
            AssertThat(env.GlowEnabled).IsTrue();
            AssertThat(sun.DirectionalShadowMode).IsEqual(DirectionalLight3D.ShadowMode.Parallel4Splits);
            AssertThat(sun.DirectionalShadowMaxDistance).IsEqualApprox(ArenaEnvironmentBuilder.ShadowMaxDistance, 0.1f);
            AssertThat(sun.DirectionalShadowBlendSplits).IsTrue();
            float mediumBlur = sun.ShadowBlur;

            // Low disables SSAO & Glow and reduces shadow quality/distance
            settings.Quality.Value = QualityPreset.Low;
            AssertThat(env.SsaoEnabled).IsFalse();
            AssertThat(env.GlowEnabled).IsFalse();
            AssertThat(sun.DirectionalShadowMode).IsEqual(DirectionalLight3D.ShadowMode.Orthogonal);
            AssertThat(sun.DirectionalShadowMaxDistance).IsLess(ArenaEnvironmentBuilder.ShadowMaxDistance);
            AssertThat(sun.DirectionalShadowBlendSplits).IsFalse();
            AssertThat(sun.ShadowBlur).IsLess(mediumBlur);

            // High enables SSAO & Glow with higher shadow distance and blur
            settings.Quality.Value = QualityPreset.High;
            AssertThat(env.SsaoEnabled).IsTrue();
            AssertThat(env.GlowEnabled).IsTrue();
            AssertThat(sun.DirectionalShadowMode).IsEqual(DirectionalLight3D.ShadowMode.Parallel4Splits);
            AssertThat(sun.DirectionalShadowMaxDistance).IsGreater(ArenaEnvironmentBuilder.ShadowMaxDistance);
            AssertThat(sun.DirectionalShadowBlendSplits).IsTrue();
            AssertThat(sun.ShadowBlur).IsGreater(mediumBlur);

            // An own choice of shadows comes before that of the quality
            settings.Shadows.Value = ShadowQuality.Off;
            AssertThat(sun.ShadowEnabled).IsFalse();
            AssertThat(env.SsaoEnabled).IsTrue();
            settings.Shadows.Reset();

            // Returning to Medium restores defaults
            settings.Quality.Value = QualityPreset.Medium;
            AssertThat(env.SsaoEnabled).IsTrue();
            AssertThat(env.GlowEnabled).IsTrue();
            AssertThat(sun.ShadowEnabled).IsTrue();
            AssertThat(sun.DirectionalShadowMaxDistance).IsEqualApprox(ArenaEnvironmentBuilder.ShadowMaxDistance, 0.1f);
        }
        finally
        {
            if (arena != null)
            {
                NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
                await runner.SimulateFrames(1);
            }

            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            settings.UseSettingsPath(previousPath);
            settings.Reload();
        }
    }
}

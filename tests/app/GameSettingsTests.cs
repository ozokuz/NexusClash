using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.World.MapGeneration;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.App;

/// <summary>Tests for app-lifetime GameSettings persistence and NexusClashAudio autoload isolation.</summary>
[TestSuite]
public sealed class GameSettingsTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void GameSettingsPersistsAndReloadsFromConfigFile()
    {
        GameSettings? settings = GameSettings.From(null);
        AssertThat(settings).IsNotNull();
        AssertThat(settings!.IsInsideTree()).IsTrue();
        AssertThat(settings.Name.ToString()).IsEqual(GameSettings.AutoloadName);

        string testPath = "user://test_settings_47.cfg";
        string previousPath = settings.SettingsPath;
        try
        {
            settings.SetSettingsPathForTesting(testPath);
            if (FileAccess.FileExists(testPath))
            {
                DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(testPath));
            }

            settings.Reload();
            AssertThat(settings.MasterVolume).IsEqualApprox(GameSettings.DefaultMasterVolume, 0.001f);
            AssertThat(settings.UiScale).IsEqualApprox(GameSettings.DefaultUiScale, 0.001f);
            AssertThat(settings.Quality).IsEqual(GameSettings.DefaultQuality);
            AssertThat(settings.Fullscreen).IsEqual(GameSettings.DefaultFullscreen);

            settings.SetMasterVolume(0.35f);
            settings.SetUiScale(1.25f);
            settings.SetQuality(QualityPreset.Low);
            settings.SetFullscreen(false);

            settings.Reload();
            AssertThat(settings.MasterVolume).IsEqualApprox(0.35f, 0.001f);
            AssertThat(settings.UiScale).IsEqualApprox(1.25f, 0.001f);
            AssertThat(settings.Quality).IsEqual(QualityPreset.Low);
            AssertThat(settings.Fullscreen).IsFalse();
            AssertThat(GameSettings.VolumePercent(0.35f)).IsEqual(35);
            AssertThat(GameSettings.UiScalePercent(1.25f)).IsEqual(125);

            // Clamping bounds
            settings.SetUiScale(3.0f);
            AssertThat(settings.UiScale).IsEqualApprox(GameSettings.MaxUiScale, 0.001f);
            settings.SetUiScale(0.1f);
            AssertThat(settings.UiScale).IsEqualApprox(GameSettings.MinUiScale, 0.001f);
        }
        finally
        {
            if (FileAccess.FileExists(testPath))
            {
                DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(testPath));
            }
            settings.SetSettingsPathForTesting(previousPath);
            settings.Reload();
            settings.ApplyAll();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GameSettingsStandInIsIsolatedFromAutoload()
    {
        GameSettings? autoload = GameSettings.From(null);
        AssertThat(autoload).IsNotNull();

        string standInPath = "user://test_settings_standin_70.cfg";
        float autoloadVolumeBefore = autoload!.MasterVolume;
        QualityPreset autoloadQualityBefore = autoload.Quality;
        GameSettings standIn = new() { Name = "TestSettingsStandIn" };
        try
        {
            standIn.SetSettingsPathForTesting(standInPath);
            if (FileAccess.FileExists(standInPath))
            {
                DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(standInPath));
            }

            standIn.Reload();
            standIn.SetMasterVolume(0.15f);
            standIn.SetQuality(QualityPreset.High);

            AssertThat(standIn.MasterVolume).IsEqualApprox(0.15f, 0.001f);
            AssertThat(standIn.Quality).IsEqual(QualityPreset.High);
            AssertThat(autoload.MasterVolume).IsEqualApprox(autoloadVolumeBefore, 0.001f);
            AssertThat(autoload.Quality).IsEqual(autoloadQualityBefore);
        }
        finally
        {
            standIn.Free();
            if (FileAccess.FileExists(standInPath))
            {
                DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(standInPath));
            }
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void NexusClashAudioAutoloadCoexistsWithIsolatedStandIn()
    {
        NexusClashAudio? autoload = NexusClashAudio.From(null);
        AssertThat(autoload).IsNotNull();
        AssertThat(autoload!.IsInsideTree()).IsTrue();
        AssertThat(autoload.Name.ToString()).IsEqual(NexusClashAudio.AutoloadName);

        autoload.ResetPlayCounts();
        SceneTree tree = (SceneTree)Engine.GetMainLoop();
        Node3D host = new() { Name = "AudioStandInHost" };
        tree.Root.AddChild(host);
        NexusClashAudio standIn = new() { Name = "StandInAudio" };
        try
        {
            host.AddChild(standIn);
            AssertThat(GodotObject.IsInstanceValid(standIn)).IsTrue();
            AssertThat(standIn.IsQueuedForDeletion()).IsFalse();

            standIn.Play(AudioCue.UiClick);
            AssertThat(standIn.GetPlayCount(AudioCue.UiClick)).IsEqual(1);
            AssertThat(autoload.GetPlayCount(AudioCue.UiClick)).IsEqual(0);
            AssertThat(NexusClashAudio.From(host)).IsSame(autoload);
        }
        finally
        {
            autoload.ResetPlayCounts();
            host.GetParent()?.RemoveChild(host);
            host.Free();
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void MatchSettingsSurviveReloadAndFallBackToDefaultsWhenMissingOrCorrupt()
    {
        string path = "user://test_settings_match_92.cfg";
        GameSettings standIn = new() { Name = "MatchSettingsStandIn" };
        try
        {
            standIn.SetSettingsPathForTesting(path);
            DeleteIfExists(path);

            standIn.Reload();
            AssertThat(standIn.MatchSettings).IsEqual(MatchSettings.Default);

            MatchSettings chosen = new(
                StartingResourcesLevel.Plentiful,
                DepositYieldLevel.Poor)
            {
                HiddenMap = true,
                Map = TestMapSettings.Standard(MapShape.Round, 112, 112)
                with
                {
                    ObstacleDensity = 40,
                    ObstacleBias = 75,
                    WoodClusters = 14,
                    OreClusters = 10,
                    CrystalClusters = 4,
                    StarterClustersPerSide = 1,
                    ClusterSpread = 0.75f,
                    CrystalPrefersHighGround = true,
                    ElevationLevels = 2,
                    ElevationCoverage = 35
                }
            };
            standIn.SetMatchSettings(chosen);
            standIn.SetMasterVolume(0.4f);

            GameSettings restarted = new() { Name = "MatchSettingsRestarted" };
            try
            {
                restarted.SetSettingsPathForTesting(path);
                AssertThat(restarted.MatchSettings).IsEqual(chosen);

                // Every setting is remembered except the Map seed, which Match setup draws afresh.
                standIn.SetMatchSettings(chosen with { MapSeed = 777 });
                restarted.Reload();
                AssertThat(restarted.MatchSettings).IsEqual(chosen);
                AssertThat(restarted.MasterVolume).IsEqualApprox(0.4f, 0.001f);
            }
            finally
            {
                restarted.Free();
            }

            using (FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
            {
                file.StoreString("[match_settings\nnot a config file ===");
            }
            standIn.Reload();
            AssertThat(standIn.MatchSettings).IsEqual(MatchSettings.Default);

            using (FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
            {
                file.StoreString("[match_settings]\nstarting_resources=99\ndeposit_yield=\"rich\"\nmap_shape=99\n");
            }
            standIn.Reload();
            AssertThat(standIn.MatchSettings).IsEqual(MatchSettings.Default);
        }
        finally
        {
            standIn.Free();
            DeleteIfExists(path);
        }
    }

    private static void DeleteIfExists(string path)
    {
        if (FileAccess.FileExists(path))
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        }
    }
}

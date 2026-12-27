using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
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
        var settings = GameSettings.From(null);
        AssertThat(settings).IsNotNull();
        AssertThat(settings!.IsInsideTree()).IsTrue();
        AssertThat(settings.Name.ToString()).IsEqual(GameSettings.AutoloadName);

        string testPath = "user://test_settings_47.cfg";
        string previousPath = settings.SettingsPath;
        try
        {
            settings.UseSettingsPath(testPath);
            if (FileAccess.FileExists(testPath))
            {
                DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(testPath));
            }

            settings.Reload();
            AssertThat(settings.MasterVolume.IsDefault && settings.UiScale.IsDefault && settings.Quality.IsDefault).IsTrue();

            settings.MasterVolume.Value = 0.35f;
            settings.UiScale.Value = 1.25f;
            settings.Quality.Value = QualityPreset.Low;
            settings.AddUsedCentres([new("orchard"), new("weaver")]);
            settings.AddUsedCentres([new("orchard")]);

            settings.Reload();
            AssertThat(string.Join(" ", settings.UsedCentres.Select(centre => centre.Value))).IsEqual("weaver orchard");
            AssertThat(settings.MasterVolume.Value).IsEqualApprox(0.35f, 0.001f);
            AssertThat(settings.UiScale.Percent).IsEqual(125);
            AssertThat(settings.Quality.Value).IsEqual(QualityPreset.Low);

            // Clamping bounds
            settings.UiScale.Value = 3.0f;
            AssertThat(settings.UiScale.Value).IsEqualApprox(settings.UiScale.Max, 0.001f);
            settings.UiScale.Value = 0.1f;
            AssertThat(settings.UiScale.Value).IsEqualApprox(settings.UiScale.Min, 0.001f);
        }
        finally
        {
            if (FileAccess.FileExists(testPath))
            {
                DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(testPath));
            }
            settings.UseSettingsPath(previousPath);
            settings.Reload();
            settings.ApplyAll();
        }
    }

    [TestCase(true, GameWindowMode.Borderless)]
    [TestCase(false, GameWindowMode.Windowed)]
    [RequireGodotRuntime]
    public void AFileOfAnOlderGameKeepsItsValues(bool fullscreen, GameWindowMode expected)
    {
        const string Path = "user://test_settings_old_248.cfg";
        using System.IDisposable isolated = UiTestHelper.UseIsolatedSettings(Path);
        using (var file = FileAccess.Open(Path, FileAccess.ModeFlags.Write))
        {
            file.StoreString($"[settings]\n\nmaster_volume=0.45\nui_scale=1.2\nquality=2\nfullscreen={(fullscreen ? "true" : "false")}\n");
        }

        GameSettings settings = GameSettings.From(null)!;
        settings.Reload();
        AssertThat(settings.WindowMode.Value).IsEqual(expected);
        AssertThat(settings.MasterVolume.Percent).IsEqual(45);
        AssertThat(settings.UiScale.Percent).IsEqual(120);
        AssertThat(settings.Quality.Value).IsEqual(QualityPreset.High);
        AssertThat(settings.ShownShadows).IsEqual(ShadowQuality.High);

        // Once saved it says so in its own words, and an own choice comes before the quality.
        settings.Shadows.Value = ShadowQuality.Off;
        settings.Quality.Value = QualityPreset.Low;
        settings.Reload();
        AssertThat(settings.WindowMode.Value).IsEqual(expected);
        AssertThat(settings.ShownShadows).IsEqual(ShadowQuality.Off);
    }

    [TestCase]
    [RequireGodotRuntime]
    public void EachBusHasItsOwnVolumeAndTheBackgroundIsSilentOnlyWhenAsked()
    {
        using System.IDisposable isolated = UiTestHelper.UseIsolatedSettings("user://test_settings_audio_248.cfg");
        GameSettings settings = GameSettings.From(null)!;
        int effects = AudioServer.GetBusIndex(AudioBuses.Of(AudioCue.Shoot));
        int ui = AudioServer.GetBusIndex(AudioBuses.Of(AudioCue.UiClick));
        int music = AudioServer.GetBusIndex(AudioBuses.Music);
        foreach (int bus in new[] { effects, ui, music })
        {
            AssertThat(bus).IsGreater(0);
            AssertThat(AudioServer.GetBusSend(bus).ToString()).IsEqual(AudioBuses.Master.ToString());
        }

        settings.EffectsVolume.Value = 0f;
        settings.MusicVolume.Value = 0.5f;
        AssertThat(AudioServer.IsBusMute(effects)).IsTrue();
        AssertThat(AudioServer.IsBusMute(ui)).IsFalse();
        AssertThat(AudioServer.GetBusVolumeDb(music)).IsLess(AudioServer.GetBusVolumeDb(ui));

        settings.Notification((int)Node.NotificationApplicationFocusOut);
        AssertThat(AudioServer.IsBusMute(0)).IsFalse();
        settings.MuteInBackground.Value = true;
        AssertThat(AudioServer.IsBusMute(0)).IsTrue();
        settings.Notification((int)Node.NotificationApplicationFocusIn);
        AssertThat(AudioServer.IsBusMute(0)).IsFalse();
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GameSettingsStandInIsIsolatedFromAutoload()
    {
        var autoload = GameSettings.From(null);
        AssertThat(autoload).IsNotNull();

        string standInPath = "user://test_settings_standin_70.cfg";
        float autoloadVolumeBefore = autoload!.MasterVolume.Value;
        QualityPreset autoloadQualityBefore = autoload.Quality.Value;
        GameSettings standIn = new() { Name = "TestSettingsStandIn" };
        try
        {
            standIn.UseSettingsPath(standInPath);
            if (FileAccess.FileExists(standInPath))
            {
                DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(standInPath));
            }

            standIn.Reload();
            standIn.MasterVolume.Value = 0.15f;
            standIn.Quality.Value = QualityPreset.High;

            AssertThat(standIn.MasterVolume.Value).IsEqualApprox(0.15f, 0.001f);
            AssertThat(standIn.Quality.Value).IsEqual(QualityPreset.High);
            AssertThat(autoload.MasterVolume.Value).IsEqualApprox(autoloadVolumeBefore, 0.001f);
            AssertThat(autoload.Quality.Value).IsEqual(autoloadQualityBefore);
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
        var autoload = NexusClashAudio.From(null);
        AssertThat(autoload).IsNotNull();
        AssertThat(autoload!.IsInsideTree()).IsTrue();
        AssertThat(autoload.Name.ToString()).IsEqual(NexusClashAudio.AutoloadName);

        autoload.ResetPlayCounts();
        var tree = (SceneTree)Engine.GetMainLoop();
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
            standIn.UseSettingsPath(path);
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
                    Clusters = TestMapSettings.Clusters(wood: 14, ore: 10, crystal: 4),
                    StarterClustersPerSide = 1,
                    ClusterSpread = 0.75f,
                    PreferHighGround = true,
                    ElevationLevels = 2,
                    ElevationCoverage = 35
                }
            };
            standIn.SetMatchSettings(chosen);
            standIn.MasterVolume.Value = 0.4f;

            GameSettings restarted = new() { Name = "MatchSettingsRestarted" };
            try
            {
                restarted.UseSettingsPath(path);
                AssertThat(restarted.MatchSettings).IsEqual(chosen);

                // Every setting is remembered except the Map seed, which Match setup draws afresh.
                standIn.SetMatchSettings(chosen with { MapSeed = 777 });
                restarted.Reload();
                AssertThat(restarted.MatchSettings).IsEqual(chosen);
                AssertThat(restarted.MasterVolume.Value).IsEqualApprox(0.4f, 0.001f);
            }
            finally
            {
                restarted.Free();
            }

            using (var file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
            {
                file.StoreString("[match_settings\nnot a config file ===");
            }
            standIn.Reload();
            AssertThat(standIn.MatchSettings).IsEqual(MatchSettings.Default);

            using (var file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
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

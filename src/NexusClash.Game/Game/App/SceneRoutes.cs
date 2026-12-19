using System;
using Godot;
using NexusClash.Match;
using NexusClash.Systems.Replays;
using NexusClash.Simulation.Replays;

namespace NexusClash.App;

/// <summary>
/// Centralized scene transition helpers that always restore Engine.TimeScale = 1.0
/// before loading a fresh scene.
/// Ported 1:1 from Unity's SceneRoutes.
/// </summary>
public static class SceneRoutes
{
    public const string TitleSceneName = "TitleScene";
    public const string TitleScenePath = "res://Game/Ui/Screens/Title/title_scene.tscn";
    public const string MatchSceneName = "NavScene";
    public const string MatchScenePath = "res://Game/Match/nav_scene.tscn";

    private static Action<string>? _loaderForTesting;

    /// <summary>The Match settings the next (or current) match scene is built with.</summary>
    public static MatchSettings CurrentMatchSettings { get; private set; } = MatchSettings.Default;

    /// <summary>The Replay the match scene plays, or null for a match played anew. Restart keeps it.</summary>
    public static Replay? CurrentReplay { get; private set; }

    // Set when the next title scene should open with Match setup showing; read once by the title menu.
    private static bool _openMatchSetupOnTitle;

    public static void LoadTitleScene()
    {
        _openMatchSetupOnTitle = false;
        CurrentReplay = null;
        Load(TitleSceneName, TitleScenePath);
    }

    /// <summary>Loads the title scene with Match setup open on the current Match settings (Back to Match setup).</summary>
    public static void LoadTitleSceneWithMatchSetup()
    {
        _openMatchSetupOnTitle = true;
        CurrentReplay = null;
        Load(TitleSceneName, TitleScenePath);
    }

    /// <summary>Returns whether the title scene was asked to open Match setup, and clears the request.</summary>
    public static bool TakeOpenMatchSetupRequest()
    {
        bool requested = _openMatchSetupOnTitle;
        _openMatchSetupOnTitle = false;
        return requested;
    }

    /// <summary>Reloads the match scene with the current Match settings, or the current Replay (Restart).</summary>
    public static void LoadMatchScene()
    {
        Load(MatchSceneName, MatchScenePath);
    }

    /// <summary>Loads the match scene built with <paramref name="settings"/>.</summary>
    public static void LoadMatchScene(MatchSettings settings)
    {
        UseMatchSettings(settings);
        LoadMatchScene();
    }

    /// <summary>
    /// Loads the match scene playing <paramref name="replay"/> (ADR 0009), built from its own Match
    /// settings; <see cref="CurrentMatchSettings"/> stay for Match setup. <see cref="ReplayPlayer.Watch"/>
    /// leaves any LAN session and checks the Game version first.
    /// </summary>
    public static void LoadReplay(Replay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        CurrentReplay = replay;
        LoadMatchScene();
    }

    /// <summary>Makes <paramref name="settings"/> the Match settings later match scenes are built with.</summary>
    public static void UseMatchSettings(MatchSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        CurrentMatchSettings = settings;
        CurrentReplay = null;
    }

    public static void ResetMatchSettingsForTesting()
    {
        CurrentMatchSettings = MatchSettings.Default;
        CurrentReplay = null;
        _openMatchSetupOnTitle = false;
    }

    public static void SetLoaderForTesting(Action<string>? loader)
    {
        _loaderForTesting = loader;
    }

    private static void Load(string sceneName, string scenePath)
    {
        Engine.TimeScale = 1.0;
        if (_loaderForTesting != null)
        {
            _loaderForTesting(sceneName);
            return;
        }

        if (Engine.GetMainLoop() is SceneTree tree)
        {
            tree.Paused = false;
            tree.ChangeSceneToFile(scenePath);
        }
    }
}

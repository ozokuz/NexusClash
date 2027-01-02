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

    /// <summary>
    /// Takes over scene changes by scene name in place of loading the scene file into the SceneTree;
    /// null (the default) loads the file. A host that must keep its own scene, such as a headless
    /// test runner, routes the transitions here.
    /// </summary>
    public static Action<string>? SceneChanger { get; set; }

    /// <summary>The Match settings the next (or current) match scene is built with.</summary>
    public static MatchSettings CurrentMatchSettings { get; private set; } = MatchSettings.Default;

    /// <summary>The Event seed the player typed in for the next match played on this machine; null to have it draw its own. It is a secret while a match runs, so it isn't one of the Match settings, which every Guest gets.</summary>
    public static int? EventSeed { get; set; }

    /// <summary>Hands out the typed Event seed for the match that begins, and forgets it: everybody has read it when that match is over, so in the next one a Guest would know what comes.</summary>
    public static int? TakeEventSeed()
    {
        int? typed = EventSeed;
        EventSeed = null;
        return typed;
    }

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

    private static void Load(string sceneName, string scenePath)
    {
        Engine.TimeScale = 1.0;
        if (SceneChanger != null)
        {
            SceneChanger(sceneName);
            return;
        }

        if (Engine.GetMainLoop() is SceneTree tree)
        {
            tree.Paused = false;
            if (scenePath == MatchScenePath)
            {
                // To build a match takes a while in which nothing is drawn.
                LoadingPicture.Show(tree);
                if (NavSceneRoot.GenerateMapAhead() is { } map)
                {
                    MatchLoading.Begin(tree, map);
                    return;
                }
            }

            tree.ChangeSceneToFile(scenePath);
        }
    }
}

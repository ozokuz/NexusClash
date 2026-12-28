using NexusClash.Simulation.Buildings;
using System.Collections.Generic;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Systems.Construction;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Dialogs.FieldGuide;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;
using NexusClash.Ui.Screens;

namespace NexusClash.Tests.Shared;

internal static class UiTestHelper
{
    /// <summary>
    /// Points GameSettings at a throwaway file until disposed, so a test that opens Match setup neither
    /// reads nor overwrites the developer's saved Match settings (saved Seats with a Guest would start hosting).
    /// </summary>
    public static IDisposable UseIsolatedSettings(string testPath)
    {
        GameSettings settings = GameSettings.From(null)!;
        string previous = settings.SettingsPath;
        DeleteUserFile(testPath);
        settings.UseSettingsPath(testPath);
        settings.Reload();
        return new SettingsRestore(settings, previous, testPath);
    }

    private static void DeleteUserFile(string path)
    {
        if (FileAccess.FileExists(path))
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(path));
        }
    }

    private sealed class SettingsRestore(GameSettings settings, string previousPath, string testPath) : IDisposable
    {
        public void Dispose()
        {
            settings.UseSettingsPath(previousPath);
            settings.Reload();
            settings.ApplyAll();
            DeleteUserFile(testPath);
        }
    }

    /// <summary>A started match in the shipped match scene.</summary>
    /// <param name="eventSeed">What Traders, contracts and neutral things follow; null draws one at random, as a real match does.</param>
    public static NavSceneRoot CreateMatchScene(out Node3D host, MatchRulesResource? rules = null, int? eventSeed = null)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        host = new Node3D { Name = "TestMatchHost" };
        tree.Root.AddChild(host);
        var nav = NavSceneRoot.Instantiate();
        nav.MatchRules = rules;
        nav.MatchController.RecordedEventSeed = eventSeed;
        host.AddChild(nav);
        nav.BuildMatchScene(initializeMatch: true);
        return nav;
    }

    public static TitleSceneRoot CreateTitleScene(out Node3D host)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        host = new Node3D { Name = "TestTitleHost" };
        tree.Root.AddChild(host);
        var title = TitleSceneRoot.Instantiate();
        host.AddChild(title);
        return title;
    }

    /// <summary>Opens a panel of the HUD as soon as the match has it. False when it hasn't got it.</summary>
    public static bool OpenPanel(NavSceneRoot nav, HudPanelDefinition panel)
    {
        nav.Hud!._Process(0.0);
        return nav.Hud.Panels.Open(panel);
    }

    public static void CleanupUiSingletonsAndHost(Node host)
    {
        Engine.TimeScale = 1.0;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();

        FreeAll<SettingsPanel>(UiGroups.SettingsPanel);
        FreeAll<ControlsOverlay>(UiGroups.ControlsOverlay);
        FreeAll<FieldGuide>(UiGroups.FieldGuide);
        FreeAll<MatchFlowController>(UiGroups.MatchFlow);
        TooltipService.FromMainLoop()?.ResetState();
        var audio = NexusClashAudio.From(host);
        if (audio != null && GodotObject.IsInstanceValid(audio))
        {
            audio.Clock = null;
            audio.ResetPlayCounts();
        }
        FreeIfValid(host);
        // The panels a test opened are closed for the next one.
        GameSettings.From(null)?.ResetPanels();
    }

    public static Building PlacePlayerBuilding(MatchController match, DefinitionId type)
    {
        Vector3 hq = match.PlayerHq!.GlobalPosition;
        for (int ring = 2; ring < 8; ring++)
        {
            for (int step = 0; step < 12; step++)
            {
                float angle = step * Mathf.Pi * 2f / 12f;
                Vector3 pos = hq + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (ring * 4f);
                if (match.TryPlaceBuilding(SideId.Cyan, type, pos, out Building? building, out _))
                {
                    return building;
                }
            }
        }

        throw new InvalidOperationException($"Could not place player {type}.");
    }

    public static Vector3 FindSpot(MatchController match, DefinitionId type, Vector3 avoid)
    {
        Vector3 hq = match.PlayerHq!.GlobalPosition;
        for (int ring = 7; ring <= 20; ring++)
        {
            for (int step = 0; step < 16; step++)
            {
                float angle = step * Mathf.Pi / 8f;
                Vector3 candidate = hq + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring;
                if (avoid != Vector3.Zero && candidate.DistanceTo(avoid) < 6f)
                {
                    continue;
                }

                PlacementValidationResult check = BuildingPlacementService.ValidatePlacement(SideId.Cyan, type, candidate, match);
                if (check.IsValid || check.Reason == PlacementRejection.InsufficientResources)
                {
                    return check.PlacementPosition;
                }
            }
        }

        throw new InvalidOperationException($"No free spot for {type} near Player HQ.");
    }

    public static List<T> FindAllOfType<T>(Node root) where T : Node
    {
        List<T> result = new();
        Collect(root, result);
        return result;
    }

    private static void Collect<T>(Node node, List<T> result) where T : Node
    {
        if (node == null || !GodotObject.IsInstanceValid(node))
        {
            return;
        }

        if (node is T match)
        {
            result.Add(match);
        }

        foreach (Node child in node.GetChildren())
        {
            Collect(child, result);
        }
    }

    /// <summary>Frees every scene-scoped UI node of <paramref name="group"/>, wherever a test parented it.</summary>
    private static void FreeAll<T>(StringName group) where T : Node
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
        {
            return;
        }

        foreach (Node node in tree.GetNodesInGroup(group))
        {
            FreeIfValid(node as T);
        }
    }

    private static void FreeIfValid(Node? node)
    {
        if (node != null && GodotObject.IsInstanceValid(node))
        {
            node.GetParent()?.RemoveChild(node);
            node.Free();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Kit;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Player;

/// <summary>The table of keys and buttons the player can change (#245): what may share one, what a change reaches and what settings.cfg keeps.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ControlBindingsTests
{
    private const string SettingsPath = "user://test_settings_bindings_245.cfg";

    [TestCase]
    public void NoTwoDefaultsClashAndEachCanBeBound()
    {
        ControlBindings bindings = new();
        IEnumerable<string> refused = GameActions.All.SelectMany(action => action.Defaults.Select(key => (action, key, outcome: bindings.Check(action, key))))
            .Where(each => each.outcome != BindOutcome.Bound).Select(each => $"{each.action.Id} on {each.key.ToText()}: {each.outcome}");

        AssertThat(string.Join(", ", refused)).IsEmpty();
        AssertThat(GameActions.All.Select(action => action.Id).Distinct().Count()).IsEqual(GameActions.All.Count);
    }

    [TestCase]
    public void AKeyIsTakenOnlyWhereBothActionsCanBeActive()
    {
        ControlBindings bindings = new();
        Binding key = Key.F10;
        bindings.Set(GameActions.QueueWorker, [key]);

        // Never selected together, so they may share it; the camera is there with either.
        AssertThat(bindings.Set(GameActions.HeroSupport, [key])).IsEqual(BindOutcome.Bound);
        AssertThat(bindings.Set(GameActions.ResetHeading, [key])).IsEqual(BindOutcome.Taken);
        AssertThat(bindings.Collisions(GameActions.ResetHeading, key)).ContainsExactlyInAnyOrder(GameActions.QueueWorker, GameActions.HeroSupport);
        AssertThat(bindings.IsDefault(GameActions.ResetHeading)).IsTrue();

        AssertThat(bindings.Set(GameActions.ResetHeading, [key], takesFromOthers: true)).IsEqual(BindOutcome.Bound);
        AssertThat(bindings.Label(GameActions.QueueWorker) + bindings.Label(GameActions.HeroSupport)).IsEmpty();

        bindings.ResetAll();
        AssertThat(GameActions.All.All(bindings.IsDefault)).IsTrue();
    }

    [TestCase]
    public void WhatIsFixedCannotBeTaken()
    {
        ControlBindings bindings = new();
        AssertThat(bindings.Set(GameActions.Bid, [Key.Escape])).IsEqual(BindOutcome.Fixed);
        AssertThat(bindings.Set(GameActions.Bid, [MouseButton.Right], takesFromOthers: true)).IsEqual(BindOutcome.Fixed);
        AssertThat(bindings.Set(GameActions.NextHall, [Key.Down])).IsEqual(BindOutcome.Fixed);
        AssertThat(bindings.Set(GameActions.ShowFlow, [MouseButton.WheelLeft])).IsEqual(BindOutcome.CantBeHeld);
        AssertThat(bindings.Set(GameActions.PanUp, [Key.Up])).IsEqual(BindOutcome.Bound);
    }

    [TestCase]
    public void AChangeReachesInputBadgesAndTheOverlayAtOnceAndOutlivesARestart()
    {
        using IDisposable isolated = UiTestHelper.UseIsolatedSettings(SettingsPath);
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        GameSettings restarted = new();
        try
        {
            HumanPlayerInput input = nav.Arena!.PlayerInput;
            MatchController match = nav.Arena.MatchController;
            Unit worker = match.SpawnUnit(SideId.Cyan, UnitIds.Worker, match.PlayerHq!.GlobalPosition + new Vector3(0f, 0f, 10f));
            match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, worker.GlobalPosition + new Vector3(2f, 0f, 0f));
            var overlay = ControlsOverlay.Ensure(host);
            UiHotkeyBadge badge = UiKit.HotkeyBadge(host, string.Empty);
            badge.ShowAction(GameActions.SelectCombatUnits);

            ControlBindings bindings = GameSettings.From(null)!.Bindings;
            AssertThat(bindings.Set(GameActions.SelectCombatUnits, [Key.F10, MouseButton.Xbutton1])).IsEqual(BindOutcome.Bound);
            AssertThat(badge.Key).IsEqual("F10");
            AssertThat(UiTestHelper.FindAllOfType<UiHotkeyBadge>(overlay.Card).Any(cap => cap.Key == "F10")).IsTrue();

            foreach ((InputEvent press, bool works) in new (InputEvent, bool)[]
            {
                (new InputEventKey { Keycode = Key.A, PhysicalKeycode = Key.A, Pressed = true }, false),
                // Another layout: the place counts, not the letter.
                (new InputEventKey { Keycode = Key.A, PhysicalKeycode = Key.F10, Pressed = true }, true),
                (new InputEventKey { Keycode = Key.F10, Pressed = true }, true),
                (new InputEventMouseButton { ButtonIndex = MouseButton.Xbutton1, Pressed = true }, true),
            })
            {
                input.Selection.SelectSingleUnit(worker);
                input._UnhandledInput(press);
                AssertThat(!input.Selection.SelectedUnits.Contains(worker)).IsEqual(works);
            }

            RtsCameraController camera = nav.Arena.CameraController;
            bindings.Set(GameActions.DragCamera, [MouseButton.Xbutton2]);
            foreach ((MouseButton held, bool works) in new[] { (MouseButton.Middle, false), (MouseButton.Xbutton2, true) })
            {
                float before = camera.HeadingDegrees;
                camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = held, Pressed = true });
                camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true });
                AssertThat(!Mathf.IsEqualApprox(camera.HeadingDegrees, before)).IsEqual(works);
            }

            restarted.UseSettingsPath(SettingsPath);
            AssertThat(restarted.Bindings.Of(GameActions.SelectCombatUnits).Select(key => key.ToText()).ToArray()).IsEqual(new[] { "F10", "MouseXbutton1" });
        }
        finally
        {
            restarted.Free();
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    public void AModifierCanBeAnotherKey()
    {
        ControlBindings bindings = new();
        InputEventMouseButton click = new() { ButtonIndex = MouseButton.Right, Pressed = true, AltPressed = true };
        AssertThat(bindings.IsHeld(GameActions.AddModifier, click)).IsFalse();

        bindings.Set(GameActions.AddModifier, [Key.Alt], takesFromOthers: true);
        AssertThat(bindings.IsHeld(GameActions.AddModifier, click)).IsTrue();
        AssertThat(bindings.IsHeld(GameActions.OtherOrderModifier, click)).IsFalse();
    }

    [TestCase]
    public void InAFileWithAClashTheChoiceStandsAndTheDefaultStepsBack()
    {
        const string section = "bindings";
        using ConfigFile file = new();
        file.SetValue(section, GameActions.Bid.Id, new[] { "A", "Escape", "nonsense" });
        file.SetValue(section, GameActions.ShowFlow.Id, new[] { "A", "F10" });
        file.SetValue(section, GameActions.SelectHero.Id, 7);
        file.SetValue(section, GameActions.FindIdleUnits.Id, Array.Empty<string>());

        ControlBindings bindings = new();
        bindings.ReadFrom(file, section);

        // Of two choices the first in the table has it.
        AssertThat(bindings.Of(GameActions.Bid).Single() == Key.A).IsTrue();
        AssertThat(bindings.Of(GameActions.ShowFlow).Single() == Key.F10).IsTrue();
        AssertThat(bindings.Of(GameActions.SelectCombatUnits).Count).IsEqual(0);
        AssertThat(bindings.IsDefault(GameActions.SelectHero)).IsTrue();
        AssertThat(bindings.Of(GameActions.FindIdleUnits).Count).IsEqual(0);
    }
}

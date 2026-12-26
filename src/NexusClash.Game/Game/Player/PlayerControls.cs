using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>One keybind row displayed in the Controls overlay.</summary>
public sealed class ControlsEntry
{
    public readonly string[] Keys;
    public readonly string Description;

    public ControlsEntry(string description, params string[] keys)
    {
        Description = description;
        Keys = keys;
    }
}

/// <summary>Grouped list of <see cref="ControlsEntry"/> rows displayed under a heading in the Controls overlay.</summary>
public sealed class ControlsSection
{
    public readonly string Title;
    public readonly IReadOnlyList<ControlsEntry> Entries;

    public ControlsSection(string title, params ControlsEntry[] entries)
    {
        Title = title;
        Entries = entries;
    }
}

/// <summary>
/// Port of Unity's ControlBindings: hotkeys, InputMap default action registration,
/// and Controls overlay text in one place.
/// </summary>
public static class ControlBindings
{
    public const string ActionCameraPanUp = "camera_pan_up";
    public const string ActionCameraPanDown = "camera_pan_down";
    public const string ActionCameraPanLeft = "camera_pan_left";
    public const string ActionCameraPanRight = "camera_pan_right";
    public const string ActionCameraCenterHq = "camera_center_hq";
    public const string ActionCameraRotateLeft = "camera_rotate_left";
    public const string ActionCameraRotateRight = "camera_rotate_right";
    public const string ActionCameraResetHeading = "camera_reset_heading";

    public const Key CameraRotateLeft = Key.Comma;
    public const Key CameraRotateRight = Key.Period;
    public const Key CameraResetHeading = Key.Home;

    public const string ActionQueueWorker = "queue_worker";
    public const string ActionQueueCombatUnit = "queue_combat_unit";
    public const string ActionToggleProductionPause = "toggle_production_pause";
    public const string ActionSelectCombatUnits = "select_combat_units";
    public const string ActionRearmCombatUnits = "rearm_combat_units";
    public const string ActionToggleAutoRearm = "toggle_auto_rearm";
    public const string ActionToggleControls = "toggle_controls";
    public const string ActionFindIdleUnits = "find_idle_units";

    public const Key QueueWorker = Key.Z;
    public const Key QueueCombatUnit = Key.X;

    /// <summary>The Production queue keys: the selected factory's Unit i is on QueueUnit[i], and later Units have none.</summary>
    public static readonly Key[] QueueUnit = { QueueWorker, QueueCombatUnit };
    public const Key ToggleProductionPause = Key.P;
    public const Key SelectCombatUnits = Key.Q;
    public const Key RearmCombatUnits = Key.R;

    /// <summary>While placing a building, R turns its ghost a quarter turn instead of Rearming.</summary>
    public const Key RotatePlacement = Key.R;
    public const Key ToggleAutoRearm = Key.T;
    public const Key ToggleControls = Key.F1;

    /// <summary>I cycles through Idle Units; Shift+I selects all of them.</summary>
    public const Key FindIdleUnits = Key.I;

    /// <summary>M gives the keyboard to the Market, and takes it back.</summary>
    public const Key ToggleMarket = Key.M;

    /// <summary>K opens and closes the research screen, which has every other key meanwhile.</summary>
    public const Key ToggleResearch = Key.K;

    /// <summary>G bids for the lot under the hammer what it asks for next, whatever the player is doing.</summary>
    public const Key Bid = Key.G;

    /// <summary>Held, F shows what flows: grey buildings, the lines with their Goods, and the crossings by how long Carts wait there.</summary>
    public const Key ShowFlow = Key.F;

    public const string ActionSelectHero = "select_hero";

    /// <summary>H selects the Side's Hero; Shift+H adds it to the selection.</summary>
    public const Key SelectHero = Key.H;

    /// <summary>The Hero's ability keys, in slot order: first combat, second combat, support. The first two queue Units while a factory is selected.</summary>
    private static readonly (Key Key, AbilitySlot Slot, string Action)[] _abilities =
    {
        (Key.Z, AbilitySlot.FirstCombat, "hero_first_combat"),
        (Key.X, AbilitySlot.SecondCombat, "hero_second_combat"),
        (Key.C, AbilitySlot.Support, "hero_support"),
    };

    public const string ActionBuildMenu = "build_menu";

    /// <summary>B, then a building's key, starts placing that building.</summary>
    public const Key BuildMenu = Key.B;

    public static readonly Key[] PickBuilding =
    {
        Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9,
        Key.Key0, Key.Minus
    };

    /// <summary>The Command group keys: group i is on CommandGroup[i] (0–9).</summary>
    public static readonly Key[] CommandGroup =
    {
        Key.Key0, Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9
    };

    public static void EnsureInputMapActions()
    {
        RegisterKeyAction(ActionCameraPanUp, Key.W, Key.Up);
        RegisterKeyAction(ActionCameraPanDown, Key.S, Key.Down);
        RegisterKeyAction(ActionCameraPanLeft, Key.A, Key.Left);
        RegisterKeyAction(ActionCameraPanRight, Key.D, Key.Right);
        RegisterKeyAction(ActionCameraCenterHq, Key.Space);
        RegisterKeyAction(ActionCameraRotateLeft, CameraRotateLeft);
        RegisterKeyAction(ActionCameraRotateRight, CameraRotateRight);
        RegisterKeyAction(ActionCameraResetHeading, CameraResetHeading);

        RegisterKeyAction(ActionQueueWorker, QueueWorker);
        RegisterKeyAction(ActionQueueCombatUnit, QueueCombatUnit);
        RegisterKeyAction(ActionToggleProductionPause, ToggleProductionPause);
        RegisterKeyAction(ActionSelectCombatUnits, SelectCombatUnits);
        RegisterKeyAction(ActionRearmCombatUnits, RearmCombatUnits);
        RegisterKeyAction(ActionToggleAutoRearm, ToggleAutoRearm);
        RegisterKeyAction(ActionToggleControls, ToggleControls);
        RegisterKeyAction(ActionFindIdleUnits, FindIdleUnits);
        RegisterKeyAction(ActionBuildMenu, BuildMenu);
        RegisterKeyAction(ActionSelectHero, SelectHero);
        foreach ((Key key, AbilitySlot _, string action) in _abilities)
        {
            RegisterKeyAction(action, key);
        }

        for (int i = 0; i < PickBuilding.Length; i++)
        {
            RegisterKeyAction($"pick_building_{i + 1}", PickBuilding[i]);
        }
    }

    private static void RegisterKeyAction(string actionName, params Key[] keys)
    {
        if (!InputMap.HasAction(actionName))
        {
            InputMap.AddAction(actionName);
        }

        Godot.Collections.Array<InputEvent> existing = InputMap.ActionGetEvents(actionName);
        for (int i = 0; i < keys.Length; i++)
        {
            Key key = keys[i];
            bool found = false;
            for (int e = 0; e < existing.Count; e++)
            {
                if (existing[e] is InputEventKey keyEvent && keyEvent.Keycode == key)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                InputMap.ActionAddEvent(actionName, new InputEventKey { Keycode = key });
            }
        }
    }

    /// <summary>The building of <paramref name="buildable"/>, what the Side can place in Build bar order, that <paramref name="key"/> picks after B.</summary>
    public static bool TryGetBuildingForKey(Key key, IReadOnlyList<DefinitionId> buildable, out DefinitionId type) =>
        TryGetForKey(PickBuilding, key, buildable, out type);

    /// <summary>The Unit of <paramref name="produced"/>, what the selected factory makes, that <paramref name="key"/> queues.</summary>
    public static bool TryGetUnitForKey(Key key, IReadOnlyList<DefinitionId> produced, out DefinitionId type) =>
        TryGetForKey(QueueUnit, key, produced, out type);

    /// <summary>The key that queues <paramref name="type"/>: its place among what its factory has <paramref name="produced"/>; none past the last key.</summary>
    public static Key QueueUnitKey(DefinitionId type, IReadOnlyList<DefinitionId> produced) => KeyFor(QueueUnit, type, produced);

    /// <summary>The slot of the Hero's ability on <paramref name="key"/>.</summary>
    public static bool TryGetAbilityForKey(Key key, out AbilitySlot slot)
    {
        foreach ((Key each, AbilitySlot its, string _) in _abilities)
        {
            if (each == key)
            {
                slot = its;
                return true;
            }
        }

        slot = default;
        return false;
    }

    /// <summary>The key that uses the Hero's ability in <paramref name="slot"/>; none for a Passive one.</summary>
    public static Key AbilityKey(AbilitySlot slot)
    {
        foreach ((Key key, AbilitySlot its, string _) in _abilities)
        {
            if (its == slot)
            {
                return key;
            }
        }

        return Key.None;
    }

    private static bool TryGetForKey(Key[] keys, Key key, IReadOnlyList<DefinitionId> choices, out DefinitionId type)
    {
        int index = Array.IndexOf(keys, key);
        bool found = index >= 0 && index < choices.Count;
        type = found ? choices[index] : default;
        return found;
    }

    private static Key KeyFor(Key[] keys, DefinitionId type, IReadOnlyList<DefinitionId> choices)
    {
        for (int i = 0; i < keys.Length && i < choices.Count; i++)
        {
            if (choices[i] == type)
            {
                return keys[i];
            }
        }

        return Key.None;
    }

    /// <summary>The Command group on <paramref name="key"/>, or -1 when the key is not a digit.</summary>
    public static int CommandGroupForKey(Key key) => Array.IndexOf(CommandGroup, key);

    /// <summary>The number of the choice <paramref name="key"/> makes while an ability asks for one, or 0 when it makes none.</summary>
    public static int ChoiceForKey(Key key) => Math.Max(0, CommandGroupForKey(key));

    /// <summary>The key that makes choice <paramref name="number"/>, from 1; none past the last digit.</summary>
    public static Key ChoiceKey(int number) => number < CommandGroup.Length ? CommandGroup[number] : Key.None;

    /// <summary>
    /// The full key sequence that picks <paramref name="type"/> from the <paramref name="buildable"/> ones, e.g. "B 1", or empty when it has none.
    /// With them on a <paramref name="page"/> of the build menu, that one's key comes first: "B 3 1".
    /// </summary>
    public static string PickBuildingLabel(DefinitionId type, IReadOnlyList<DefinitionId> buildable, int? page = null)
    {
        Key key = PickBuildingKey(type, buildable);
        string before = page is int index ? $"{KeyLabel(BuildPageKey(index))} " : string.Empty;
        return key == Key.None ? string.Empty : $"{KeyLabel(BuildMenu)} {before}{KeyLabel(key)}";
    }

    /// <summary>The key that opens page <paramref name="page"/> of the build menu, from 0, after B.</summary>
    public static Key BuildPageKey(int page) => page < PickBuilding.Length ? PickBuilding[page] : Key.None;

    /// <summary>The page of the build menu that <paramref name="key"/> opens after B, or -1.</summary>
    public static int BuildPageForKey(Key key) => Array.IndexOf(PickBuilding, key);

    /// <summary>The key that picks <paramref name="type"/> after B: its place among the <paramref name="buildable"/> ones.</summary>
    public static Key PickBuildingKey(DefinitionId type, IReadOnlyList<DefinitionId> buildable) => KeyFor(PickBuilding, type, buildable);

    public static string KeyLabel(Key key)
    {
        return key switch
        {
            Key.Escape => "Esc",
            Key.Shift => "Shift",
            Key.Space => "Space",
            Key.Comma => ",",
            Key.Period => ".",
            Key.Minus => "-",
            Key.Home => "Home",
            >= Key.Key0 and <= Key.Key9 => ((int)(key - Key.Key0)).ToString(),
            _ => key.ToString().ToUpperInvariant()
        };
    }

    private static string CommandGroupKeysLabel => $"{KeyLabel(CommandGroup[0])} – {KeyLabel(CommandGroup[^1])}";

    public static readonly IReadOnlyList<ControlsSection> Sections = new[]
    {
        new ControlsSection("Camera",
            new ControlsEntry("Pan (or arrow keys)", "W", "A", "S", "D"),
            new ControlsEntry("Zoom", "Wheel"),
            new ControlsEntry("Rotate (drag)", "MMB"),
            new ControlsEntry("Rotate left / right", KeyLabel(CameraRotateLeft), KeyLabel(CameraRotateRight)),
            new ControlsEntry("Reset heading", KeyLabel(CameraResetHeading)),
            new ControlsEntry("Center on selection (or HQ)", "Space"),
            new ControlsEntry("Center on minimap location", "LMB")),
        new ControlsSection("Orders",
            new ControlsEntry("Select / drag-select", "LMB"),
            new ControlsEntry("Add to selection / toggle Unit", "Shift", "LMB"),
            new ControlsEntry("Move to a point on the ground", "RMB"),
            new ControlsEntry("Queue an order after the current one", "Shift", "RMB"),
            new ControlsEntry("Attack-move (ground or Minimap)", "Ctrl", "RMB"),
            new ControlsEntry("Queue an Attack-move after the current order", "Shift", "Ctrl", "RMB"),
            new ControlsEntry("Attack a visible enemy (Workers use melee)", "RMB"),
            new ControlsEntry("Rearm at a building that supplies the weapon", "RMB"),
            new ControlsEntry("Retrain at a building (pick the job first)", "RMB"),
            new ControlsEntry("Crew a building with the selected Units", "RMB"),
            new ControlsEntry("Give a flat Robot some charge (Long Combined)", "RMB"),
            new ControlsEntry("Steal from an enemy building (Long Combined)", "Alt", "RMB"),
            new ControlsEntry("Rearm selected Combat units", KeyLabel(RearmCombatUnits)),
            new ControlsEntry("Toggle Auto-rearm on selected Combat units", KeyLabel(ToggleAutoRearm)),
            new ControlsEntry("Select all Combat units", KeyLabel(SelectCombatUnits)),
            new ControlsEntry("Add all Combat units", "Shift", KeyLabel(SelectCombatUnits)),
            new ControlsEntry("Next Idle Unit (and center camera)", KeyLabel(FindIdleUnits)),
            new ControlsEntry("Select all Idle Units", "Shift", KeyLabel(FindIdleUnits))),
        new ControlsSection("Worker Orders",
            new ControlsEntry("Assign to Station", "RMB"),
            new ControlsEntry("Build / resume a Construction site", "RMB"),
            new ControlsEntry("Pull a Cart", "RMB"),
            new ControlsEntry("Deliver Cargo (once), or carry Goods in Long Combined", "Alt", "RMB")),
        new ControlsSection("Hero",
            new ControlsEntry("Select your Hero", KeyLabel(SelectHero)),
            new ControlsEntry("Select it and center camera (double-tap)", KeyLabel(SelectHero)),
            new ControlsEntry("Add it to the selection", "Shift", KeyLabel(SelectHero)),
            new ControlsEntry("Combat abilities", KeyLabel(AbilityKey(AbilitySlot.FirstCombat)), KeyLabel(AbilityKey(AbilitySlot.SecondCombat))),
            new ControlsEntry("Support ability", KeyLabel(AbilityKey(AbilitySlot.Support))),
            new ControlsEntry("Cast an ability at its target", "LMB"),
            new ControlsEntry("Put the ability back", "RMB", "Esc"),
            new ControlsEntry("Heal inside its Hero building", "RMB")),
        new ControlsSection("Command Groups",
            new ControlsEntry("Save selection as group", "Ctrl", CommandGroupKeysLabel),
            new ControlsEntry("Add selection to group", "Shift", CommandGroupKeysLabel),
            new ControlsEntry("Select group", CommandGroupKeysLabel),
            new ControlsEntry("Select group and center camera (double-tap)", CommandGroupKeysLabel)),
        new ControlsSection("Building",
            new ControlsEntry("Pick a building to place",
                KeyLabel(BuildMenu), $"{KeyLabel(PickBuilding[0])} – {KeyLabel(PickBuilding[8])}", KeyLabel(PickBuilding[9]), KeyLabel(PickBuilding[10])),
            new ControlsEntry("With groups in the build bar: the group first", KeyLabel(BuildMenu), KeyLabel(BuildPageKey(0)), KeyLabel(PickBuilding[0])),
            new ControlsEntry("Place building", "LMB"),
            new ControlsEntry("Place and keep placing", "Shift", "LMB"),
            new ControlsEntry("Rotate building 90°", KeyLabel(RotatePlacement)),
            new ControlsEntry("Cancel placement", "Esc")),
        new ControlsSection("Production building",
            new ControlsEntry("Queue Worker", KeyLabel(QueueWorker)),
            new ControlsEntry("Queue Combat unit", KeyLabel(QueueCombatUnit)),
            new ControlsEntry("Pause / resume production", KeyLabel(ToggleProductionPause))),
        new ControlsSection("Market",
            new ControlsEntry("Trade by keyboard / stop", KeyLabel(ToggleMarket)),
            new ControlsEntry("Pick a Good", "Up", "Down"),
            new ControlsEntry("Sell / buy 1", "Left", "Right"),
            new ControlsEntry("Sell / buy 10", "Shift", "Left", "Right"),
            new ControlsEntry("Type its automatic lines", "Enter"),
            new ControlsEntry("Next field of a line", "Tab"),
            new ControlsEntry("Bid at the auction", KeyLabel(Bid))),
        new ControlsSection("Research",
            new ControlsEntry("Open / close the tree", KeyLabel(ToggleResearch)),
            new ControlsEntry("Pick a technology", "Up", "Down", "Left", "Right"),
            new ControlsEntry("Study it now, or stop", "Enter"),
            new ControlsEntry("Put it in the queue, or take it out", KeyLabel(Key.Space)),
            new ControlsEntry("Move it in the queue", "Shift", "Left", "Right"),
            new ControlsEntry("Next Study Hall", "H"),
            new ControlsEntry("Research of the next Side", "Tab")),
        new ControlsSection("Other",
            new ControlsEntry("What flows on the roads (hold)", KeyLabel(ShowFlow)),
            new ControlsEntry("This screen", KeyLabel(ToggleControls)),
            new ControlsEntry("Pause menu", "Esc"))
    };
}

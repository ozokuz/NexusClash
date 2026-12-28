using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Player;
using NexusClash.Ui.Hud.Panels;

namespace NexusClash.Ui.Dialogs.Controls;

/// <summary>One row of the Controls overlay: the key caps to press together or to choose from, and what they do.</summary>
public sealed record ControlsEntry(string Description, params string[] Keys);

/// <summary>The rows under one heading of the Controls overlay.</summary>
public sealed record ControlsSection(string Title, params ControlsEntry[] Entries);

/// <summary>What the Controls overlay says: the keys of the player's <see cref="ControlBindings"/> with what they do together with the fixed ones.</summary>
public static class ControlsGuide
{
    /// <summary>Stands for the key of an action that has none.</summary>
    private const string Unbound = "–";

    public static IReadOnlyList<ControlsSection> Sections(ControlBindings bindings)
    {
        string Of(GameAction action) => bindings.Label(action) is { Length: > 0 } label ? label : Unbound;
        string add = Of(GameActions.AddModifier);
        string attack = Of(GameActions.AttackMoveModifier);
        string other = Of(GameActions.OtherOrderModifier);
        string[] groups = Range([.. GameActions.CommandGroups.Select(Of)]);
        string[] buildings = [.. Range([.. GameActions.PickBuilding.Take(10).Select(Of)]), .. GameActions.PickBuilding.Skip(10).Select(Of)];
        // Everything that drags does the same, and what is second here stands in for a mouse without a good middle button.
        string[] drags = bindings.Of(GameActions.DragCamera) is { Count: > 0 } all ? [.. all.Select(binding => binding.Label)] : [Unbound];
        bool zoomsWithWheel = bindings.Has(GameActions.ZoomIn, MouseButton.WheelUp) && bindings.Has(GameActions.ZoomOut, MouseButton.WheelDown);
        return
        [
            new("Camera",
                new("Pan (or the screen edges)", Of(GameActions.PanUp), Of(GameActions.PanLeft), Of(GameActions.PanDown), Of(GameActions.PanRight)),
                new("Zoom", zoomsWithWheel ? ["Wheel"] : [Of(GameActions.ZoomIn), Of(GameActions.ZoomOut)]),
                new("Drag the view (hold)", drags),
                new("Rotate by scrolling (hold)", drags),
                new("Rotate left / right", Of(GameActions.RotateLeft), Of(GameActions.RotateRight)),
                new("Reset heading", Of(GameActions.ResetHeading)),
                new("Center on selection (or HQ)", Of(GameActions.CenterCamera)),
                new("Follow the selection (hold)", Of(GameActions.CenterCamera)),
                new("Center on minimap location", FixedInputs.LeftClick)),
            new("Orders",
                new("Select / drag-select", FixedInputs.LeftClick),
                new("Add to selection / toggle Unit", add, FixedInputs.LeftClick),
                new("Move to a point on the ground", FixedInputs.RightClick),
                new("Queue an order after the current one", add, FixedInputs.RightClick),
                new("Attack-move (ground or Minimap)", attack, FixedInputs.RightClick),
                new("Queue an Attack-move after the current order", add, attack, FixedInputs.RightClick),
                new("Attack a visible enemy (Workers use melee)", FixedInputs.RightClick),
                new("Rearm at a building that supplies the weapon", FixedInputs.RightClick),
                new("Retrain at a building (pick the job first)", FixedInputs.RightClick),
                new("Crew a building with the selected Units", FixedInputs.RightClick),
                new("Give a flat Robot some charge (Long Combined)", FixedInputs.RightClick),
                new("Steal from an enemy building (Long Combined)", other, FixedInputs.RightClick),
                new("Rearm selected Combat units", Of(GameActions.RearmCombatUnits)),
                new("Toggle Auto-rearm on selected Combat units", Of(GameActions.ToggleAutoRearm)),
                new("Select all Combat units", Of(GameActions.SelectCombatUnits)),
                new("Add all Combat units", add, Of(GameActions.SelectCombatUnits)),
                new("Next Idle Unit (and center camera)", Of(GameActions.FindIdleUnits)),
                new("Select all Idle Units", add, Of(GameActions.FindIdleUnits))),
            new("Worker Orders",
                new("Assign to Station", FixedInputs.RightClick),
                new("Build / resume a Construction site", FixedInputs.RightClick),
                new("Clear trees or rocks: then click one, or drag", Of(GameActions.ClearGround)),
                new("Clear them with a brush, or an area again", Of(GameActions.SwitchBrush)),
                new("Smaller or larger brush", Of(GameActions.SmallerBrush), Of(GameActions.LargerBrush)),
                new("Clear them after the current order", add, FixedInputs.LeftClick),
                new("Pull a Cart", FixedInputs.RightClick),
                new("Deliver Cargo (once), or carry Goods in Long Combined", other, FixedInputs.RightClick)),
            new("Hero",
                new("Select your Hero", Of(GameActions.SelectHero)),
                new("Select it and center camera (double-tap)", Of(GameActions.SelectHero)),
                new("Add it to the selection", add, Of(GameActions.SelectHero)),
                new("Combat abilities", Of(GameActions.HeroFirstCombat), Of(GameActions.HeroSecondCombat)),
                new("Support ability", Of(GameActions.HeroSupport)),
                new("Cast an ability at its target", FixedInputs.LeftClick),
                new("Quick cast at the cursor (see Settings)", Of(GameActions.HeroFirstCombat), Of(GameActions.HeroSecondCombat), Of(GameActions.HeroSupport)),
                new("Put the ability back", FixedInputs.RightClick, Of(GameActions.PutBack)),
                new("Heal inside its Hero building", FixedInputs.RightClick)),
            new("Command Groups",
                new("In combat mode (switch)", Of(GameActions.BuildingMode)),
                new("Save selection as group", [attack, .. groups]),
                new("Add selection to group", [add, .. groups]),
                new("Select group", groups),
                new("Select group and center camera (double-tap)", groups)),
            new("Building",
                new("Combat or building mode", Of(GameActions.BuildingMode)),
                new("Pick a building, in building mode", buildings),
                new("With groups in the build bar: the group first", Of(GameActions.PickBuilding[0]), Of(GameActions.PickBuilding[0])),
                new("Place building", FixedInputs.LeftClick),
                new("Place and keep placing", add, FixedInputs.LeftClick),
                new("Rotate building 90°", Of(GameActions.RotatePlacement)),
                new("Put it back, or close the group", FixedInputs.RightClick, Of(GameActions.PutBack))),
            new("Production building",
                new("Queue Worker", Of(GameActions.QueueWorker)),
                new("Queue Combat unit", Of(GameActions.QueueCombatUnit)),
                new("Pause / resume production", Of(GameActions.ToggleProductionPause))),
            new("Market",
                new("Trade by keyboard / stop", Of(GameActions.MarketKeyboard)),
                new("Pick a Good", FixedInputs.Up, FixedInputs.Down),
                new("Sell / buy 1", FixedInputs.Left, FixedInputs.Right),
                new("Sell / buy 10", add, FixedInputs.Left, FixedInputs.Right),
                new("Type its automatic lines", FixedInputs.Enter),
                new("Next field of a line", FixedInputs.NextField),
                new("Bid at the auction", Of(GameActions.Bid))),
            new("Research",
                new("Pick a technology", FixedInputs.Up, FixedInputs.Down, FixedInputs.Left, FixedInputs.Right),
                new("Study it now, or stop", FixedInputs.Enter),
                new("Put it in the queue, or take it out", Of(GameActions.QueueTechnology)),
                new("Move it in the queue", add, FixedInputs.Left, FixedInputs.Right),
                new("Next Study Hall", Of(GameActions.NextHall)),
                new("Research of the next Side", Of(GameActions.NextResearchSide))),
            new("Panels",
            [
                .. HudPanelTable.All.Where(panel => panel.Action != null).Select(panel => new ControlsEntry(panel.Name, Of(panel.Action!))),
                new("Hide all, and bring it back", Of(GameActions.HideAll)),
            ]),
            new("Other",
                new("What flows on the roads (hold)", Of(GameActions.ShowFlow)),
                new("This screen", Of(GameActions.ToggleControls)),
                new("Pause menu, or close a screen", FixedInputs.Escape)),
        ];
    }

    /// <summary>"1 – 0" for digits in a row, as the keyboard has them, or each of <paramref name="labels"/>.</summary>
    private static string[] Range(string[] labels) =>
        labels.Select((label, i) => label.Length == 1 && char.IsDigit(label[0]) && label[0] - '0' == (labels[0][0] - '0' + i) % 10).All(isNext => isNext) ? [$"{labels[0]} – {labels[^1]}"] : labels;
}

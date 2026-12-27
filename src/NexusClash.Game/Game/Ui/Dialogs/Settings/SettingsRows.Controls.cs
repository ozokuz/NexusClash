using System.Collections.Generic;
using System.Linq;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>The rows of the Controls tab: the camera, quick cast, and every action with what does it.</summary>
public static partial class SettingsRows
{
    private const string CameraSection = "Camera movement";
    private const string QuickCastSection = "Quick cast";

    private static SettingRowDefinition[] Controls(GameSettings settings) =>
    [
        new SliderRow("Pan speed", settings.PanSpeed) { Section = CameraSection, Note = "By keys and screen edges. Dragging follows the mouse." },
        new SliderRow("Rotate speed", settings.RotateSpeed) { Section = CameraSection },
        new SliderRow("Zoom speed", settings.ZoomSpeed) { Section = CameraSection },
        new SwitchRow("Pan at the screen edges", settings.EdgePanning) { Section = CameraSection },
        ChoiceRow.Of("Hero abilities", settings.QuickCasts.General, NameOf) with
        {
            Section = QuickCastSection,
            Note = "Off: aim, then click. On press: cast at the cursor at once. On release: aim while the key is held."
        },
        OwnCasts(settings.QuickCasts),
        AllKeys(settings.Bindings),
        .. GameActions.All.Select(action => new BindRow(action, settings.Bindings)
        {
            Section = action.Section,
            IsDefault = () => settings.Bindings.IsDefault(action)
        })
    ];

    private static ActionRow OwnCasts(QuickCastSettings casts) => new("Single Heroes and abilities", "All as above", casts.ClearOwn)
    {
        Section = QuickCastSection,
        Note = "Each can cast in a way of its own.",
        IsEnabled = () => casts.HasOwn,
        IsDefault = () => !casts.HasOwn,
        Reset = casts.ClearOwn,
        Details = [.. QuickCastSettings.HeroesOf(UnitCatalog.Default).Select(hero => OwnCast(casts, hero.Hero, null) with
        {
            Icon = hero.Hero.Icon,
            Details = [.. hero.Slots.Select(slot => OwnCast(casts, hero.Hero, slot))]
        })]
    };

    /// <summary>The way of a whole Hero, or of its ability in <paramref name="slot"/>: that of the one above it, or its own.</summary>
    private static ChoiceRow OwnCast(QuickCastSettings casts, UnitDefinition hero, AbilitySlot? slot)
    {
        IReadOnlyList<QuickCast> own = casts.General.Choices;
        string Above() => slot == null ? $"From general ({NameOf(casts.General.Value)})" : $"From the Hero ({NameOf(casts.For(hero))})";
        return new ChoiceRow(
            slot is AbilitySlot its ? hero.AbilityIn(its)!.DisplayName : hero.DisplayName,
            null,
            () => [Above(), .. own.Select(NameOf)],
            () => casts.OwnOf(hero, slot) is QuickCast value ? own.ToList().IndexOf(value) + 1 : 0,
            index => casts.SetOwn(hero, slot, index == 0 ? null : own[index - 1]))
        {
            Icon = slot is AbilitySlot of ? hero.AbilityIn(of)!.Icon : null,
            Note = slot is AbilitySlot at ? GameActions.OfAbility(at)?.Name ?? string.Empty : string.Empty,
            IsDefault = () => casts.OwnOf(hero, slot) == null,
            Reset = () => casts.SetOwn(hero, slot, null)
        };
    }

    private static ActionRow AllKeys(ControlBindings bindings) => new("All keys and buttons", "Reset all", bindings.ResetAll)
    {
        Section = "Keys and buttons",
        Note = "Click a key to change it. A right-click or Delete takes one away.",
        IsEnabled = () => !GameActions.All.All(bindings.IsDefault),
        IsDefault = () => GameActions.All.All(bindings.IsDefault),
        Reset = bindings.ResetAll
    };

    private static string NameOf(QuickCast cast) => cast switch
    {
        QuickCast.OnPress => "On press",
        QuickCast.OnRelease => "On release",
        _ => "Off"
    };
}

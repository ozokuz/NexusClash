using System.Collections.Generic;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Ui.World;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>Every row of the Settings screen: what it is called and what it sets. A new setting needs a line here and one in <see cref="GameSettings"/>.</summary>
public static partial class SettingsRows
{
    /// <summary>The rows of <paramref name="tab"/> from top to bottom.</summary>
    public static IReadOnlyList<SettingRowDefinition> Of(SettingsTab tab, GameSettings settings) => tab switch
    {
        SettingsTab.Video => Video(settings),
        SettingsTab.Audio => Audio(settings),
        SettingsTab.Controls => Controls(settings),
        SettingsTab.Game => Game(settings),
        _ => []
    };

    private static SettingRowDefinition[] Video(GameSettings settings) =>
    [
        ChoiceRow.Of("Window mode", settings.WindowMode, NameOf),
        ChoiceRow.Of("Resolution", settings.Resolution, size => $"{size.X} × {size.Y}", GameSettings.ResolutionsOnScreen) with
        {
            Note = "The size of the window. Fullscreen fills the screen.",
            IsEnabled = () => settings.WindowMode.Value == GameWindowMode.Windowed
        },
        ChoiceRow.Of("FPS limit", settings.FpsLimit, limit => limit == 0 ? "None" : $"{limit}"),
        new SwitchRow("Vsync", settings.Vsync) { Note = "No torn pictures, for a little more delay." },
        ChoiceRow.Of("Quality", settings.Quality, quality => quality.ToString()) with { Note = "Glow, soft shade in corners, shadows, and how much grows on the land." },
        ChoiceRow.Of("Shadows", settings.Shadows, choice => choice == ShadowQuality.FromQuality ? $"From quality ({FromQuality(settings)})" : choice.ToString()),
        ChoiceRow.Of("Anti-aliasing", settings.AntiAliasing, NameOf) with { Note = "Smooths edges. FXAA costs least, MSAA is sharper." },
        new SliderRow("Render scale", settings.RenderScale) { Note = "Under 100% is faster, over 100% is sharper. The UI stays sharp." }
    ];

    private static SettingRowDefinition[] Audio(GameSettings settings) =>
    [
        new SliderRow("Master", settings.MasterVolume) { Step = 1, Sample = AudioCue.UiClick },
        new SliderRow("Music", settings.MusicVolume) { Step = 1, Note = "There is no music yet." },
        new SliderRow("Effects", settings.EffectsVolume) { Step = 1, Sample = AudioCue.Hit, Note = "What happens on the Map." },
        new SliderRow("Interface", settings.InterfaceVolume) { Step = 1, Sample = AudioCue.UiClick, Note = "Clicks, warnings and news." },
        new SwitchRow("Mute in the background", settings.MuteInBackground) { Note = "Silent while you use another window." }
    ];

    private static SettingRowDefinition[] Game(GameSettings settings) =>
    [
        new LookRowDefinition("Look", settings.Look) { Note = "Colours and frames of everything but the Map." },
        new SliderRow("UI scale", settings.UiScale) { WaitsForRelease = true },
        ChoiceRow.Of("Side colours", settings.SideColours, colours => colours == SideColours.Standard ? "Standard" : "Colour-blind") with
        {
            Note = "Colour-blind: the Sides differ in brightness, too.",
            ShowsSideColours = true
        },
        ChoiceRow.Of("Health bars", settings.HealthBars, NameOf) with { Note = "What you select always has one." },
        new ActionRow("Panels in a match", "Reset the layout", settings.ResetPanels)
        {
            Note = "Puts all of them back where they were at first, in every mode.",
            IsEnabled = () => settings.HasPanelLayout
        },
        new SwitchRow("Hints", settings.Hints) { Note = "Explain something the first time it happens to you." },
        new ActionRow("Hints you have seen", "Show again", settings.ForgetHints) { IsEnabled = () => settings.HasSeenAnyHint }
    ];

    private static ShadowQuality FromQuality(GameSettings settings) => settings.ShadowsOf(ShadowQuality.FromQuality);

    private static string NameOf(GameWindowMode mode) => mode switch
    {
        GameWindowMode.Borderless => "Borderless fullscreen",
        GameWindowMode.Exclusive => "Exclusive fullscreen",
        _ => "Windowed"
    };

    private static string NameOf(AntiAliasing choice) => choice switch
    {
        AntiAliasing.Fxaa => "FXAA",
        AntiAliasing.Msaa2 => "MSAA 2×",
        AntiAliasing.Msaa4 => "MSAA 4×",
        AntiAliasing.Msaa8 => "MSAA 8×",
        _ => "Off"
    };

    private static string NameOf(HealthBarRule rule) => rule switch
    {
        HealthBarRule.Always => "Always",
        HealthBarRule.WhenDamaged => "When damaged",
        _ => "When selected"
    };
}

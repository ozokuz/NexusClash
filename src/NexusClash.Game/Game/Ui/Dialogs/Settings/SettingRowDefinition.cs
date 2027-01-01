using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Player;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>What one row of the Settings screen sets, and in which words. <see cref="SettingRow"/> draws it.</summary>
public abstract record SettingRowDefinition(string Label, GameSetting? Setting)
{
    /// <summary>A line under the label; empty for none.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>The heading it stands under with those before and after it that have the same; empty for none.</summary>
    public string Section { get; init; } = string.Empty;

    public Texture2D? Icon { get; init; }

    /// <summary>Rows that fold open under it.</summary>
    public IReadOnlyList<SettingRowDefinition> Details { get; init; } = [];

    /// <summary>Whether the setting does anything now.</summary>
    public Func<bool> IsEnabled { get; init; } = () => true;

    /// <summary>Whether it is as if the player never touched it.</summary>
    public Func<bool> IsDefault { get; init; } = () => Setting?.IsDefault ?? true;

    /// <summary>Back to the default.</summary>
    public Action Reset { get; init; } = () => Setting?.Reset();

    /// <summary>Whether a player who types <paramref name="text"/> looks for this. One letter is a key, as it is in half of all names.</summary>
    public virtual bool IsFoundBy(string text) =>
        text.Length > 1 && (Label.Contains(text, StringComparison.CurrentCultureIgnoreCase) || Section.Contains(text, StringComparison.CurrentCultureIgnoreCase));
}

/// <summary>A slider in percent.</summary>
public sealed record SliderRow(string Label, NumberSetting Number) : SettingRowDefinition(Label, Number)
{
    public int Step { get; init; } = 5;

    /// <summary>Waits until the mouse lets go: the slider itself moves when this changes.</summary>
    public bool WaitsForRelease { get; init; }

    /// <summary>Something to hear the new value with.</summary>
    public AudioCue? Sample { get; init; }
}

/// <summary>On or off.</summary>
public sealed record SwitchRow(string Label, SwitchSetting Switch) : SettingRowDefinition(Label, Switch);

/// <summary>A list to pick from.</summary>
/// <param name="Options">What it offers now, in words.</param>
/// <param name="Picked">Which of them is set.</param>
/// <param name="Pick">Sets one.</param>
public sealed record ChoiceRow(string Label, GameSetting? Setting, Func<IReadOnlyList<string>> Options, Func<int> Picked, Action<int> Pick) : SettingRowDefinition(Label, Setting)
{
    /// <summary>Whether the colours of the Sides show beside it.</summary>
    public bool ShowsSideColours { get; init; }

    /// <param name="offered">Which of the setting's choices to show; null for all.</param>
    public static ChoiceRow Of<[MustBeVariant] T>(string label, ChoiceSetting<T> setting, Func<T, string> name, Func<IReadOnlyList<T>>? offered = null) where T : notnull
    {
        // One set on another screen stays in the list, so that what is set always shows.
        T[] Offered() => [.. setting.Choices.Where(choice => offered?.Invoke().Contains(choice) != false || choice.Equals(setting.Value))];
        return new ChoiceRow(label, setting, () => [.. Offered().Select(name)], () => Array.IndexOf(Offered(), setting.Value), index => setting.Value = Offered()[index]);
    }
}

/// <summary>How the whole UI looks. <see cref="LookRow"/> draws it.</summary>
public sealed record LookRowDefinition(string Label, ChoiceSetting<string> Look) : SettingRowDefinition(Label, Look);

/// <summary>A button that does something once.</summary>
public sealed record ActionRow(string Label, string Button, Action Press) : SettingRowDefinition(Label, null);

/// <summary>What does an action of the player. <see cref="BindingRow"/> draws it.</summary>
public sealed record BindRow(GameAction Action, ControlBindings Bindings) : SettingRowDefinition(Action.Name, null)
{
    public override bool IsFoundBy(string text) =>
        base.IsFoundBy(text) || Bindings.Of(Action).Any(binding => text.Length > 1
            ? binding.Label.StartsWith(text, StringComparison.CurrentCultureIgnoreCase)
            : binding.Label.Equals(text, StringComparison.CurrentCultureIgnoreCase));
}

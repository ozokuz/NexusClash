using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>A row on a <see cref="SettingsPage"/>, of whatever kind: what the page needs to show it and to lead the keyboard through it.</summary>
public abstract partial class SettingsLine : PanelContainer
{
    public abstract string LabelText { get; }

    /// <summary>Where the keyboard comes in from the rows above and below.</summary>
    public abstract Control Control { get; }

    /// <summary>All that the keyboard can stop at now, from left to right; empty when there is nothing to do here.</summary>
    public abstract IReadOnlyList<Control> Stops { get; }

    /// <summary>Shows what is set now.</summary>
    public abstract void Refresh();

    /// <summary>Marks the row while the keyboard is on it.</summary>
    protected void ShowMark(bool isMarked) => ThemeTypeVariation = isMarked ? UiStyles.SettingsRowMarked : UiStyles.ListRow;
}

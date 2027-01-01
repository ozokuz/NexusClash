using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>
/// The rows of one tab of the Settings screen, under their headings. Rows with details fold open, a search leaves only what it finds, and the keyboard is led
/// from one row to the next. Rows are made once they show, and those below the first screenful over the next frames: all at once they would take a third of a second.
/// </summary>
public sealed partial class SettingsPage : VBoxContainer
{
    private const string HeadingScene = "res://Game/Ui/Dialogs/Settings/settings_heading.tscn";
    private const int PageStep = 6;
    private const int RowsAtOnce = 10;
    private const int RowsEachFrame = 4;

    private readonly List<Entry> _entries = [];
    private Action<Action> _change = null!;
    private BindingPrompt _prompt = null!;
    private string _search = string.Empty;

    /// <summary>Raised when other rows show than before.</summary>
    public event Action? Arranged;

    /// <summary>Every row that has shown so far, from top to bottom, without waiting for any.</summary>
    public IReadOnlyList<SettingsLine> Lines
    {
        get
        {
            MakeRows(_entries.Count);
            return [.. _entries.Select(entry => entry.Line).OfType<SettingsLine>()];
        }
    }

    /// <summary>The rows that show now, from top to bottom, without waiting for any.</summary>
    public IReadOnlyList<SettingsLine> ShownLines
    {
        get
        {
            MakeRows(_entries.Count);
            return [.. MadeAndShown];
        }
    }

    /// <summary>Whether the search finds nothing.</summary>
    public bool IsEmpty => !_entries.Any(entry => entry.IsShown);

    public bool IsFilled => _entries.Count > 0;

    /// <summary>Whether all is as the player found it.</summary>
    public bool IsDefault => _entries.All(entry => entry.Definition.IsDefault());

    /// <summary>What the player looks for; everything shows when it is empty.</summary>
    public string Search
    {
        get => _search;
        set
        {
            _search = value.Trim();
            Arrange();
        }
    }

    private IEnumerable<SettingsLine> MadeAndShown => _entries.Where(entry => entry.IsShown).Select(entry => entry.Line).OfType<SettingsLine>();

    public override void _Process(double delta) => MakeRows(RowsEachFrame);

    /// <param name="change">Runs each change the player makes.</param>
    /// <param name="prompt">Changes keys.</param>
    public void Fill(IReadOnlyList<SettingRowDefinition> definitions, Action<Action> change, BindingPrompt prompt)
    {
        _change = change;
        _prompt = prompt;
        foreach (SettingRowDefinition definition in definitions)
        {
            Add(definition, null);
        }

        Arrange();
    }

    /// <summary>Shows what is set now.</summary>
    public void Refresh()
    {
        foreach (SettingsLine line in MadeAndShown)
        {
            line.Refresh();
        }
    }

    public void Reset()
    {
        foreach (Entry entry in _entries)
        {
            entry.Definition.Reset();
        }
    }

    /// <summary>Leads the arrows from <paramref name="above"/> through the rows to <paramref name="below"/>. Gives the last stop before that.</summary>
    public Control LinkFocus(Control above, Control below)
    {
        SettingsLine[] lines = [.. MadeAndShown.Where(line => line.Stops.Count > 0)];
        for (int i = 0; i < lines.Length; i++)
        {
            Control before = i == 0 ? above : lines[i - 1].Control;
            Control after = i == lines.Length - 1 ? below : lines[i + 1].Control;
            IReadOnlyList<Control> stops = lines[i].Stops;
            for (int j = 0; j < stops.Count; j++)
            {
                Lead(stops[j], Side.Top, before);
                Lead(stops[j], Side.Bottom, after);
                Lead(stops[j], Side.Left, stops[Mathf.Max(j - 1, 0)]);
                Lead(stops[j], Side.Right, stops[Mathf.Min(j + 1, stops.Count - 1)]);
            }
        }

        Lead(above, Side.Bottom, lines.Length > 0 ? lines[0].Control : below);
        Control last = lines.Length > 0 ? lines[^1].Control : above;
        Lead(below, Side.Top, last);
        return last;
    }

    /// <summary>The row that <paramref name="control"/> is on; null when it is on none.</summary>
    public SettingsLine? RowWith(Control control) => MadeAndShown.FirstOrDefault(line => line.IsAncestorOf(control));

    /// <summary>Takes the keyboard some rows down, or up when <paramref name="direction"/> is -1. False when it is on none of them.</summary>
    public bool TurnPage(int direction)
    {
        SettingsLine[] lines = [.. MadeAndShown.Where(line => line.Stops.Count > 0)];
        int at = Array.FindIndex(lines, line => line.Stops.Any(stop => stop.HasFocus()));
        if (at >= 0)
        {
            lines[Mathf.Clamp(at + (direction * PageStep), 0, lines.Length - 1)].Control.GrabFocus();
        }

        return at >= 0;
    }

    public static void Lead(Control from, Side side, Control to) => from.SetFocusNeighbor(side, from.GetPathTo(to));

    private void Add(SettingRowDefinition definition, Entry? parent)
    {
        Entry entry = new(definition, parent);
        string section = parent == null ? definition.Section : string.Empty;
        if (section.Length > 0)
        {
            Entry? before = _entries.LastOrDefault(other => other.Parent == null);
            entry.Heading = before?.Definition.Section == section ? before.Heading : AddHeading(section);
        }

        _entries.Add(entry);
        foreach (SettingRowDefinition detail in definition.Details)
        {
            Add(detail, entry);
        }
    }

    private Label AddHeading(string section)
    {
        Label heading = UiKit.InstantiateScene<Label>(HeadingScene);
        heading.Text = section;
        AddChild(heading);
        return heading;
    }

    /// <summary>Shows what the search and the folds leave, in order.</summary>
    private void Arrange()
    {
        foreach (Entry entry in _entries)
        {
            entry.IsFound = _search.Length == 0 || entry.Definition.IsFoundBy(_search);
            entry.IsShown = entry.Parent is not Entry parent ? entry.IsFound : parent.IsShown && parent.IsUnfolded && (entry.IsFound || parent.IsFound);
            for (Entry? above = _search.Length > 0 && entry.IsFound ? entry : null; above != null; above = above.Parent)
            {
                above.IsShown = true;
            }
        }

        PlaceRows(RowsAtOnce);
        Refresh();
    }

    /// <summary>Makes up to <paramref name="most"/> of the rows that show but are still to be made.</summary>
    private void MakeRows(int most)
    {
        if (_entries.Any(entry => entry.IsToBeMade))
        {
            PlaceRows(most);
        }
        else
        {
            SetProcess(false);
        }
    }

    /// <summary>Puts the rows that show under their headings, after making up to <paramref name="mostNew"/> that are missing.</summary>
    private void PlaceRows(int mostNew)
    {
        foreach (Entry entry in _entries.Where(entry => entry.IsToBeMade).Take(mostNew).ToList())
        {
            entry.Line = Make(entry);
        }

        foreach (IGrouping<Label, Entry> group in _entries.Where(entry => entry.Heading != null).GroupBy(entry => entry.Heading!))
        {
            group.Key.Visible = group.Any(entry => entry.IsShown && entry.Line != null);
        }

        int next = 0;
        Label? heading = null;
        foreach (Entry entry in _entries)
        {
            if (entry.Heading != null && entry.Heading != heading)
            {
                heading = entry.Heading;
                MoveChild(heading, next++);
            }

            if (entry.Line is SettingsLine line)
            {
                MoveChild(line, next++);
                line.Visible = entry.IsShown;
            }
        }

        SetProcess(_entries.Any(entry => entry.IsToBeMade));
        Arranged?.Invoke();
    }

    private SettingsLine Make(Entry entry)
    {
        if (entry.Definition is BindRow action)
        {
            BindingRow keys = UiKit.InstantiateScene<BindingRow>(BindingRow.ScenePath);
            AddChild(keys);
            keys.Bind(action, _prompt);
            return keys;
        }

        if (entry.Definition is LookRowDefinition look)
        {
            LookRow looks = UiKit.InstantiateScene<LookRow>(LookRow.ScenePath);
            AddChild(looks);
            looks.Bind(look, _change);
            return looks;
        }

        SettingRow row = UiKit.InstantiateScene<SettingRow>(SettingRow.ScenePath);
        AddChild(row);
        row.Bind(entry.Definition, _change, entry.Depth);
        row.FoldPressed += () =>
        {
            entry.IsUnfolded = !entry.IsUnfolded;
            row.ShowFold(entry.IsUnfolded);
            Arrange();
        };
        return row;
    }

    /// <summary>A row that shows or could.</summary>
    private sealed class Entry(SettingRowDefinition definition, Entry? parent)
    {
        public SettingRowDefinition Definition { get; } = definition;
        public Entry? Parent { get; } = parent;
        public int Depth { get; } = parent == null ? 0 : parent.Depth + 1;
        public Label? Heading { get; set; }
        public SettingsLine? Line { get; set; }
        public bool IsUnfolded { get; set; }
        public bool IsFound { get; set; }
        public bool IsShown { get; set; }
        public bool IsToBeMade => IsShown && Line == null;
    }
}

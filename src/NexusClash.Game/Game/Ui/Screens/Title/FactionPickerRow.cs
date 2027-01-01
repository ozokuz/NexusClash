using System;
using Godot;
using NexusClash.Factions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// One Faction in the <see cref="FactionPickerView"/>, authored in faction_picker_row.tscn: its name,
/// people and Heroes on one line and its Rule below. It never takes the focus, which stays in the
/// picker's search field; the picker marks the row that Enter would pick.
/// </summary>
public sealed partial class FactionPickerRow : PanelContainer
{
    [Export] private Label _name = null!;
    [Export] private Label _people = null!;
    [Export] private Label _heroes = null!;
    [Export] private Label _rule = null!;
    [Export] private Label _current = null!;

    private bool _hovered;

    /// <summary>Raised when the player clicks the row.</summary>
    public event Action<FactionPickerRow>? Clicked;

    public Label NameLabel => _name;
    public Label PeopleLabel => _people;
    public Label HeroesLabel => _heroes;
    public Label RuleLabel => _rule;
    /// <summary>Says that the Seat plays this Faction now; hidden on the other rows.</summary>
    public Label CurrentLabel => _current;
    /// <summary>True while Enter would pick this row.</summary>
    public bool IsMarked { get; private set; }

    /// <summary>Shows <paramref name="faction"/>, noting whether it is the Seat's <paramref name="current"/> one.</summary>
    public void Display(FactionDefinition faction, bool current)
    {
        ArgumentNullException.ThrowIfNull(faction);
        _name.Text = faction.DisplayName;
        _people.Text = faction.People;
        _heroes.Text = string.Join("  ·  ", faction.Heroes);
        _rule.Text = faction.Rule;
        _current.Visible = current;
    }

    public void SetMarked(bool marked)
    {
        IsMarked = marked;
        RefreshStyle();
    }

    /// <summary>
    /// True when every word of <paramref name="search"/> occurs in the name, people, Heroes or Rule,
    /// whatever its case.
    /// </summary>
    public bool Matches(string search)
    {
        ArgumentNullException.ThrowIfNull(search);
        string text = $"{_name.Text}\n{_people.Text}\n{_heroes.Text}\n{_rule.Text}";
        foreach (string word in search.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!text.Contains(word, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            AcceptEvent();
            Clicked?.Invoke(this);
        }
    }

    private void OnMouseEntered() => SetHovered(true);

    private void OnMouseExited() => SetHovered(false);

    private void SetHovered(bool hovered)
    {
        _hovered = hovered;
        RefreshStyle();
    }

    private void RefreshStyle()
    {
        ThemeTypeVariation = IsMarked ? UiStyles.ListRowMarked : _hovered ? UiStyles.ListRowHover : UiStyles.ListRow;
        _name.ThemeTypeVariation = IsMarked ? UiStyles.ListRowNameLabel : UiTextStyle.SettingsValue.Variation;
        _people.ThemeTypeVariation = _heroes.ThemeTypeVariation = IsMarked ? UiStyles.ListRowNoteLabel : UiTextStyle.SmallMuted.Variation;
        _current.ThemeTypeVariation = IsMarked ? UiStyles.ListRowCurrentLabel : UiTextStyle.SmallBoldAmber.Variation;
        _rule.ThemeTypeVariation = IsMarked ? UiStyles.ListRowTextLabel : UiTextStyle.Body.Variation;
    }
}

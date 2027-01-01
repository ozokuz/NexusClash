using System;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Dialogs.Settings;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Stages what shows the look of the UI best: every control of the kit in each of its states at once, side by side over a match, and Settings opened in a match.
/// A state that needs the mouse or the keyboard is shown by drawing the control with the StyleBox of that state.
/// </summary>
internal static class UiStatesStaging
{
    public const string StatesShot = "ui_states";
    public const string SettingsShot = "ui_settings_in_match";

    /// <summary>Settings with a list open over the switches.</summary>
    public const string OpenListShot = "ui_settings_open_list";

    /// <summary>The page of Settings with the keys of every action.</summary>
    public const string KeysShot = "ui_settings_keys";

    /// <summary>The page of Settings with the choice of a look.</summary>
    public const string LookShot = "ui_settings_look";

    /// <summary>The build bar in building mode, with a card of each kind: one to pay for, some too dear, some not to be had yet, one under the mouse and one being placed.</summary>
    public const string BuildBarShot = "hud_build_bar_states";

    public static readonly string[] Shots = [StatesShot, SettingsShot, OpenListShot, KeysShot, LookShot, BuildBarShot];

    /// <summary>How far down the page of the keys the first of them come.</summary>
    private const int FirstKeys = 420;

    private const int LabelWidth = 110;
    private const int CellWidth = 148;
    private const int CellHeight = 34;
    private const int CanvasLayer = 60;
    private const float KnobMargin = 4f;
    private const float KnobSide = 18f;
    private const float SwitchWidth = 46f;

    private static readonly (string Name, string StyleBox)[] _states =
        [("Normal", "normal"), ("Under the mouse", "hover"), ("Pressed", "pressed"), ("Disabled", "disabled"), ("Keyboard focus", "focus"), ("Selected, on or open", "normal")];

    public static void ChooseMatch(string shotId)
    {
        if (shotId == BuildBarShot)
        {
            SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default, new DefinitionId("short_economy")));
        }
    }

    public static Vector3 Stage(ArenaBuildResult arena, string shotId)
    {
        if (shotId == BuildBarShot)
        {
            MatchStaging.SetGoods(arena.MatchController, SideId.Cyan, StagedGoods.Of(70, 26, 0, 0, 0));
        }

        return arena.PlayerHq.GlobalPosition;
    }

    public static void Settle(NavSceneRoot navRoot, string shotId)
    {
        if (shotId is SettingsShot or OpenListShot or KeysShot or LookShot)
        {
            var settings = SettingsPanel.Ensure(navRoot);
            settings.Open();
            settings.TabButton(shotId switch
            {
                SettingsShot => SettingsTab.Audio,
                KeysShot => SettingsTab.Controls,
                LookShot => SettingsTab.Game,
                _ => SettingsTab.Video
            }).InvokeClick();
            if (shotId == OpenListShot)
            {
                OptionButton choice = settings.RowsOf(SettingsTab.Video)[0].Choice;
                // A frame later the page has its layout.
                navRoot.GetTree().Connect(SceneTree.SignalName.ProcessFrame, Callable.From(() => OpenListOf(choice)), (uint)GodotObject.ConnectFlags.OneShot);
            }
            else if (shotId == KeysShot)
            {
                navRoot.GetTree().Connect(SceneTree.SignalName.ProcessFrame, Callable.From(() => settings.Scroll.ScrollVertical = FirstKeys), (uint)GodotObject.ConnectFlags.OneShot);
            }

            return;
        }

        if (shotId == BuildBarShot)
        {
            BuildBarView bar = navRoot.Hud!.BuildBar;
            navRoot.Hud.RefreshBuildMenuVisuals();
            navRoot.PlayerInput.ToggleBuildingMode();
            bar.Tabs[0].InvokeClick();
            bar.CardFor(new DefinitionId("warehouse"))!.Button.InvokeClick();
            UiButton hovered = bar.Cards.Last(card => card.Button.Visible).Button;
            hovered.AddThemeStyleboxOverride("normal", hovered.GetThemeStylebox("hover"));
            return;
        }

        ShowStates(navRoot);
    }

    private static void ShowStates(Node parent)
    {
        CanvasLayer canvas = UiKit.Canvas(parent, "UiStates", CanvasLayer);
        var centre = new CenterContainer();
        canvas.AddChild(centre);
        UiKit.FillParent(centre);
        var panel = new PanelContainer { ThemeTypeVariation = UiStyles.CardPanel };
        centre.AddChild(panel);
        var margin = new MarginContainer();
        foreach (string side in (string[])["left", "right", "top", "bottom"])
        {
            margin.AddThemeConstantOverride("margin_" + side, 18);
        }

        panel.AddChild(margin);
        var column = new VBoxContainer();
        margin.AddChild(column);
        UiKit.Label(column, "Title", "Every control in each state", UiTextStyle.Heading2);
        var grid = new GridContainer { Columns = _states.Length + 1 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 7);
        column.AddChild(grid);
        Name(grid, string.Empty);
        foreach ((string name, _) in _states)
        {
            UiKit.Label(grid, "State", name, UiTextStyle.SmallMuted);
        }

        Buttons(grid, "Button", "Deliver", UiStyles.Button, UiStyles.ChoiceSelectedButton);
        Buttons(grid, "Main button", "Play", UiStyles.PrimaryButton, null);
        Buttons(grid, "Danger", "Demolish", UiStyles.DangerButton, null);
        Buttons(grid, "HUD button", "Panel", UiStyles.PanelButton, UiStyles.PanelOpenButton);
        Buttons(grid, "Tab", "Industry", UiStyles.SegmentButton, UiStyles.SegmentSelectedButton);
        Buttons(grid, "Selected tab", "Industry", UiStyles.SegmentSelectedButton, null);
        Buttons(grid, "In the build bar", "Industry", UiStyles.BuildTabSelectedButton, null);
        Buttons(grid, "Build card", "Card", UiStyles.BuildCardButton, UiStyles.BuildCardActiveButton);
        Buttons(grid, "Table row", "Planks", UiStyles.MarketRowButton, UiStyles.MarketRowSelectedButton);
        Row(grid, "List row", state => ListRow(state.Name));
        Row(grid, "Switch", state => Switch(state.StyleBox, isOn: false, state.Name));
        Row(grid, "Switch, on", state => Switch(state.StyleBox, isOn: true, state.Name));
        Row(grid, "Slider", state => Slider(state.StyleBox, state == _states[^1]));
        Row(grid, "Dropdown", state => Dropdown(state.StyleBox, state == _states[^1]));
        Row(grid, "Field", state => Field(state.StyleBox, state == _states[^1]));
    }

    private static void Name(Node grid, string text)
    {
        Label label = UiKit.Label(grid, "Name", text, UiTextStyle.SmallBold);
        label.CustomMinimumSize = new Vector2(LabelWidth, 0f);
        label.VerticalAlignment = VerticalAlignment.Center;
    }

    private static void Row(Node grid, string name, Func<(string Name, string StyleBox), Control?> cell)
    {
        Name(grid, name);
        foreach ((string Name, string StyleBox) state in _states)
        {
            Control control = cell(state) ?? new Control();
            control.CustomMinimumSize = new Vector2(CellWidth, Mathf.Max(control.CustomMinimumSize.Y, CellHeight));
            grid.AddChild(control);
        }
    }

    private static void Buttons(Node grid, string name, string text, string variation, string? selected) => Row(grid, name, state =>
    {
        bool isSelected = state == _states[^1];
        if (isSelected && selected == null)
        {
            return null;
        }

        UiButton button = UiKit.InstantiateScene<UiButton>("res://Game/Ui/Kit/ui_button.tscn");
        button.Configure(text, new UiButtonOptions { Variation = isSelected ? selected! : variation, Height = CellHeight, TextStyle = UiTextStyle.ButtonSmall }, onClick: null);
        Show(button, state.StyleBox);
        return button;
    });

    private static PanelContainer? ListRow(string state)
    {
        string? variation = state switch
        {
            "Normal" => UiStyles.ListRow,
            "Under the mouse" => UiStyles.ListRowHover,
            "Selected, on or open" => UiStyles.ListRowMarked,
            _ => null
        };
        if (variation == null)
        {
            return null;
        }

        var row = new PanelContainer { ThemeTypeVariation = variation };
        Label name = UiKit.Label(row, "Label", "Gorrakai", UiTextStyle.SmallBold);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.ThemeTypeVariation = variation == UiStyles.ListRowMarked ? UiStyles.ListRowNameLabel : name.ThemeTypeVariation;
        return row;
    }

    private static Control? Switch(string styleBox, bool isOn, string state)
    {
        if (state == _states[^1].Name)
        {
            return null;
        }

        var cell = new Control();
        var toggle = new Button { ThemeTypeVariation = isOn ? UiStyles.ToggleOnButton : UiStyles.ToggleButton, Size = new Vector2(SwitchWidth, KnobSide + (2f * KnobMargin)), Position = new Vector2(0f, KnobMargin) };
        cell.AddChild(toggle);
        Show(toggle, styleBox);
        toggle.AddChild(new Panel
        {
            ThemeTypeVariation = styleBox == "disabled" ? UiStyles.ToggleKnobDisabled : isOn ? UiStyles.ToggleKnobOn : UiStyles.ToggleKnob,
            Size = new Vector2(KnobSide, KnobSide),
            Position = new Vector2(isOn ? SwitchWidth - KnobSide - KnobMargin : KnobMargin, KnobMargin)
        });
        return cell;
    }

    private static UiSlider? Slider(string styleBox, bool isSelected)
    {
        if (styleBox == "pressed" || isSelected)
        {
            return null;
        }

        var slider = new UiSlider { Value = 62d, Editable = styleBox != "disabled", SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        slider.Ready += () =>
        {
            if (styleBox == "hover")
            {
                slider.AddThemeIconOverride("grabber", slider.GetThemeIcon("grabber_highlight"));
                slider.AddThemeStyleboxOverride("grabber_area", slider.GetThemeStylebox("grabber_area_highlight"));
            }
            else if (styleBox == "focus")
            {
                slider.GrabFocus();
            }
        };
        return slider;
    }

    private static OptionButton? Dropdown(string styleBox, bool isSelected)
    {
        var dropdown = new OptionButton { ThemeTypeVariation = UiStyles.SettingsDropdown };
        dropdown.AddItem("High");
        // Its list is open in the last column.
        Show(dropdown, isSelected ? "pressed" : styleBox);
        return dropdown;
    }

    private static LineEdit? Field(string styleBox, bool isSelected)
    {
        if (styleBox is "hover" or "pressed" || isSelected)
        {
            return null;
        }

        var field = new LineEdit { ThemeTypeVariation = UiStyles.LineEdit, PlaceholderText = "Search", Editable = styleBox != "disabled" };
        Show(field, styleBox);
        return field;
    }

    /// <summary>Draws <paramref name="control"/> with the StyleBox that a state gives it, once it has its theme.</summary>
    private static void Show(Control control, string styleBox) => control.Ready += () =>
    {
        if (styleBox == "focus")
        {
            AddFocus(control);
        }
        else if (control is BaseButton button && styleBox == "disabled")
        {
            button.Disabled = true;
        }
        else if (control is BaseButton && styleBox != "normal")
        {
            control.AddThemeStyleboxOverride("normal", control.GetThemeStylebox(styleBox));
        }
    };

    /// <summary>Godot opens a list where its button is in the window, and these pictures are taken of a viewport of their own.</summary>
    private static void OpenListOf(OptionButton choice)
    {
        choice.ShowPopup();
        choice.SetPressedNoSignal(true);
        PopupMenu list = choice.GetPopup();
        list.Position = (Vector2I)(choice.GlobalPosition + new Vector2(0f, choice.Size.Y));
        list.Size = new Vector2I((int)choice.Size.X, list.Size.Y);
    }

    /// <summary>Only one control, the slider, has the keyboard, so the others are given what it would draw.</summary>
    private static void AddFocus(Control control)
    {
        var focus = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
        focus.AddThemeStyleboxOverride("panel", control.GetThemeStylebox("focus"));
        control.AddChild(focus);
        UiKit.FillParent(focus);
    }
}

using System;
using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Player;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.InputMode;

/// <summary>
/// The switch on top of the build bar, authored in input_mode.tscn: whether the player is in combat or in building mode, in words, and what the number keys do there.
/// Clicking it does what its key does.
/// </summary>
public sealed partial class InputModeView : Node
{
    /// <summary>How far it stands above what is below it.</summary>
    public const float Gap = 6f;

    [Export] private UiButton _button = null!;
    [Export] private Control _row = null!;
    [Export] private UiHotkeyBadge _key = null!;
    [Export] private Label _mode = null!;
    [Export] private Label _numbers = null!;

    private readonly ControlBindings _bindings = ControlBindings.Current;
    private HumanPlayerInput? _input;
    private Func<BuildMenu>? _menu;

    public UiButton Button => _button;

    public string ModeText => _mode.Text;

    /// <summary>What it says of the number keys, such as "1 – 0 Command groups"; empty where they have no keys.</summary>
    public string NumbersText => _numbers.Text;

    public override void _EnterTree() => _bindings.Changed += Refresh;

    public override void _ExitTree() => _bindings.Changed -= Refresh;

    public override void _Ready() => _key.ShowAction(GameActions.BuildingMode);

    /// <summary>Shows the mode of <paramref name="input"/>, whose Side places the buildings of <paramref name="menu"/>.</summary>
    public void Bind(HumanPlayerInput? input, Func<BuildMenu> menu)
    {
        (_input, _menu) = (input, menu);
        UiKit.AddTooltip(_button, () => new TooltipContent
        {
            Title = "Combat and building mode",
            Hotkey = _bindings.Label(GameActions.BuildingMode),
            Body = "Says what the number keys do: select your Command groups, or pick from the build bar. Everything else works the same in both.",
        });
        Refresh();
    }

    public void Refresh()
    {
        if (_input == null || !IsInstanceValid(_input) || _menu == null)
        {
            return;
        }

        BuildKeys keys = _input.BuildKeys;
        UiKit.SetText(_mode, keys.IsBuilding ? "Building mode" : "Combat mode");
        UiKit.SetText(_numbers, _input.ChoosingAbility != null ? NumbersFor(GameActions.OfChoice(1), GameActions.OfChoice(_input.OfferedChoiceNames.Count), "ability choice")
            : keys.IsBuilding ? OfBuildBar(_menu(), keys.OpenPage)
            : NumbersFor(GameActions.CommandGroups[1], GameActions.CommandGroups[0], "Command groups"));
        UiKit.SetActive(_numbers, _numbers.Text.Length > 0);
        _mode.ThemeTypeVariation = (keys.IsBuilding ? UiTextStyle.SmallBoldOnAccent : UiTextStyle.SmallBold).Variation;
        _numbers.ThemeTypeVariation = (keys.IsBuilding ? UiTextStyle.SmallBoldOnAccent : UiTextStyle.SmallMuted).Variation;
        _button.ThemeTypeVariation = keys.IsBuilding ? UiStyles.SegmentSelectedButton : UiStyles.PanelButton;
        Fit();
    }

    /// <summary>Stands on top of <paramref name="below"/>, with its left end at <paramref name="left"/>.</summary>
    public void PlaceOn(float below, float left)
    {
        var place = new Vector2(left, below - Gap - _button.CustomMinimumSize.Y);
        if (_button.Position != place)
        {
            _button.Position = place;
        }
    }

    /// <summary>Connected to the button's pressed signal in input_mode.tscn.</summary>
    public void OnPressed()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _input?.ToggleBuildingMode();
    }

    private static string OfBuildBar(BuildMenu menu, int? openPage)
    {
        if (menu.HasPages && openPage is not int)
        {
            return NumbersFor(BuildMenu.PageAction(0), BuildMenu.PageAction(menu.Pages.Count - 1), "pick a group");
        }

        IReadOnlyList<GameAction> keys = GameActions.PickBuilding;
        BuildPage page = menu.Pages[openPage ?? 0];
        string numbers = NumbersFor(keys[0], keys[Math.Clamp(page.Buildings.Count, 1, keys.Count) - 1], "pick a building");
        return page.Title.Length > 0 ? $"{page.Title}: {numbers}" : numbers;
    }

    private static string NumbersFor(GameAction? first, GameAction? last, string what)
    {
        string from = ControlBindings.Current.Label(first);
        string to = ControlBindings.Current.Label(last);
        return from.Length == 0 || to.Length == 0 ? string.Empty : first == last ? $"{from} {what}" : $"{from} – {to} {what}";
    }

    /// <summary>Makes the button as wide as its text, which it doesn't lay out itself.</summary>
    private void Fit()
    {
        float width = _row.GetCombinedMinimumSize().X + _row.OffsetLeft - _row.OffsetRight;
        _button.CustomMinimumSize = _button.CustomMinimumSize with { X = width };
        _button.Size = _button.CustomMinimumSize;
    }
}

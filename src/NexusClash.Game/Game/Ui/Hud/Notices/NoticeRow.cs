using System;
using Godot;
using NexusClash.Player;
using NexusClash.Ui.Hud.Shocks;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Notices;

/// <summary>One line of <see cref="NoticeList"/>, authored in notice_row.tscn: a picture, a short text, the countdown and a button that dismisses it. A click on the rest of it opens its panel, or takes the camera to its place.</summary>
public sealed partial class NoticeRow : PanelContainer
{
    [Export] private Button _head = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _text = null!;
    [Export] private Label _clock = null!;
    [Export] private UiButton _dismissButton = null!;

    private bool _comesBack;

    /// <summary>What it says; null for a line that is kept empty.</summary>
    public Notice? Notice { get; private set; }

    public Button Head => _head;
    public UiButton DismissButton => _dismissButton;
    public string Text => _text.Text;
    public string Clock => _clock.Text;

    public event Action<Notice>? Picked;

    public event Action<Notice>? Dismissed;

    public override void _Ready()
    {
        _head.Pressed += () => Raise(Picked);
        _dismissButton.Pressed += () => Raise(Dismissed);
        UiKit.AddTooltip(_head, () => new TooltipContent { Title = _text.Text, Hotkey = Notice?.Target is NoticeTarget.Place ? null : ControlBindings.Current.Label(Notice?.Panel?.Action), Body = Notice?.Target is NoticeTarget.Place ? "Click to go there." : Notice?.Panel == null ? string.Empty : $"Click for the panel \"{Notice.Panel.Name}\"." });
        UiKit.AddTooltip(_dismissButton, () => new TooltipContent { Title = "Dismiss", Body = _comesBack ? "It comes back once, shortly before the time is over." : "It doesn't come back." });
    }

    /// <summary>Shows <paramref name="notice"/>, or for null keeps the line and shows nothing in it.</summary>
    /// <param name="comesBack">Whether it shows once more after it is dismissed.</param>
    public void Show(Notice? notice, bool comesBack)
    {
        (Notice, _comesBack) = (notice, comesBack);
        Modulate = notice == null ? Colors.Transparent : Colors.White;
        MouseBehaviorRecursive = notice == null ? MouseBehaviorRecursiveEnum.Disabled : MouseBehaviorRecursiveEnum.Inherited;
        if (notice == null)
        {
            return;
        }

        _icon.Texture = notice.Icon ?? (notice.Panel?.Icon is string icon ? UiIcons.LoadTexture($"{UiIcons.IconFolder}/{icon}.png") : null);
        UiKit.SetText(_text, notice.Text);
        UiKit.SetText(_clock, notice.SecondsLeft is float left ? $"{(notice.IsComing ? "in " : string.Empty)}{ShockText.Clock(left)}" : string.Empty);
        string look = notice.IsLoud ? UiStyles.NoticeRowLoud : UiStyles.NoticeRow;
        if (ThemeTypeVariation != look)
        {
            ThemeTypeVariation = look;
        }

        _clock.ThemeTypeVariation = notice.IsDeadline ? UiStyles.SmallBoldAmberLabel : UiStyles.SmallMutedLabel;
    }

    private void Raise(Action<Notice>? asked)
    {
        if (Notice is Notice notice)
        {
            asked?.Invoke(notice);
        }
    }
}

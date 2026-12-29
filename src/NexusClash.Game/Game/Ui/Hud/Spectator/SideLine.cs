using System;
using Godot;
using NexusClash.Simulation;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Spectator;

/// <summary>One Side in <see cref="SideLinesView"/>, authored in side_line.tscn: a mark in its colour, its name and one number. A click asks for more about it.</summary>
public sealed partial class SideLine : Button
{
    [Export] private Control _mark = null!;
    [Export] private Label _name = null!;
    [Export] private Label _number = null!;

    /// <summary>Raised by a click.</summary>
    public event Action<SideId>? Picked;

    public SideId Side { get; private set; }
    public string SideName => _name.Text;
    public string NumberText => _number.Text;
    public Color MarkColour => _mark.SelfModulate;

    public override void _Ready() => Pressed += () => Picked?.Invoke(Side);

    /// <param name="isPicked">Whether the details of this Side are open.</param>
    /// <param name="isShort">Whether only the mark and the number show.</param>
    public void Show(SideStanding standing, bool isPicked, bool isShort)
    {
        Side = standing.Side;
        UiKit.SetText(_name, standing.Name);
        UiKit.SetText(_number, standing.Number);
        UiKit.SetActive(_name, !isShort);
        _mark.SelfModulate = standing.Colour;
        Modulate = standing.IsDefeated ? new Color(1f, 1f, 1f, 0.5f) : Colors.White;
        string look = isPicked ? UiStyles.MarketRowSelectedButton : UiStyles.MarketRowButton;
        if (ThemeTypeVariation != look)
        {
            ThemeTypeVariation = look;
            _name.ThemeTypeVariation = _number.ThemeTypeVariation = (isPicked ? UiTextStyle.SmallBoldOnRow : UiTextStyle.SmallBold).Variation;
        }
    }
}

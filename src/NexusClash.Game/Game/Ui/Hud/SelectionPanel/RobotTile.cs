using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// One Robot's tile on the multi-Robot Info card, authored in robot_tile.tscn: the Robot's icon
/// with mini bars for HP, Magazine (Combat robots) and Cargo (Workers), plus the Auto-rearm
/// indicator, shown while a Combat robot has Auto-rearm on. A click selects only this Robot; a Shift+click removes it.
/// </summary>
public sealed partial class RobotTile : Button
{
    [Export] private TextureRect _robotIcon = null!;
    [Export] private TextureRect _autoRearmIndicator = null!;
    [Export] private Control _hpTrack = null!;
    [Export] private Panel _hpFill = null!;
    [Export] private Control _magazineTrack = null!;
    [Export] private Panel _magazineFill = null!;
    [Export] private Control _cargoTrack = null!;
    [Export] private Panel _cargoFill = null!;

    private Robot? _robot;
    private RobotType? _shownType;
    private float _hpFraction;
    private float _magazineFraction;
    private float _cargoFraction;

    /// <summary>Raised with this tile and whether Shift was held when it was clicked.</summary>
    public event Action<RobotTile, bool>? Clicked;

    public Robot? Robot => _robot;
    public float HpFraction => _hpFraction;
    public float MagazineFraction => _magazineFraction;
    public float CargoFraction => _cargoFraction;
    public bool IsMagazineShown => _magazineTrack.Visible;
    public bool IsCargoShown => _cargoTrack.Visible;
    public TextureRect AutoRearmIndicator => _autoRearmIndicator;

    public override void _Ready()
    {
        Pressed += () => Click(Input.IsKeyPressed(Key.Shift));
        UiKit.AddTooltip(this, () => new TooltipContent
        {
            Title = _robot != null && GodotObject.IsInstanceValid(_robot) ? _robot.DisplayName : "Robot",
            Body = "Click to select only this Robot.\nShift+click to remove it from the selection."
        });
    }

    /// <summary>Clicks the tile as the player would, with or without Shift held.</summary>
    public void Click(bool shiftHeld)
    {
        if (_robot != null)
        {
            Clicked?.Invoke(this, shiftHeld);
        }
    }

    /// <summary>Shows <paramref name="target"/>'s current HP, Magazine and Cargo.</summary>
    public void Bind(Robot target)
    {
        _robot = target;
        if (_shownType != target.Type)
        {
            _shownType = target.Type;
            _robotIcon.Texture = UiIcons.Robot(target.Type);
        }

        _hpFraction = SetFill(_hpFill, target.HealthFraction, UiStyles.BarFillGreen);

        bool combat = target.Type == RobotType.CombatRobot;
        UiKit.SetActive(_magazineTrack, combat);
        if (combat)
        {
            int capacity = target.MagazineCapacity;
            _magazineFraction = SetFill(_magazineFill, capacity > 0 ? target.CurrentAmmo / (float)capacity : 0f, UiStyles.BarFillAmmo);
        }

        WorkerBehavior? worker = target.Type == RobotType.Worker ? target.Worker : null;
        UiKit.SetActive(_cargoTrack, worker != null);
        if (worker != null)
        {
            int carry = worker.CarryCapacity;
            var good = worker.CargoType.ToGoodType();
            _cargoFraction = SetFill(_cargoFill, carry > 0 ? worker.CargoAmount / (float)carry : 0f, UiStyles.BarFill(good));
        }

        UiKit.SetActive(_autoRearmIndicator, combat && target.Combat != null && target.Combat.AutoRearm);
    }

    /// <summary>Forgets the bound Robot so a pooled tile holds no stale reference.</summary>
    public void Unbind()
    {
        _robot = null;
    }

    private static float SetFill(Panel fill, float value, string variation)
    {
        float fraction = Mathf.Clamp(value, 0f, 1f);
        fill.AnchorRight = fraction;
        fill.Visible = fraction > 0f;
        if (fill.ThemeTypeVariation != variation)
        {
            fill.ThemeTypeVariation = variation;
        }

        return fraction;
    }
}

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
    [Export] private TextureRect robotIcon = null!;
    [Export] private TextureRect autoRearmIndicator = null!;
    [Export] private Control hpTrack = null!;
    [Export] private Panel hpFill = null!;
    [Export] private Control magazineTrack = null!;
    [Export] private Panel magazineFill = null!;
    [Export] private Control cargoTrack = null!;
    [Export] private Panel cargoFill = null!;

    private Robot? robot;
    private RobotType? shownType;
    private float hpFraction;
    private float magazineFraction;
    private float cargoFraction;

    /// <summary>Raised with this tile and whether Shift was held when it was clicked.</summary>
    public event Action<RobotTile, bool>? Clicked;

    public Robot? Robot => robot;
    public float HpFraction => hpFraction;
    public float MagazineFraction => magazineFraction;
    public float CargoFraction => cargoFraction;
    public bool IsMagazineShown => magazineTrack.Visible;
    public bool IsCargoShown => cargoTrack.Visible;
    public TextureRect AutoRearmIndicator => autoRearmIndicator;

    public override void _Ready()
    {
        Pressed += () => Click(Input.IsKeyPressed(Key.Shift));
        UiKit.AddTooltip(this, () => new TooltipContent
        {
            Title = robot != null && GodotObject.IsInstanceValid(robot) ? robot.DisplayName : "Robot",
            Body = "Click to select only this Robot.\nShift+click to remove it from the selection."
        });
    }

    /// <summary>Clicks the tile as the player would, with or without Shift held.</summary>
    public void Click(bool shiftHeld)
    {
        if (robot != null)
        {
            Clicked?.Invoke(this, shiftHeld);
        }
    }

    /// <summary>Shows <paramref name="target"/>'s current HP, Magazine and Cargo.</summary>
    public void Bind(Robot target)
    {
        robot = target;
        if (shownType != target.Type)
        {
            shownType = target.Type;
            robotIcon.Texture = UiIcons.Robot(target.Type);
        }

        hpFraction = SetFill(hpFill, target.HealthFraction, UiStyles.BarFillGreen);

        bool combat = target.Type == RobotType.CombatRobot;
        UiKit.SetActive(magazineTrack, combat);
        if (combat)
        {
            int capacity = target.MagazineCapacity;
            magazineFraction = SetFill(magazineFill, capacity > 0 ? target.CurrentAmmo / (float)capacity : 0f, UiStyles.BarFillAmmo);
        }

        WorkerBehavior? worker = target.Type == RobotType.Worker ? target.Worker : null;
        UiKit.SetActive(cargoTrack, worker != null);
        if (worker != null)
        {
            int carry = worker.CarryCapacity;
            GoodType good = worker.CargoType.ToGoodType();
            cargoFraction = SetFill(cargoFill, carry > 0 ? worker.CargoAmount / (float)carry : 0f, UiStyles.BarFill(good));
        }

        UiKit.SetActive(autoRearmIndicator, combat && target.Combat != null && target.Combat.AutoRearm);
    }

    /// <summary>Forgets the bound Robot so a pooled tile holds no stale reference.</summary>
    public void Unbind()
    {
        robot = null;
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

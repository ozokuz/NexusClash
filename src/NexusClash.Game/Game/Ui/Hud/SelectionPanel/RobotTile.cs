using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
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
    private EntityId _robotId = EntityId.None;
    private string _robotName = "Robot";
    private RobotType? _shownType;
    private float _hpFraction;
    private float _magazineFraction;
    private float _cargoFraction;

    /// <summary>Raised with this tile and whether Shift was held when it was clicked.</summary>
    public event Action<RobotTile, bool>? Clicked;

    /// <summary>The bound Robot's node; null when the tile was bound from a view.</summary>
    public Robot? Robot => _robot;

    /// <summary>The bound Robot's id; none when unbound.</summary>
    public EntityId RobotId => _robotId;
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
            Title = _robotName,
            Body = "Click to select only this Robot.\nShift+click to remove it from the selection."
        });
    }

    /// <summary>Clicks the tile as the player would, with or without Shift held.</summary>
    public void Click(bool shiftHeld)
    {
        if (!_robotId.IsNone)
        {
            Clicked?.Invoke(this, shiftHeld);
        }
    }

    /// <summary>Shows <paramref name="target"/>'s current HP, Magazine and Cargo.</summary>
    public void Bind(Robot target)
    {
        _robot = target;
        _robotId = new EntityId(target.NetId);
        _robotName = target.DisplayName;
        ShowType(target.Type);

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

    /// <summary>Shows <paramref name="target"/>'s HP and, when its Team's, its Magazine, Cargo and Auto-rearm.</summary>
    public void Bind(RobotView target, int carryCapacity)
    {
        _robot = null;
        _robotId = target.Id;
        _robotName = DefinitionIds.DisplayNameOf(target.Definition);
        ShowType(target.IsWorker ? RobotType.Worker : RobotType.CombatRobot);
        _hpFraction = SetFill(_hpFill, target.MaxHp > 0 ? target.Hp / (float)target.MaxHp : 0f, UiStyles.BarFillGreen);

        RobotDetail? detail = target.Detail;
        bool combat = !target.IsWorker && detail != null;
        UiKit.SetActive(_magazineTrack, combat);
        if (combat)
        {
            int capacity = detail!.MagazineCapacity;
            _magazineFraction = SetFill(_magazineFill, capacity > 0 ? (detail.Ammo ?? 0) / (float)capacity : 0f, UiStyles.BarFillAmmo);
        }

        bool worker = target.IsWorker && detail != null;
        UiKit.SetActive(_cargoTrack, worker);
        if (worker)
        {
            var good = detail!.Cargo.ToGoodType();
            _cargoFraction = SetFill(_cargoFill, carryCapacity > 0 ? detail.CargoAmount / (float)carryCapacity : 0f, UiStyles.BarFill(good));
        }

        UiKit.SetActive(_autoRearmIndicator, combat && detail!.AutoRearm);
    }

    /// <summary>Forgets the bound Robot so a pooled tile holds no stale reference.</summary>
    public void Unbind()
    {
        _robot = null;
        _robotId = EntityId.None;
    }

    private void ShowType(RobotType type)
    {
        if (_shownType != type)
        {
            _shownType = type;
            _robotIcon.Texture = UiIcons.Robot(type);
        }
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

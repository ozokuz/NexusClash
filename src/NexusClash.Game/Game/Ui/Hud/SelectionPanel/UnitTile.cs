using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// One Unit's tile on the multi-Unit Info card, authored in unit_tile.tscn: the Unit's icon
/// with mini bars for HP, Magazine (Combat units) and Cargo (Workers), plus the Auto-rearm
/// indicator (the Good its weapon fires), shown while a Combat unit has Auto-rearm on. A click selects only this Unit; one with <see cref="GameActions.AddModifier"/> held removes it.
/// </summary>
public sealed partial class UnitTile : Button
{
    [Export] private TextureRect _unitIcon = null!;
    [Export] private TextureRect _autoRearmIndicator = null!;
    [Export] private Control _hpTrack = null!;
    [Export] private Panel _hpFill = null!;
    [Export] private Control _magazineTrack = null!;
    [Export] private Panel _magazineFill = null!;
    [Export] private Control _cargoTrack = null!;
    [Export] private Panel _cargoFill = null!;

    private EntityId _unitId = EntityId.None;
    private string _unitName = "Unit";
    private UnitDefinition? _shownDefinition;
    private float _hpFraction;
    private float _magazineFraction;
    private float _cargoFraction;

    /// <summary>Raised with this tile and whether <see cref="GameActions.AddModifier"/> was held when it was clicked.</summary>
    public event Action<UnitTile, bool>? Clicked;

    /// <summary>The bound Unit's id; none when unbound.</summary>
    public EntityId UnitId => _unitId;
    public float HpFraction => _hpFraction;
    public float MagazineFraction => _magazineFraction;
    public float CargoFraction => _cargoFraction;
    public bool IsMagazineShown => _magazineTrack.Visible;
    public bool IsCargoShown => _cargoTrack.Visible;
    public TextureRect AutoRearmIndicator => _autoRearmIndicator;

    public override void _Ready()
    {
        Pressed += () => Click(ControlBindings.Current.IsHeld(GameActions.AddModifier));
        UiKit.AddTooltip(this, () => new TooltipContent
        {
            Title = _unitName,
            Body = $"Click to select only this Unit.{(ControlBindings.Current.Label(GameActions.AddModifier) is { Length: > 0 } key ? $"\n{key}+click to remove it from the selection." : string.Empty)}"
        });
    }

    /// <summary>Clicks the tile as the player would, with or without <see cref="GameActions.AddModifier"/> held.</summary>
    public void Click(bool addHeld)
    {
        if (!_unitId.IsNone)
        {
            Clicked?.Invoke(this, addHeld);
        }
    }

    /// <summary>Shows <paramref name="target"/>'s HP and, when its Team's, its Magazine, Cargo and Auto-rearm.</summary>
    public void Bind(UnitView target, UnitDefinition definition)
    {
        _unitId = target.Id;
        _unitName = definition.DisplayName;
        ShowIcon(definition);
        _hpFraction = SetFill(_hpFill, target.MaxHp > 0 ? target.Hp / (float)target.MaxHp : 0f, UiStyles.BarFillGreen);

        UnitDetail? detail = target.Detail;
        bool combat = detail is { HasMagazine: true };
        UiKit.SetActive(_magazineTrack, combat);
        if (combat)
        {
            int capacity = detail!.MagazineCapacity;
            _magazineFraction = SetFill(_magazineFill, capacity > 0 ? (detail.Ammo ?? 0) / (float)capacity : 0f, UiStyles.BarFillMagazine);
        }

        bool worker = detail is { Gathering: not null } || (detail != null && (definition.CanSteal || detail.CargoAmount > 0));
        UiKit.SetActive(_cargoTrack, worker);
        if (worker)
        {
            _cargoFraction = SetFill(_cargoFill, detail!.CargoCapacity > 0 ? detail.CargoAmount / (float)detail.CargoCapacity : 0f, UiStyles.BarFillGood);
            _cargoFill.SelfModulate = GoodCatalog.GetBarColor(detail.Cargo);
        }

        UiKit.SetActive(_autoRearmIndicator, combat && detail!.AutoRearm);
    }

    /// <summary>Forgets the bound Unit so a pooled tile holds no stale reference.</summary>
    public void Unbind()
    {
        _unitId = EntityId.None;
    }

    private void ShowIcon(UnitDefinition definition)
    {
        if (_shownDefinition != definition)
        {
            _shownDefinition = definition;
            _unitIcon.Texture = UiIcons.Unit(definition);
            _autoRearmIndicator.Texture = AuthoredGoods.ToOptionalId(definition.WeaponGood) is { } fired ? UiIcons.Good(fired) : null;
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

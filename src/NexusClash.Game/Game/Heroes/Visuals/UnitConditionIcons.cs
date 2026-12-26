using Godot;
using NexusClash.Simulation.Views;

namespace NexusClash.Heroes.Visuals;

/// <summary>
/// The row of icons over a Unit that says whether it is stunned, silenced, slowed, strengthened, weakened, armoured, in a duel or taunted, kept from dying, drumming, on guard, flat or seized;
/// authored in unit_condition_icons.tscn. Each shows once, however many conditions it stands for.
/// </summary>
public sealed partial class UnitConditionIcons : Node3D
{
    private const UnitConditionFlags Strengthening = UnitConditionFlags.MovesFaster | UnitConditionFlags.AttacksFaster
        | UnitConditionFlags.DealsMoreDamage | UnitConditionFlags.TakesLessDamage | UnitConditionFlags.WorksFaster;
    private const UnitConditionFlags Weakening = UnitConditionFlags.AttacksSlower | UnitConditionFlags.DealsLessDamage
        | UnitConditionFlags.TakesMoreDamage | UnitConditionFlags.Marked | UnitConditionFlags.SeesLess;

    [Export] private Sprite3D _stunned = null!;
    [Export] private Sprite3D _silenced = null!;
    [Export] private Sprite3D _slowed = null!;
    [Export] private Sprite3D _strengthened = null!;
    [Export] private Sprite3D _weakened = null!;
    [Export] private Sprite3D _armoured = null!;
    [Export] private Sprite3D _challenged = null!;
    [Export] private Sprite3D _undying = null!;
    [Export] private Sprite3D _drumming = null!;
    [Export] private Sprite3D _onGuard = null!;
    [Export] private Sprite3D _flat = null!;
    [Export] private Sprite3D _seized = null!;

    private (Sprite3D Icon, UnitConditionFlags For)[]? _icons;

    /// <summary>From the middle of one icon to the next, in pixels of the icon.</summary>
    [Export] private float _spacing = 136f;

    /// <summary>
    /// Shows the icons of <paramref name="conditions"/> side by side. Called with every view, unchanged ones too:
    /// Fog of war makes all sprites under a Unit visible when the Unit comes into sight.
    /// </summary>
    /// <param name="conditions">What anybody sees of it.</param>
    /// <param name="hasSeized">For one of the viewer's that stands for lack of care, not for its battery.</param>
    public void Show(UnitConditionFlags conditions, bool hasSeized)
    {
        (Sprite3D Icon, UnitConditionFlags For)[] icons = _icons ??=
        [
            (_stunned, UnitConditionFlags.Stunned),
            (_silenced, UnitConditionFlags.Silenced),
            (_slowed, UnitConditionFlags.MovesSlower),
            (_weakened, Weakening),
            (_strengthened, Strengthening),
            (_armoured, UnitConditionFlags.Armoured | UnitConditionFlags.IgnoresNextHit),
            (_challenged, UnitConditionFlags.Challenged | UnitConditionFlags.Taunted),
            (_undying, UnitConditionFlags.Undying | UnitConditionFlags.SurvivesStrike),
            (_drumming, UnitConditionFlags.Drumming),
            (_onGuard, UnitConditionFlags.OnGuard),
            (_flat, UnitConditionFlags.Flat),
            (_seized, UnitConditionFlags.Flat),
        ];
        int count = 0;
        foreach ((Sprite3D icon, UnitConditionFlags shownFor) in icons)
        {
            icon.Visible = (conditions & shownFor) != 0 && icon != (hasSeized ? _flat : _seized);
            count += icon.Visible ? 1 : 0;
        }

        float x = -(count - 1) * _spacing / 2f;
        foreach ((Sprite3D icon, _) in icons)
        {
            if (icon.Visible)
            {
                icon.Offset = new Vector2(x, 0f);
                x += _spacing;
            }
        }
    }
}

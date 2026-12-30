using Godot;
using NexusClash.App;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.World;

/// <summary>
/// What is left in a Unit's battery, or in the tank of one that carries its air, as a thin bar under where its health bar is, authored in world_battery_bar.tscn. It shows only under
/// a half, turns red with a sign over it when the Unit goes flat before it can charge or runs out of air before it is back, and is gone once it is flat: that has a sign of its own.
/// </summary>
public sealed partial class WorldBatteryBar : Node3D
{
    private const string ScenePath = "res://Game/Ui/World/world_battery_bar.tscn";
    private const int ShownUnderPerMille = 500;

    [Export] private Node3D _bar = null!;
    [Export] private MeshInstance3D _background = null!;
    [Export] private MeshInstance3D _fill = null!;
    [Export] private Sprite3D _warning = null!;
    [Export] private StandardMaterial3D _enough = null!;
    [Export] private StandardMaterial3D _trouble = null!;
    [Export] private StandardMaterial3D _air = null!;
    [Export] private Texture2D _batteryWarning = null!;
    [Export] private Texture2D _airWarning = null!;
    [Export] private float _height = 0.07f;
    [Export] private float _border = 0.03f;

    private float _width = 1f;

    /// <summary>How much of the bar is filled.</summary>
    public float Fraction { get; private set; }

    public bool IsWarning => Visible && _warning.Visible;

    public override void _Ready()
    {
        UiTheme.Paint((StandardMaterial3D)_background.MaterialOverride, "world_bar_back");
        UiTheme.Paint(_enough, "world_bar_battery");
        UiTheme.Paint(_air, "world_bar_air");
        UiTheme.Paint(_trouble, "world_bar_low");
    }

    /// <summary>Puts a hidden bar as wide as <paramref name="width"/> under <paramref name="anchor"/>.</summary>
    public static WorldBatteryBar Create(Node3D anchor, float width)
    {
        WorldBatteryBar bar = ResourceCache.Load<PackedScene>(ScenePath).Instantiate<WorldBatteryBar>();
        bar._width = width;
        anchor.AddChild(bar);
        return bar;
    }

    public static bool IsWorthShowing(BatteryView? battery) =>
        battery is { IsFlat: false } && (battery.PerMille < ShownUnderPerMille || battery.Trouble != ChargeTrouble.None);

    public static bool IsWorthShowing(AirView? air) => air != null && (air.PerMille < ShownUnderPerMille || air.Trouble != AirTrouble.None);

    /// <summary>Shows <paramref name="battery"/>, or nothing. Called with every view: Fog of war makes all under a Unit visible when it comes into sight.</summary>
    public void Show(BatteryView? battery)
    {
        Visible = IsWorthShowing(battery);
        if (Visible)
        {
            Show(battery!.PerMille, battery.Trouble != ChargeTrouble.None, _enough, _batteryWarning);
        }
    }

    /// <summary>The same for the air a Unit carries.</summary>
    public void Show(AirView? air)
    {
        Visible = IsWorthShowing(air);
        if (Visible)
        {
            Show(air!.PerMille, air.IsEmpty || air.Trouble != AirTrouble.None, _air, _airWarning);
        }
    }

    private void Show(int perMille, bool isStuck, StandardMaterial3D look, Texture2D warning)
    {
        Fraction = perMille / 1000f;
        float filled = Mathf.Max(0.01f, _width * Fraction);
        _background.Scale = new Vector3(_width + (_border * 2f), _height + (_border * 2f), 1f);
        _fill.Scale = new Vector3(filled, _height, 1f);
        _fill.Position = new Vector3((filled - _width) * 0.5f, _fill.Position.Y, _fill.Position.Z);
        _fill.MaterialOverride = isStuck ? _trouble : look;
        _warning.Texture = warning;
        _warning.Visible = isStuck;
    }

    public override void _Process(double delta)
    {
        if (Visible && GetViewport()?.GetCamera3D() is Camera3D camera)
        {
            _bar.GlobalBasis = camera.GlobalBasis;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Cards;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;
using NexusClash.World.Environments;

namespace NexusClash.World;

/// <summary>
/// Shows a shock on the Map while it lasts, authored in shock_weather.tscn: its light and weather everywhere, and its icon over each building it slows. The player's own get the icon, paler, as
/// soon as the player has the forecast.
/// </summary>
public sealed partial class ShockWeather : Node3D
{
    [Export] private MatchController? _matchController;

    /// <summary>How long the light takes to change, in seconds.</summary>
    [Export] private float _fadeSeconds = 3f;

    /// <summary>How much of its look a mild shock has.</summary>
    [Export] private float _mildShare = 0.55f;

    /// <summary>How wide the icon over a building is, in metres, and how high above its health bar.</summary>
    [Export] private float _markSize = 0.9f;
    [Export] private float _markAbove = 0.7f;
    [Export] private float _forecastAlpha = 0.5f;

    private readonly List<Sprite3D> _marks = [];
    private readonly List<GpuParticles3D> _particles = [];
    private DirectionalLight3D? _sun;
    private Godot.Environment? _air;
    private Color _sunColor;
    private float _sunEnergy;
    private float _ambientEnergy;
    private ShockLook? _look;
    private Node3D? _weather;
    private float _share;
    private double _time;

    /// <summary>How much of its look the shock has now, from 0 for none to 1 for all of it.</summary>
    public float Share => _share;

    /// <summary>What falls or flies now; null while nothing does.</summary>
    public Node3D? Weather => _weather;

    /// <summary>How many buildings have an icon over them.</summary>
    public int MarkCount => _marks.Count(mark => mark.Visible);

    /// <summary>Changes the light of <paramref name="environment"/> from now on.</summary>
    public void Begin(ArenaEnvironmentResult environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        _sun = environment.DirectionalLight;
        _air = environment.WorldEnvironment.Environment;
        _sunColor = _sun.LightColor;
        _sunEnergy = _sun.LightEnergy;
        _ambientEnergy = _air.AmbientLightEnergy;
    }

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += DrawMarks;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= DrawMarks;
        }
    }

    public override void _Process(double delta) => Advance((float)delta);

    /// <summary>Brings the light and the weather <paramref name="seconds"/> closer to what they should be.</summary>
    public void Advance(float seconds)
    {
        ShockView? current = _matchController?.LastView?.Shocks?.Current;
        ShockLook? wanted = current == null ? null : MatchConfig.FindShock(current.Shock)?.Look;
        if (_look == null && wanted == null)
        {
            return;
        }

        if (wanted != null && _look != wanted)
        {
            Show(wanted);
        }

        _time += seconds;
        float target = wanted == null ? 0f : current!.IsHard ? 1f : _mildShare;
        _share = Mathf.MoveToward(_share, target, seconds / _fadeSeconds);
        ApplyLight();
        if (_weather != null)
        {
            if (GetViewport()?.GetCamera3D() is RtsCameraController camera)
            {
                _weather.Position = camera.FocusPoint;
            }

            foreach (GpuParticles3D particles in _particles)
            {
                particles.AmountRatio = Mathf.Max(_share, 0.01f);
            }
        }

        if (_share <= 0f && wanted == null)
        {
            Show(null);
        }
    }

    private void Show(ShockLook? look)
    {
        _weather?.QueueFree();
        _weather = null;
        _particles.Clear();
        _look = look;
        if (look?.Weather is PackedScene scene)
        {
            _weather = scene.Instantiate<Node3D>();
            AddChild(_weather);
            _particles.AddRange(_weather.FindChildren("*", nameof(GpuParticles3D), owned: false).OfType<GpuParticles3D>());
        }
    }

    private void ApplyLight()
    {
        if (_sun == null || _air == null || _look is not ShockLook look)
        {
            return;
        }

        float flicker = 1f + (look.Flicker * _share * Mathf.Sin((float)_time * 5.3f) * Mathf.Sin((float)_time * 1.7f));
        _sun.LightColor = _sunColor.Lerp(look.SunColor, _share);
        _sun.LightEnergy = _sunEnergy * Mathf.Lerp(1f, look.SunShare, _share) * flicker;
        _air.AmbientLightEnergy = _ambientEnergy * Mathf.Lerp(1f, look.AmbientShare, _share);
    }

    private void DrawMarks(MatchView view)
    {
        int used = 0;
        if (view.Shocks is { } shocks and not { Forecast: null, Current: null } && _matchController?.Definitions is MatchDefinitions definitions)
        {
            EnvironmentRecord? world = definitions.Environments.FirstOrDefault(each => each.Id.Value == _matchController.Config.PlayedEnvironment.Id);
            foreach (BuildingView building in view.Buildings.Where(building => !building.IsRemembered))
            {
                bool isOwn = _matchController.ControlledSeat == null || _matchController.Controls(building.Side);
                if (world != null && !IsCovered(view, building) && ShockAt(building, world, definitions, shocks, isOwn) is { } hit && _matchController.TryGetBuilding(building.Id, out Entities.Buildings.Building? node))
                {
                    Sprite3D mark = MarkAt(used++);
                    mark.Texture = hit.Shock.Icon;
                    mark.PixelSize = _markSize / Mathf.Max(1f, hit.Shock.Icon?.GetWidth() ?? 1);
                    mark.Modulate = new Color(1f, 1f, 1f, hit.IsOn ? 1f : _forecastAlpha);
                    mark.Position = (node.GetNodeOrNull<Node3D>("HealthBarAnchor")?.GlobalPosition ?? node.GlobalPosition) + (Vector3.Up * _markAbove);
                }
            }
        }

        for (int i = used; i < _marks.Count; i++)
        {
            _marks[i].Visible = false;
        }
    }

    /// <summary>The shock that slows <paramref name="building"/> now, or that may when it comes, which shows only at the viewer's own.</summary>
    private static (ShockDefinition Shock, bool IsOn)? ShockAt(BuildingView building, EnvironmentRecord world, MatchDefinitions definitions, ShocksView shocks, bool isOwn)
    {
        foreach ((DefinitionId? id, bool isOn) in new[] { (shocks.Current?.Shock, true), (isOwn ? shocks.Forecast?.Shock : null, false) })
        {
            if (id is DefinitionId known && world.Shocks.FirstOrDefault(each => each.Id == known) is ShockRecord shock && ShockSources.MayHit(shock, building, definitions) && MatchConfig.FindShock(known) is ShockDefinition found)
            {
                return (found, isOn);
            }
        }

        return null;
    }

    private bool IsCovered(MatchView view, BuildingView building) =>
        view.Cards.Any(card => card.Target.Building == building.Id && _matchController!.Config.PlayedCover is CardDefinition cover && cover.Id == card.Card.Value);

    private Sprite3D MarkAt(int index)
    {
        if (index == _marks.Count)
        {
            Sprite3D made = new() { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, Shaded = false, RenderPriority = 1 };
            AddChild(made);
            _marks.Add(made);
        }

        _marks[index].Visible = true;
        return _marks[index];
    }
}

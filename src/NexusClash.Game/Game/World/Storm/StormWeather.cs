using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.World.Environments;

namespace NexusClash.World.Storm;

/// <summary>
/// Shows the Weather cycle on the Map, authored in storm_weather.tscn: the light, the air and a steady sound for the Omen and the Storm, a mark over what
/// the next strikes will hit, and the strikes. The air blows with the wind of the Storm. What a phase looks like is the world's own data (<see cref="StormDefinition"/>). None of it depends on the graphics quality.
/// </summary>
public sealed partial class StormWeather : Node3D
{
    /// <summary>A strike changes the light for this long, in seconds.</summary>
    private const float FlashSeconds = 0.3f;

    [Export] private MatchController? _matchController;
    [Export] private AudioStreamPlayer _wind = null!;
    [Export] private AudioStreamPlayer _rain = null!;
    [Export] private AudioStreamPlayer _clicks = null!;
    [Export] private AudioStreamPlayer _hum = null!;
    [Export] private PackedScene _markScene = null!;
    [Export] private PackedScene _boltScene = null!;

    /// <summary>How long the light takes to change, in seconds.</summary>
    [Export] private float _fadeSeconds = 5f;

    /// <summary>How much of its look the weakest Storm has.</summary>
    [Export] private float _weakestShare = 0.6f;

    /// <summary>How much brighter the sun is for a moment when Lightning strikes.</summary>
    [Export] private float _flashEnergy = 0.9f;

    /// <summary>How loud the wind and the rain are at their loudest, in dB.</summary>
    [Export] private float _loudestDb = -15f;

    /// <summary>How fast the clicks of an Omen follow each other when it begins and when it ends, as a share of how they were recorded.</summary>
    [Export] private Vector2 _clickSpeed = new(0.7f, 2.2f);

    private readonly List<StrikeMark> _marks = [];
    private readonly List<(Node3D Air, GpuParticles3D[] Particles, float Share)> _airs = [];
    private DirectionalLight3D? _sun;
    private Godot.Environment? _sky;
    private Color _sunColor;
    private float _sunEnergy;
    private float _ambientEnergy;
    private Color _shade = Colors.Transparent;
    private float _softBlur;
    private bool _isSharp;
    private (Color Color, float Sun, float Ambient) _light;
    private (Color Color, float Sun, float Ambient) _clear;
    private WeatherPhase _phase;
    private ShockLook? _look;
    private StormSound[] _sounds = [];
    private float _flashLeft;
    private bool _isKnown;
    private float _windYaw;

    /// <summary>The phase it shows, as the viewer knows it.</summary>
    public WeatherPhase Phase => _phase;

    /// <summary>What flies or falls through the air now; null while nothing does.</summary>
    public Node3D? Air => _airs.Count > 0 && _look?.Weather != null ? _airs[^1].Air : null;

    /// <summary>True while a Flare that comes can be heard.</summary>
    public bool IsClicking => _clicks.Playing;

    public int MarkCount => _marks.Count(mark => mark.Visible);

    /// <summary>Changes the light of <paramref name="environment"/> from now on.</summary>
    public void Begin(ArenaEnvironmentResult environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        _sun = environment.DirectionalLight;
        _sky = environment.WorldEnvironment.Environment;
        _sunColor = _sun.LightColor;
        _sunEnergy = _sun.LightEnergy;
        _ambientEnergy = _sky.AmbientLightEnergy;
        _light = _clear = (_sunColor, 1f, 1f);
    }

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Follow;
            _matchController.WeatherNews += Strike;
            _matchController.EffectsCleared += Clear;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Follow;
            _matchController.WeatherNews -= Strike;
            _matchController.EffectsCleared -= Clear;
        }
    }

    public override void _Process(double delta) => Advance((float)delta);

    /// <summary>Brings the light, the air and the sound <paramref name="seconds"/> closer to what they should be.</summary>
    public void Advance(float seconds)
    {
        if (!_isKnown)
        {
            return;
        }

        float step = seconds / _fadeSeconds;
        float strength = StrengthShare();
        (Color Color, float Sun, float Ambient) goal = _look is ShockLook look
            ? (_sunColor.Lerp(look.SunColor, strength), Mathf.Lerp(1f, look.SunShare, strength), Mathf.Lerp(1f, look.AmbientShare, strength))
            : _clear;
        _shade = Toward(_shade, _look?.ShadeColor ?? Colors.Transparent, step);
        _light = (Toward(_light.Color, goal.Color, step), Mathf.MoveToward(_light.Sun, goal.Sun, step), Mathf.MoveToward(_light.Ambient, goal.Ambient, step));
        _flashLeft = Mathf.Max(0f, _flashLeft - seconds);
        ApplyLight();
        BlowAir(step, strength);
        Sound(_wind, _phase switch { WeatherPhase.Omen => _sounds.Any(sound => sound is StormSound.Rain or StormSound.Wind), WeatherPhase.Storm => _sounds.Contains(StormSound.Wind), _ => false }, step);
        Sound(_rain, _phase == WeatherPhase.Storm && _sounds.Contains(StormSound.Rain), step);
        bool isFlare = _sounds.Contains(StormSound.Flare);
        Sound(_clicks, isFlare && _phase == WeatherPhase.Omen, step);
        Sound(_hum, isFlare && _phase == WeatherPhase.Storm, step);
        if (_clicks.Playing && _matchController?.LastView?.Weather is { Phase: WeatherPhase.Omen } omen)
        {
            _clicks.PitchScale = Mathf.Lerp(_clickSpeed.Y, _clickSpeed.X, Mathf.Clamp(omen.SecondsLeft / Mathf.Max(1f, omen.PhaseSeconds), 0f, 1f));
        }
    }

    private void Follow(MatchView view)
    {
        if (view.Weather is not WeatherView weather)
        {
            return;
        }

        _windYaw = weather.WindYaw ?? _windYaw;
        if (!_isKnown || weather.Phase != _phase)
        {
            bool isNews = _isKnown && _matchController is { EffectsSuppressed: false };
            (_phase, _isKnown) = (weather.Phase, true);
            StormDefinition? storm = _matchController?.Config?.PlayedEnvironment.Storm;
            _sounds = [.. (storm?.HazardsOf(weather.KnownNumber) ?? []).Select(hazard => hazard.Sound)];
            Wear(storm?.LookOf(_phase, weather.KnownNumber));
            if (isNews && _phase != WeatherPhase.Calm)
            {
                NexusClashAudio.PlayCue(this, _phase == WeatherPhase.Omen ? AudioCue.Omen : BreaksAs(_sounds));
            }
        }

        for (int i = 0; i < Mathf.Max(weather.Strikes.Count, _marks.Count); i++)
        {
            if (i == _marks.Count)
            {
                _marks.Add(_markScene.Instantiate<StrikeMark>());
                AddChild(_marks[i]);
            }

            _marks[i].Visible = i < weather.Strikes.Count;
            if (_marks[i].Visible)
            {
                StrikeMarkView strike = weather.Strikes[i];
                _marks[i].Show(strike.Place.ToGodot(), HeightOf(strike.Target), strike.IsGrounded);
            }
        }
    }

    private void Wear(ShockLook? look)
    {
        _look = look;
        if (look?.Weather is PackedScene scene)
        {
            // Air blows along +Z as it is authored; this Storm has a wind of its own.
            Node3D air = scene.Instantiate<Node3D>();
            air.Rotation = new Vector3(0f, _windYaw, 0f);
            AddChild(air);
            _airs.Add((air, [.. air.FindChildren("*", nameof(GpuParticles3D), owned: false).OfType<GpuParticles3D>()], 0f));
        }
    }

    /// <summary>Thickens what belongs to this phase and thins out what is left of the one before, until it is gone.</summary>
    private void BlowAir(float step, float strength)
    {
        for (int i = _airs.Count - 1; i >= 0; i--)
        {
            (Node3D air, GpuParticles3D[] particles, float share) = _airs[i];
            share = Mathf.MoveToward(share, i == _airs.Count - 1 && _look?.Weather != null ? strength : 0f, step);
            if (share <= 0f && (i < _airs.Count - 1 || _look?.Weather == null))
            {
                air.QueueFree();
                _airs.RemoveAt(i);
                continue;
            }

            _airs[i] = (air, particles, share);
            if (GetViewport()?.GetCamera3D() is RtsCameraController camera)
            {
                air.Position = camera.FocusPoint;
            }

            foreach (GpuParticles3D each in particles)
            {
                each.AmountRatio = Mathf.Max(share, 0.01f);
            }
        }
    }

    private void ApplyLight()
    {
        if (_sun == null || _sky == null)
        {
            return;
        }

        float flash = _flashLeft / FlashSeconds * _flashEnergy;
        _sun.LightColor = _light.Color.Lerp(Colors.White, Mathf.Min(flash, 1f));
        _sun.LightEnergy = _sunEnergy * (_light.Sun + flash);
        _sky.AmbientLightEnergy = _ambientEnergy * _light.Ambient;
        _sky.AmbientLightColor = new Color(_shade, 1f);
        _sky.AmbientLightSkyContribution = 1f - _shade.A;
        Sharpen(_look?.HasSharpShade == true);
    }

    /// <summary>Hard edges for the shadows, and later what they had before: how soft that is depends on the graphics quality.</summary>
    private void Sharpen(bool isSharp)
    {
        if (isSharp == _isSharp || _sun == null)
        {
            return;
        }

        _softBlur = isSharp ? _sun.ShadowBlur : _softBlur;
        _sun.ShadowBlur = isSharp ? 0f : _softBlur;
        _isSharp = isSharp;
    }

    private static AudioCue BreaksAs(StormSound[] sounds) =>
        sounds.Contains(StormSound.Flare) ? AudioCue.FlareBreaks : sounds.Contains(StormSound.Rain) ? AudioCue.StormBreaks : AudioCue.DustBreaks;

    private void Sound(AudioStreamPlayer player, bool isOn, float step)
    {
        float loudness = Mathf.MoveToward(player.Playing ? Mathf.DbToLinear(player.VolumeDb - _loudestDb) : 0f, isOn ? 1f : 0f, step);
        if (loudness <= 0.001f)
        {
            player.Stop();
            return;
        }

        player.VolumeDb = _loudestDb + Mathf.LinearToDb(loudness);
        if (!player.Playing && player.IsInsideTree())
        {
            player.Play();
        }
    }

    /// <summary>How much of its look the phase has: a stronger Storm is darker and wetter.</summary>
    private float StrengthShare()
    {
        if (_phase != WeatherPhase.Storm || _matchController?.LastView?.Weather is not WeatherView weather || _matchController.Config?.PlayedEnvironment.Storm is not StormDefinition storm)
        {
            return 1f;
        }

        // Where somebody made it worse it looks worse too, which shows as the camera goes there.
        float percent = GetViewport()?.GetCamera3D() is RtsCameraController camera ? weather.StrengthAt(camera.FocusPoint.ToNumerics()) : weather.Strength;
        return Mathf.Lerp(_weakestShare, 1f, Mathf.Clamp(Mathf.InverseLerp(storm.FirstPercent, Mathf.Max(storm.MostPercent, storm.FirstPercent + 1), percent), 0f, 1f));
    }

    private void Strike(TickEvent news)
    {
        if (news is not LightningStruck strike)
        {
            return;
        }

        Vector3 at = strike.Position.ToGodot() + (Vector3.Up * HeightOf(strike.Target));
        Node3D bolt = _boltScene.Instantiate<Node3D>();
        AddChild(bolt);
        bolt.GlobalPosition = at;
        _flashLeft = FlashSeconds;
        NexusClashAudio.PlayCue(this, AudioCue.Thunder);
    }

    /// <summary>Where the top of what stands there is, as its icons have it.</summary>
    private float HeightOf(EntityId target) =>
        _matchController != null && _matchController.TryGetBuilding(target, out Entities.Buildings.Building? building) ? Mathf.Max(0f, building.HealthBarHeight - 0.4f)
            : _matchController != null && _matchController.TryGetDeposit(target, out Entities.Deposits.Deposit? deposit) ? deposit.DrawnHeight : target.IsNone ? 0f : 1.8f;

    /// <summary>A Replay jumped: the light is at once what the next view says.</summary>
    private void Clear()
    {
        _isKnown = false;
        _flashLeft = 0f;
        _look = null;
        foreach ((Node3D air, _, _) in _airs)
        {
            air.QueueFree();
        }

        _airs.Clear();
        _light = _clear;
        _shade = Colors.Transparent;
        ApplyLight();
        foreach (AudioStreamPlayer player in new[] { _wind, _rain, _clicks, _hum })
        {
            player.Stop();
        }
    }

    private static Color Toward(Color from, Color to, float step) =>
        new(Mathf.MoveToward(from.R, to.R, step), Mathf.MoveToward(from.G, to.G, step), Mathf.MoveToward(from.B, to.B, step), Mathf.MoveToward(from.A, to.A, step));
}

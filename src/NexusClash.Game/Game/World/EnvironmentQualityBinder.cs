using Godot;
using NexusClash.App;

namespace NexusClash.World;

/// <summary>
/// Subscribes an active WorldEnvironment + DirectionalLight3D pair to
/// GameSettings.QualityChanged so quality preset changes apply live
/// and unsubscribes cleanly when exiting the scene tree.
/// </summary>
public sealed partial class EnvironmentQualityBinder : Node
{
    private WorldEnvironment? _worldEnvironment;
    private DirectionalLight3D? _directionalLight;
    private GameSettings? _settings;
    private bool _subscribed;

    public void Bind(WorldEnvironment env, DirectionalLight3D light, GameSettings? settingsOverride = null)
    {
        if (_subscribed && _settings != null && settingsOverride != null && settingsOverride != _settings)
        {
            _settings.QualityChanged -= OnQualityChanged;
            _subscribed = false;
        }

        _worldEnvironment = env;
        _directionalLight = light;
        if (settingsOverride != null)
        {
            _settings = settingsOverride;
        }

        GameSettings? active = _settings ?? GameSettings.From(this);
        if (active != null)
        {
            if (IsInsideTree() && !_subscribed)
            {
                _settings = active;
                _settings.QualityChanged += OnQualityChanged;
                _subscribed = true;
            }

            ArenaEnvironmentBuilder.ApplyQuality(_worldEnvironment, _directionalLight, active.Quality);
        }
    }

    public override void _EnterTree()
    {
        _settings ??= GameSettings.From(this);
        if (!_subscribed && _settings != null)
        {
            _settings.QualityChanged += OnQualityChanged;
            _subscribed = true;
        }

        if (_worldEnvironment != null && _directionalLight != null && _settings != null)
        {
            ArenaEnvironmentBuilder.ApplyQuality(_worldEnvironment, _directionalLight, _settings.Quality);
        }
    }

    public override void _ExitTree()
    {
        if (_subscribed && _settings != null)
        {
            _settings.QualityChanged -= OnQualityChanged;
            _subscribed = false;
        }
    }

    private void OnQualityChanged(QualityPreset preset)
    {
        if (_worldEnvironment == null || !GodotObject.IsInstanceValid(_worldEnvironment) ||
            _directionalLight == null || !GodotObject.IsInstanceValid(_directionalLight))
        {
            return;
        }

        ArenaEnvironmentBuilder.ApplyQuality(_worldEnvironment, _directionalLight, preset);
    }
}

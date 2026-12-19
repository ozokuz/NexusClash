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
    private WorldEnvironment? worldEnvironment;
    private DirectionalLight3D? directionalLight;
    private GameSettings? settings;
    private bool subscribed;

    public void Bind(WorldEnvironment env, DirectionalLight3D light, GameSettings? settingsOverride = null)
    {
        if (subscribed && settings != null && settingsOverride != null && settingsOverride != settings)
        {
            settings.QualityChanged -= OnQualityChanged;
            subscribed = false;
        }

        worldEnvironment = env;
        directionalLight = light;
        if (settingsOverride != null)
        {
            settings = settingsOverride;
        }

        GameSettings? active = settings ?? GameSettings.From(this);
        if (active != null)
        {
            if (IsInsideTree() && !subscribed)
            {
                settings = active;
                settings.QualityChanged += OnQualityChanged;
                subscribed = true;
            }

            ArenaEnvironmentBuilder.ApplyQuality(worldEnvironment, directionalLight, active.Quality);
        }
    }

    public override void _EnterTree()
    {
        settings ??= GameSettings.From(this);
        if (!subscribed && settings != null)
        {
            settings.QualityChanged += OnQualityChanged;
            subscribed = true;
        }

        if (worldEnvironment != null && directionalLight != null && settings != null)
        {
            ArenaEnvironmentBuilder.ApplyQuality(worldEnvironment, directionalLight, settings.Quality);
        }
    }

    public override void _ExitTree()
    {
        if (subscribed && settings != null)
        {
            settings.QualityChanged -= OnQualityChanged;
            subscribed = false;
        }
    }

    private void OnQualityChanged(QualityPreset preset)
    {
        if (worldEnvironment == null || !GodotObject.IsInstanceValid(worldEnvironment) ||
            directionalLight == null || !GodotObject.IsInstanceValid(directionalLight))
        {
            return;
        }

        ArenaEnvironmentBuilder.ApplyQuality(worldEnvironment, directionalLight, preset);
    }
}

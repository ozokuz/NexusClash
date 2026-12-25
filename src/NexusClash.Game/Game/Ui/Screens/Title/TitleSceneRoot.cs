using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Systems.Lan;
using NexusClash.World;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Root of title_scene.tscn. The scene authors the low-poly Cyan vs Orange TitleDiorama, the
/// orbiting 55° camera, NexusClashAudio and the title menu; the root adds the arena's
/// lighting and vignette, in the look of the default Environment.
/// </summary>
public sealed partial class TitleSceneRoot : Node3D
{
    [Export] private Camera3D _mainCamera = null!;
    [Export] private TitleCameraOrbit _cameraOrbit = null!;
    [Export] private Node3D _diorama = null!;
    [Export] private TitleScreenController _titleController = null!;

    public Node3D Diorama => _diorama;
    public ArenaEnvironmentResult? Environment { get; private set; }
    public Camera3D MainCamera => _mainCamera;
    public TitleCameraOrbit CameraOrbit => _cameraOrbit;
    public NexusClashAudio? Audio => NexusClashAudio.From(this);
    public TitleScreenController TitleController => _titleController;

    /// <summary>Instances title_scene.tscn (the scene <see cref="SceneRoutes"/> loads).</summary>
    public static TitleSceneRoot Instantiate()
    {
        return ResourceCache.Load<PackedScene>(SceneRoutes.TitleScenePath).Instantiate<TitleSceneRoot>();
    }

    public override void _Ready()
    {
        Environment = ArenaEnvironmentBuilder.Build(this, MatchConfig.AvailableEnvironments[0].Look!);
        _titleController.EnsureTitleUi();
        LanLoopbackTestDriver.BootstrapIfRequested(GetTree());
    }
}

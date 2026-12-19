using Godot;
using NexusClash.App;
using NexusClash.Systems.Lan;
using NexusClash.World;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Root of title_scene.tscn. The scene authors the low-poly Cyan vs Orange TitleDiorama, the
/// orbiting 55° camera, NexusClashAudio and the title menu; the root adds the shared arena
/// environment (lighting and vignette), which stays code-built with the arena.
/// </summary>
public sealed partial class TitleSceneRoot : Node3D
{
    [Export] private Camera3D mainCamera = null!;
    [Export] private TitleCameraOrbit cameraOrbit = null!;
    [Export] private Node3D diorama = null!;
    [Export] private TitleScreenController titleController = null!;

    public Node3D Diorama => diorama;
    public ArenaEnvironmentResult? Environment { get; private set; }
    public Camera3D MainCamera => mainCamera;
    public TitleCameraOrbit CameraOrbit => cameraOrbit;
    public NexusClashAudio? Audio => NexusClashAudio.From(this);
    public TitleScreenController TitleController => titleController;

    /// <summary>Instances title_scene.tscn (the scene <see cref="SceneRoutes"/> loads).</summary>
    public static TitleSceneRoot Instantiate()
    {
        return ResourceCache.Load<PackedScene>(SceneRoutes.TitleScenePath).Instantiate<TitleSceneRoot>();
    }

    public override void _Ready()
    {
        Environment = ArenaEnvironmentBuilder.Build(this);
        titleController.EnsureTitleUi();
        LanLoopbackTestDriver.BootstrapIfRequested(GetTree());
    }
}

using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Bot;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;

namespace NexusClash.World;

/// <summary>References to the nodes and systems created by <see cref="ArenaBuilder.BuildArena"/>.</summary>
public sealed class ArenaBuildResult
{
    public MatchConfig Config { get; init; } = null!;
    public GeneratedMap Map { get; init; } = null!;
    public Node3D ArenaRoot { get; init; } = null!;
    public NavigationRegion3D NavigationRegion { get; init; } = null!;
    public MapGround Ground { get; init; } = null!;
    public Node3D StaticTerrainRoot { get; init; } = null!;
    public Node3D BuildingsRoot { get; init; } = null!;
    public Node3D DepositsRoot { get; init; } = null!;
    public Node3D RobotsRoot { get; init; } = null!;
    public Building PlayerHq { get; init; } = null!;
    public Building OrangeHq { get; init; } = null!;
    public Camera3D MainCamera { get; init; } = null!;
    public RtsCameraController CameraController { get; init; } = null!;
    public MatchController MatchController { get; init; } = null!;
    public FogOfWarSystem FogOfWar { get; init; } = null!;
    public BotController BotController { get; init; } = null!;
    public BuildingPlacementController PlacementController { get; init; } = null!;
    public HumanPlayerInput PlayerInput { get; init; } = null!;
    public ArenaEnvironmentResult Environment { get; init; } = null!;
}

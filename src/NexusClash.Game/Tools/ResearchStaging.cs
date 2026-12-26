using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.World;
using static NexusClash.Tools.LogisticsStaging;

namespace NexusClash.Tools;

/// <summary>
/// Shots of the models that Long Combined studies with and that its technologies build, before its systems place
/// them, with what each can show. Part of <see cref="ParityShotStaging"/>; it holds no rules.
/// </summary>
internal static class ResearchStaging
{
    public const string StudyShot = "entity_research_study";
    public const string StudyBacksShot = "entity_research_study_backs";

    private const string Buildings = "res://Game/Entities/Buildings/";

    /// <summary>How far the camera is from what <paramref name="shotId"/> shows; null for a shot of another staging.</summary>
    public static float? DistanceOf(string shotId) => shotId switch
    {
        StudyShot or StudyBacksShot => 20f,
        _ => null,
    };

    public static void Stage(ArenaBuildResult arena, Node3D container, Vector3 spot, string shotId)
    {
        if (DistanceOf(shotId) is null)
        {
            return;
        }

        foreach (Deposit deposit in arena.MatchController.Deposits.Where(deposit => deposit.GlobalPosition.DistanceTo(spot) < 22f))
        {
            deposit.Visible = false;
        }

        switch (shotId)
        {
            case StudyShot:
            case StudyBacksShot:
                StageStudy(arena, container, spot, shotId == StudyBacksShot ? 180f : 0f);
                break;
        }
    }

    private static void StageStudy(ArenaBuildResult arena, Node3D container, Vector3 spot, float yaw)
    {
        Node3D hall = Add(container, Buildings + "StudyHall/study_hall.tscn", spot, yaw, SideId.Cyan);
        Person(arena, container, Part<Node3D>(hall, "DeskPoint1"), SideId.Cyan);
        Person(arena, container, Part<Node3D>(hall, "DoorPoint"), SideId.Cyan);
    }

    private static void Person(ArenaBuildResult arena, Node3D container, Node3D at, SideId side) =>
        ArenaBuilder.CreateUnitNode(side, new DefinitionId("human_worker"), at.GlobalPosition, at.GlobalRotation.Y + Mathf.Pi, arena.Config, container);
}

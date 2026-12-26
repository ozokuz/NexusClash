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
        StudyShot or StudyBacksShot => 26f,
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

    /// <summary>Every place of study, from the default camera and from in front, with what each can show in a second row.</summary>
    private static void StageStudy(ArenaBuildResult arena, Node3D container, Vector3 spot, float yaw)
    {
        Vector3 At(float x, float z) => spot + new Vector3(x, 0f, z);
        Node3D hall = Add(container, Buildings + "StudyHall/study_hall.tscn", At(-9f, -4f), yaw, SideId.Cyan);
        Person(arena, container, Part<Node3D>(hall, "DeskPoint1"), SideId.Cyan);
        Person(arena, container, Part<Node3D>(hall, "DoorPoint"), SideId.Cyan);
        Add(container, Buildings + "StudyHall/great_study_hall.tscn", At(-3.5f, -4f), yaw, SideId.Orange);
        Add(container, Buildings + "Observatory/observatory.tscn", At(1.5f, -4f), yaw, SideId.Cyan);
        Node3D shut = Add(container, Buildings + "Observatory/observatory.tscn", At(6f, -4f), yaw, SideId.Orange);
        Part<Node3D>(shut, "Shutter").Visible = true;
        Part<Node3D>(shut, "Telescope").Visible = false;
        Part<Node3D>(shut, "Dome").RotationDegrees = new Vector3(0f, 40f, 0f);

        Node3D open = Add(container, Buildings + "ArchiveVault/archive_vault.tscn", At(-9f, 2f), yaw, SideId.Orange);
        Part<Node3D>(open, "Door").RotationDegrees = new Vector3(0f, 165f, 0f);
        Part<Node3D>(open, "Full").Visible = false;
        Add(container, Buildings + "ArchiveVault/archive_vault_rock.tscn", At(-3.5f, 2f), yaw, SideId.Cyan);
        Add(container, Buildings + "TestingRange/testing_range.tscn", At(2.5f, 2f), yaw, SideId.Cyan);
        Node3D engine = Add(container, Buildings + "TestingRange/testing_range.tscn", At(8.5f, 2f), yaw, SideId.Orange);
        Part<Node3D>(engine, "Gun").Visible = false;
        Part<Node3D>(engine, "Engine").Visible = true;

        Node3D laboratory = Add(container, Buildings + "FieldLaboratory/field_laboratory.tscn", At(10f, -4f), yaw, SideId.Cyan);
        Person(arena, container, Part<Node3D>(laboratory, "ScopePoint"), SideId.Cyan);
        Node3D packed = Add(container, Buildings + "FieldLaboratory/field_laboratory_packed.tscn", At(-6f, 6f), yaw + 90f, SideId.Cyan);
        Person(arena, container, Part<Node3D>(packed, "CarryPoint1"), SideId.Cyan);
        Person(arena, container, Part<Node3D>(packed, "CarryPoint2"), SideId.Cyan);
        Node3D parcels = Add(container, "res://Game/Entities/Parcels/parcels.tscn", At(-5f, 6f), 0f, SideId.Cyan);
        Paint(Part<Node3D>(parcels, "Paper"), "clothes");
        Paint(Part<Node3D>(parcels, "Sample"), "metal");
    }

    private static void Person(ArenaBuildResult arena, Node3D container, Node3D at, SideId side) =>
        ArenaBuilder.CreateUnitNode(side, new DefinitionId("human_worker"), at.GlobalPosition, at.GlobalRotation.Y + Mathf.Pi, arena.Config, container);
}

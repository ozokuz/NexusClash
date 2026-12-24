using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Tests.Shared;

/// <summary>Views of Host entities as a LAN Guest receives them, for tests that draw one directly.</summary>
public static class TestViews
{
    public static RobotView Robot(int id, SideId side, DefinitionId type, Vector3 position, int hp = 100) =>
        new(new EntityId(id), side, type, type == RobotIds.Worker, position.ToNumerics(), 0f, hp, hp, false, null);

    public static BuildingView Building(
        int id, SideId side, DefinitionId type, Vector3 position, int hp, int maxHp, bool underConstruction = false, float progress = 1f) =>
        new(new EntityId(id), side, type, position.ToNumerics(), 0f, System.Numerics.Vector2.Zero, false,
            hp, maxHp, underConstruction, progress, false, 0f, null);

    public static DepositView Deposit(int id, RawResourceType good, Vector3 position, int maxYield, int yield) =>
        new(new EntityId(id), good, position.ToNumerics(), maxYield, yield, true);
}

using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>Spawns, updates, hides, and despawns replicated proxy entities on the LAN Guest.</summary>
internal static class MatchReplicationProxy
{
    public static Robot SpawnRobotProxy(
        MatchController owner,
        MatchNetIdRegistry netIds,
        Dictionary<SideId, SideState> sides,
        MatchConfig? config,
        Node3D? robotsContainer,
        FogOfWarSystem? fogOfWar,
        int netId,
        SideId side,
        RobotType type,
        Vector3 worldPosition,
        float yawRadians)
    {
        Node parent = robotsContainer ?? (Node)owner;
        Robot robot = ArenaBuilder.CreateRobotNode(side, type, worldPosition, yawRadians, config, parent);
        robot.Name = $"{side}_{type}_Net{netId}";
        robot.SetNetId(netId);
        robot.SetNetworkProxyMode(true);
        if (robot.IsInsideTree())
        {
            robot.GlobalPosition = worldPosition;
            robot.GlobalRotation = new Vector3(0f, yawRadians, 0f);
        }
        else
        {
            robot.Position = worldPosition;
            robot.Rotation = new Vector3(0f, yawRadians, 0f);
        }

        netIds.SetRobot(netId, robot);
        sides[side].RegisterRobot(robot);

        if (fogOfWar != null && fogOfWar.IsInitialized)
        {
            SideId local = owner.LocalSide;
            bool visible = side == local || fogOfWar.IsFullMapRevealEnabled
                || fogOfWar.IsEntityVisibleTo(local, robot);
            robot.SetVisibleToPlayer(visible);
        }

        return robot;
    }

    public static void DespawnRobotProxy(
        MatchNetIdRegistry netIds,
        Dictionary<SideId, SideState> sides,
        int netId)
    {
        if (!netIds.RemoveRobot(netId, out Robot? robot) || robot == null || !GodotObject.IsInstanceValid(robot))
        {
            return;
        }

        if (sides.TryGetValue(robot.Side, out SideState? side))
        {
            side.UnregisterRobot(robot);
        }

        robot.QueueFree();
    }

    /// <summary>
    /// The NetId of <paramref name="side"/>'s starting HQ on the Host: the match makes the Map's HQs
    /// before anything else, in Seat order, so it is the Seat number, 1 to 4. A Guest's match holds
    /// no Map entities to read it from (until it runs the simulation itself, #24).
    /// </summary>
    internal static int HostStartingHqNetId(SideId side) => (int)side + 1;

    public static void ApplyBuildingProxy(
        MatchController owner,
        MatchNetIdRegistry netIds,
        Dictionary<SideId, SideState> sides,
        MatchConfig? config,
        IReadOnlyDictionary<SideId, Building> hqs,
        Node3D? buildingsContainer,
        LanBuildingState state)
    {
        if (netIds.TryGetBuilding(state.NetId, out Building? existing) && existing != null && GodotObject.IsInstanceValid(existing))
        {
            existing.ApplyReplicatedState(state.CurrentHp, state.MaxHp, state.IsUnderConstruction, state.ConstructionProgress, state.ActiveBuilderCount);
            return;
        }

        // Re-activate scene HQ when it enters Guest's Current sight; a built HQ is an ordinary proxy.
        if (state.Type == BuildingType.HQ && state.NetId == HostStartingHqNetId(state.Side))
        {
            Building? sceneHq = hqs.GetValueOrDefault(state.Side);
            if (sceneHq != null && GodotObject.IsInstanceValid(sceneHq))
            {
                sceneHq.Visible = true;
                if (sceneHq.HitBody != null && GodotObject.IsInstanceValid(sceneHq.HitBody))
                {
                    sceneHq.HitBody.CollisionLayer = 1;
                    sceneHq.HitBody.CollisionMask = 1;
                }
                sceneHq.SetNetId(state.NetId);
                netIds.SetBuilding(state.NetId, sceneHq);
                sides[state.Side].RegisterBuilding(sceneHq);
                sceneHq.ApplyReplicatedState(state.CurrentHp, state.MaxHp, state.IsUnderConstruction, state.ConstructionProgress, state.ActiveBuilderCount);
                return;
            }
        }

        Node container = buildingsContainer ?? (Node)owner;
        Building building = ArenaBuilder.CreateBuildingNode(
            $"{state.Side}_{state.Type}_Net{state.NetId}",
            state.Position,
            state.Side,
            state.Type,
            config,
            container,
            startUnderConstruction: true);
        building.SetNetworkProxyMode(true);
        building.SetNetId(state.NetId);
        building.ApplyReplicatedState(state.CurrentHp, state.MaxHp, state.IsUnderConstruction, state.ConstructionProgress, state.ActiveBuilderCount);
        netIds.SetBuilding(state.NetId, building);
        sides[state.Side].RegisterBuilding(building);
    }

    public static void DespawnOrHideBuildingProxy(
        MatchNetIdRegistry netIds,
        Dictionary<SideId, SideState> sides,
        int netId)
    {
        if (!netIds.RemoveBuilding(netId, out Building? building) || building == null || !GodotObject.IsInstanceValid(building))
        {
            return;
        }

        if (sides.TryGetValue(building.Side, out SideState? side))
        {
            side.UnregisterBuilding(building);
        }

        if (building.Type == BuildingType.HQ && netId == HostStartingHqNetId(building.Side))
        {
            // Keep scene HQ instance so it can reappear cleanly if scouted again.
            building.SetVisibleToPlayer(false);
            building.Visible = false;
            if (building.HitBody != null && GodotObject.IsInstanceValid(building.HitBody))
            {
                building.HitBody.CollisionLayer = 0;
                building.HitBody.CollisionMask = 0;
            }
            return;
        }

        building.QueueFree();
    }

    public static void ApplyDepositProxy(
        MatchController owner,
        MatchNetIdRegistry netIds,
        MatchConfig? config,
        List<Deposit> deposits,
        ref Node3D? depositsContainer,
        FogOfWarSystem? fogOfWar,
        LanDepositState state)
    {
        if (netIds.TryGetDeposit(state.NetId, out Deposit? existing) && existing != null && GodotObject.IsInstanceValid(existing))
        {
            existing.ApplyReplicatedYield(state.RemainingYield);
            return;
        }

        Node3D container = depositsContainer ??= CreateDepositsContainer(owner);

        GoodDefinition definition = config?.GetGoodDefinition(state.ResourceType.ToGoodType())
            ?? Deposit.GetGoodDefinition(state.ResourceType);
        var deposit = Deposit.Instantiate(state.ResourceType, definition);
        deposit.Name = $"Deposit_{state.ResourceType}_Net{state.NetId}";
        deposit.Position = state.Position;
        deposit.ConfigureProxy(state.MaxYield, state.Footprint);
        deposit.SetNetId(state.NetId);
        container.AddChild(deposit);
        deposit.ApplyReplicatedYield(state.RemainingYield);

        netIds.SetDeposit(state.NetId, deposit);
        deposits.Add(deposit);
        if (fogOfWar != null && fogOfWar.IsInitialized)
        {
            fogOfWar.MarkDepositDiscoveredForLocalPlayer(deposit);
        }
    }

    public static void ConfigureHiddenEnemyHqOnGuest(Building? hq, SideId side, MatchConfig? config)
    {
        if (hq == null)
        {
            return;
        }

        hq.ConfigureBuilding(side, BuildingType.HQ, hq.FootprintSize, config);
        hq.SetNetworkProxyMode(true);
        hq.SetNetId(HostStartingHqNetId(side));
        hq.SetVisibleToPlayer(false);
        hq.Visible = false;
        if (hq.HitBody != null && GodotObject.IsInstanceValid(hq.HitBody))
        {
            hq.HitBody.CollisionLayer = 0;
            hq.HitBody.CollisionMask = 0;
        }
    }

    private static Node3D CreateDepositsContainer(MatchController owner)
    {
        Node3D container = new() { Name = "Deposits" };
        owner.AddChild(container);
        return container;
    }
}

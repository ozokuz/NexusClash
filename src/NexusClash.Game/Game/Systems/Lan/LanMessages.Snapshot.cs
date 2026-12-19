using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Simulation.Robots;

namespace NexusClash.Systems.Lan;

public static partial class LanMessages
{
    public static void WriteStateSnapshot(LanPacketWriter writer, LanStateSnapshot snapshot)
    {
        writer.Write(snapshot.Sequence);
        writer.Write(snapshot.GuestStockpile.Wood);
        writer.Write(snapshot.GuestStockpile.Ore);
        writer.Write(snapshot.GuestStockpile.Crystal);
        writer.Write(snapshot.GuestStockpile.Metal);
        writer.Write(snapshot.GuestStockpile.Ammo);
        writer.Write(snapshot.GuestReservedRobotSlots);

        int robotCount = snapshot.Robots.Count;
        writer.Write(robotCount);
        for (int i = 0; i < robotCount; i++)
        {
            LanRobotState r = snapshot.Robots[i];
            writer.Write(r.NetId);
            writer.Write((byte)r.Side);
            writer.Write((byte)r.Type);
            writer.Write(r.Position);
            writer.Write(r.RotationY);
            writer.Write(r.CurrentHp);
            writer.Write(r.MaxHp);
            writer.Write(r.IsMoving);
            writer.Write((byte)r.WorkerState);
            writer.Write((byte)r.CargoType);
            writer.Write(r.CargoAmount);
            writer.Write(r.AssignedStationNetId);
            writer.Write(r.AssignedConstructionSiteNetId);
            writer.Write(r.IsOneTimeDelivery);
            writer.Write((byte)r.CombatState);
            writer.Write(r.CurrentAmmo);
            writer.Write(r.MagazineCapacity);
            writer.Write(r.CombatStatusNote ?? string.Empty);
            writer.Write(r.AutoRearm);
        }

        int buildingCount = snapshot.Buildings.Count;
        writer.Write(buildingCount);
        for (int i = 0; i < buildingCount; i++)
        {
            LanBuildingState b = snapshot.Buildings[i];
            writer.Write(b.NetId);
            writer.Write((byte)b.Side);
            writer.Write((byte)b.Type);
            writer.Write(b.Position);
            writer.Write(b.Footprint);
            writer.Write(b.CurrentHp);
            writer.Write(b.MaxHp);
            writer.Write(b.IsUnderConstruction);
            writer.Write(b.ConstructionProgress);
            writer.Write(b.ActiveBuilderCount);
            writer.Write(b.IsDeconstructing);
            writer.Write(b.DeconstructProgress);
            writer.Write(b.UnderAttackSecondsRemaining);
        }

        int depositCount = snapshot.Deposits.Count;
        writer.Write(depositCount);
        for (int i = 0; i < depositCount; i++)
        {
            LanDepositState d = snapshot.Deposits[i];
            writer.Write(d.NetId);
            writer.Write((byte)d.ResourceType);
            writer.Write(d.Position);
            writer.Write(d.Footprint);
            writer.Write(d.MaxYield);
            writer.Write(d.RemainingYield);
        }

        int autoFactoryCount = snapshot.GuestAutoFactories.Count;
        writer.Write(autoFactoryCount);
        for (int i = 0; i < autoFactoryCount; i++)
        {
            LanAutoFactoryState af = snapshot.GuestAutoFactories[i];
            writer.Write(af.BuildingNetId);
            writer.Write(af.IsPaused);
            writer.Write(af.IsProducing);
            writer.Write(af.CycleDuration);
            writer.Write(af.CycleElapsed);
            writer.Write(af.BlockReason ?? string.Empty);
        }

        int robotFactoryCount = snapshot.GuestRobotFactories.Count;
        writer.Write(robotFactoryCount);
        for (int i = 0; i < robotFactoryCount; i++)
        {
            LanRobotFactoryState rf = snapshot.GuestRobotFactories[i];
            writer.Write(rf.BuildingNetId);
            writer.Write(rf.IsPaused);
            writer.Write(rf.HasActiveBuild);
            writer.Write((byte)rf.ActiveRobotType);
            writer.Write(rf.BuildDuration);
            writer.Write(rf.BuildElapsed);
            writer.Write((byte)rf.BlockReason);
            writer.Write(rf.BlockMessage ?? string.Empty);
            int waitingCount = rf.WaitingQueue != null ? rf.WaitingQueue.Count : 0;
            writer.Write(waitingCount);
            for (int w = 0; w < waitingCount; w++)
            {
                writer.Write((byte)rf.WaitingQueue![w]);
            }
        }

        WriteSideStockpiles(writer, snapshot.SideStockpiles);
        WriteOrderRoutes(writer, snapshot.GuestOrderRoutes);
    }

    public static void ReadStateSnapshot(LanPacketReader reader, LanStateSnapshot snapshot)
    {
        snapshot.Clear();
        snapshot.Sequence = reader.ReadUInt32();
        int wood = reader.ReadInt32();
        int ore = reader.ReadInt32();
        int crystal = reader.ReadInt32();
        int metal = reader.ReadInt32();
        int ammo = reader.ReadInt32();
        snapshot.GuestReservedRobotSlots = reader.ReadInt32();
        snapshot.GuestStockpile = new GoodAmounts(wood, ore, crystal, metal, ammo);

        int robotCount = reader.ReadInt32();
        for (int i = 0; i < robotCount; i++)
        {
            int netId = reader.ReadInt32();
            byte sideByte = reader.ReadByte();
            byte typeByte = reader.ReadByte();
            Vector3 pos = reader.ReadVector3();
            float rotY = reader.ReadSingle();
            int hp = reader.ReadInt32();
            int maxHp = reader.ReadInt32();
            bool isMoving = reader.ReadBool();
            byte workerStateByte = reader.ReadByte();
            byte cargoTypeByte = reader.ReadByte();
            int cargoAmount = reader.ReadInt32();
            int assignedStationNetId = reader.ReadInt32();
            int assignedConstructionSiteNetId = reader.ReadInt32();
            bool isOneTimeDelivery = reader.ReadBool();
            byte combatStateByte = reader.ReadByte();
            int currentAmmo = reader.ReadInt32();
            int magazineCapacity = reader.ReadInt32();
            string combatStatusNote = reader.ReadString();
            bool autoRearm = reader.ReadBool();

            snapshot.Robots.Add(new LanRobotState
            {
                NetId = netId,
                Side = (SideId)sideByte,
                Type = (RobotType)typeByte,
                Position = pos,
                RotationY = rotY,
                CurrentHp = hp,
                MaxHp = maxHp,
                IsMoving = isMoving,
                WorkerState = (WorkerState)workerStateByte,
                CargoType = (RawResourceType)cargoTypeByte,
                CargoAmount = cargoAmount,
                AssignedStationNetId = assignedStationNetId,
                AssignedConstructionSiteNetId = assignedConstructionSiteNetId,
                IsOneTimeDelivery = isOneTimeDelivery,
                CombatState = (CombatRobotState)combatStateByte,
                CurrentAmmo = currentAmmo,
                MagazineCapacity = magazineCapacity,
                CombatStatusNote = combatStatusNote ?? string.Empty,
                AutoRearm = autoRearm
            });
        }

        int buildingCount = reader.ReadInt32();
        for (int i = 0; i < buildingCount; i++)
        {
            int netId = reader.ReadInt32();
            byte sideByte = reader.ReadByte();
            byte typeByte = reader.ReadByte();
            Vector3 pos = reader.ReadVector3();
            Vector2 footprint = reader.ReadVector2();
            int hp = reader.ReadInt32();
            int maxHp = reader.ReadInt32();
            bool underConstruction = reader.ReadBool();
            float progress = reader.ReadSingle();
            int activeBuilderCount = reader.ReadInt32();
            bool deconstructing = reader.ReadBool();
            float deconstructProgress = reader.ReadSingle();
            float underAttackSeconds = reader.ReadSingle();

            snapshot.Buildings.Add(new LanBuildingState
            {
                NetId = netId,
                Side = (SideId)sideByte,
                Type = (BuildingType)typeByte,
                Position = pos,
                Footprint = footprint,
                CurrentHp = hp,
                MaxHp = maxHp,
                IsUnderConstruction = underConstruction,
                ConstructionProgress = progress,
                ActiveBuilderCount = activeBuilderCount,
                IsDeconstructing = deconstructing,
                DeconstructProgress = deconstructProgress,
                UnderAttackSecondsRemaining = underAttackSeconds
            });
        }

        int depositCount = reader.ReadInt32();
        for (int i = 0; i < depositCount; i++)
        {
            int netId = reader.ReadInt32();
            byte resourceByte = reader.ReadByte();
            Vector3 pos = reader.ReadVector3();
            Vector2 footprint = reader.ReadVector2();
            int maxYield = reader.ReadInt32();
            int remainingYield = reader.ReadInt32();

            snapshot.Deposits.Add(new LanDepositState
            {
                NetId = netId,
                ResourceType = (RawResourceType)resourceByte,
                Position = pos,
                Footprint = footprint,
                MaxYield = maxYield,
                RemainingYield = remainingYield
            });
        }

        int autoFactoryCount = reader.ReadInt32();
        for (int i = 0; i < autoFactoryCount; i++)
        {
            int buildingNetId = reader.ReadInt32();
            bool isPaused = reader.ReadBool();
            bool isProducing = reader.ReadBool();
            float cycleDuration = reader.ReadSingle();
            float cycleElapsed = reader.ReadSingle();
            string blockReason = reader.ReadString();

            snapshot.GuestAutoFactories.Add(new LanAutoFactoryState
            {
                BuildingNetId = buildingNetId,
                IsPaused = isPaused,
                IsProducing = isProducing,
                CycleDuration = cycleDuration,
                CycleElapsed = cycleElapsed,
                BlockReason = blockReason
            });
        }

        int robotFactoryCount = reader.ReadInt32();
        for (int i = 0; i < robotFactoryCount; i++)
        {
            int buildingNetId = reader.ReadInt32();
            bool isPaused = reader.ReadBool();
            bool hasActiveBuild = reader.ReadBool();
            byte activeRobotTypeByte = reader.ReadByte();
            float buildDuration = reader.ReadSingle();
            float buildElapsed = reader.ReadSingle();
            byte blockReasonByte = reader.ReadByte();
            string blockMessage = reader.ReadString();
            int waitingCount = reader.ReadInt32();
            List<RobotType> waiting = new(waitingCount);
            for (int w = 0; w < waitingCount; w++)
            {
                waiting.Add((RobotType)reader.ReadByte());
            }

            snapshot.GuestRobotFactories.Add(new LanRobotFactoryState
            {
                BuildingNetId = buildingNetId,
                IsPaused = isPaused,
                HasActiveBuild = hasActiveBuild,
                ActiveRobotType = (RobotType)activeRobotTypeByte,
                BuildDuration = buildDuration,
                BuildElapsed = buildElapsed,
                BlockReason = (RobotProductionBlockReason)blockReasonByte,
                BlockMessage = blockMessage,
                WaitingQueue = waiting
            });
        }

        ReadSideStockpiles(reader, snapshot.SideStockpiles);
        ReadOrderRoutes(reader, snapshot.GuestOrderRoutes);
    }

    /// <summary>Every Side's Stockpile, sent to Spectators only (ADR 0005 keeps a player's own private).</summary>
    private static void WriteSideStockpiles(LanPacketWriter writer, List<LanSideStockpileState> stockpiles)
    {
        writer.Write((byte)stockpiles.Count);
        foreach (LanSideStockpileState state in stockpiles)
        {
            writer.Write((byte)state.Side);
            writer.Write(state.Stockpile.Wood);
            writer.Write(state.Stockpile.Ore);
            writer.Write(state.Stockpile.Crystal);
            writer.Write(state.Stockpile.Metal);
            writer.Write(state.Stockpile.Ammo);
            writer.Write(state.ReservedRobotSlots);
        }
    }

    private static void ReadSideStockpiles(LanPacketReader reader, List<LanSideStockpileState> stockpiles)
    {
        int count = reader.ReadByte();
        for (int i = 0; i < count; i++)
        {
            var side = (SideId)reader.ReadByte();
            GoodAmounts amounts = new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            stockpiles.Add(new LanSideStockpileState(side, amounts, reader.ReadInt32()));
        }
    }
}

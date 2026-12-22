using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Net;

/// <summary>
/// A LAN Guest asks the Host's match whether its Side could place <paramref name="Building"/> at
/// <paramref name="Placement"/>: what the Guest's view cannot tell, whether the Team's Idle Robots
/// there have room to step off (#54).
/// </summary>
public readonly record struct PlacementQuery(DefinitionId Building, BuildPlacement Placement);

/// <summary>
/// The Host's answer to a <see cref="PlacementQuery"/>: its match's placement check at
/// <paramref name="Tick"/>, as <see cref="Match.CheckPlacement(SideId, DefinitionId, BuildPlacement)"/> gave it.
/// </summary>
public readonly record struct PlacementAnswer(PlacementQuery Query, long Tick, PlacementRejection Rejection, ValueList<EntityId> RobotsToMove);

/// <summary>Writes and reads <see cref="PlacementQuery"/> and <see cref="PlacementAnswer"/>.</summary>
public static class PlacementQueryCodec
{
    public static void Write(PacketWriter writer, PlacementQuery query)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        writer.Write(query.Building);
        writer.Write(query.Placement.GridX);
        writer.Write(query.Placement.GridZ);
        writer.Write((byte)query.Placement.Rotation);
    }

    public static PlacementQuery ReadQuery(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        DefinitionId building = reader.ReadDefinitionId();
        return new PlacementQuery(building, new BuildPlacement(reader.ReadInt32(), reader.ReadInt32(), reader.ReadEnum<BuildRotation>()));
    }

    public static void Write(PacketWriter writer, PlacementAnswer answer)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        Write(writer, answer.Query);
        writer.Write(answer.Tick);
        writer.Write((byte)answer.Rejection);
        writer.WriteCount(answer.RobotsToMove.Count);
        foreach (EntityId robot in answer.RobotsToMove)
        {
            writer.Write(robot);
        }
    }

    public static PlacementAnswer ReadAnswer(PacketReader reader)
    {
        PlacementQuery query = ReadQuery(reader);
        long tick = reader.ReadInt64();
        PlacementRejection rejection = reader.ReadEnum<PlacementRejection>();
        var robots = new EntityId[reader.ReadCount()];
        for (int i = 0; i < robots.Length; i++)
        {
            robots[i] = reader.ReadEntityId();
        }

        return new PlacementAnswer(query, tick, rejection, [.. robots]);
    }
}

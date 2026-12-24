using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The Units inside a building, as its Team's view shows them.</summary>
public static partial class MatchViewCodec
{
    private static void WriteInterior(PacketWriter writer, InteriorView? interior)
    {
        writer.Write(interior != null);
        if (interior == null)
        {
            return;
        }

        writer.Write(interior.Places);
        writer.Write(interior.IsClosed);
        WriteOptional(writer, interior.CrewSpeed);
        writer.WriteCount(interior.Units.Count);
        foreach (InsideUnitView unit in interior.Units)
        {
            writer.Write(unit.Id);
            writer.Write(unit.Definition);
            writer.Write(unit.Hp);
            writer.Write(unit.MaxHp);
            WriteOptionalDefinition(writer, unit.Job);
            writer.Write(unit.Progress);
            writer.Write(unit.RemainingSeconds);
        }
    }

    private static InteriorView? ReadInterior(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        int places = reader.ReadInt32();
        bool closed = reader.ReadBool();
        float? crewSpeed = ReadOptionalFloat(reader);
        var units = new InsideUnitView[reader.ReadCount()];
        for (int i = 0; i < units.Length; i++)
        {
            units[i] = new InsideUnitView(
                reader.ReadEntityId(),
                reader.ReadDefinitionId(),
                reader.ReadInt32(),
                reader.ReadInt32(),
                ReadOptionalDefinition(reader),
                reader.ReadSingle(),
                reader.ReadSingle());
        }

        return new InteriorView(places, closed, [.. units], crewSpeed);
    }
}

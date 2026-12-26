using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>What goes on in a building: the Units inside, as its Team's view shows them, and the switch of recipes everyone sees.</summary>
public static partial class MatchViewCodec
{
    private static void WriteSwitch(PacketWriter writer, RecipeSwitchView? switching)
    {
        writer.Write(switching != null);
        if (switching != null)
        {
            writer.Write(switching.Recipe);
            writer.Write(switching.SecondsLeft);
        }
    }

    private static RecipeSwitchView? ReadSwitch(PacketReader reader) =>
        reader.ReadBool() ? new RecipeSwitchView(reader.ReadDefinitionId(), reader.ReadSingle()) : null;

    private static void WriteInterior(PacketWriter writer, InteriorView? interior)
    {
        writer.Write(interior != null);
        if (interior == null)
        {
            return;
        }

        writer.Write(interior.Places);
        writer.Write(interior.ShelterPlaces);
        writer.Write(interior.IsClosed);
        WriteOptional(writer, interior.CrewSpeed);
        writer.WriteCount(interior.Units.Count);
        foreach (InsideUnitView unit in interior.Units)
        {
            WriteInside(writer, unit);
        }
    }

    private static void WriteInside(PacketWriter writer, InsideUnitView unit)
    {
        writer.Write(unit.Id);
        writer.Write(unit.Definition);
        writer.Write(unit.Hp);
        writer.Write(unit.MaxHp);
        WriteOptionalDefinition(writer, unit.Job);
        writer.Write(unit.Progress);
        writer.Write(unit.RemainingSeconds);
        writer.Write(unit.RestSeconds);
        writer.Write(unit.IsHungry);
        writer.Write(unit.IsSheltering);
        WriteOptional(writer, unit.HurtSeconds);
        writer.Write(unit.IsGuest);
        WriteOptionalDefinition(writer, unit.WaitsFor);
    }

    private static InsideUnitView ReadInside(PacketReader reader) => new(
        reader.ReadEntityId(),
        reader.ReadDefinitionId(),
        reader.ReadInt32(),
        reader.ReadInt32(),
        ReadOptionalDefinition(reader),
        reader.ReadSingle(),
        reader.ReadSingle(),
        reader.ReadSingle(),
        reader.ReadBool(),
        reader.ReadBool(),
        ReadOptionalFloat(reader))
    {
        IsGuest = reader.ReadBool(),
        WaitsFor = ReadOptionalDefinition(reader),
    };

    private static InteriorView? ReadInterior(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        int places = reader.ReadInt32();
        int shelter = reader.ReadInt32();
        bool closed = reader.ReadBool();
        float? crewSpeed = ReadOptionalFloat(reader);
        var units = new InsideUnitView[reader.ReadCount()];
        for (int i = 0; i < units.Length; i++)
        {
            units[i] = ReadInside(reader);
        }

        return new InteriorView(places, closed, [.. units], crewSpeed) { ShelterPlaces = shelter };
    }
}

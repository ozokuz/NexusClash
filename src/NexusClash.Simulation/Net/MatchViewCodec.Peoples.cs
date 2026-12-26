using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Neutral peoples on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WritePeoples(PacketWriter writer, ValueList<PeopleView> peoples) => WriteAll(writer, peoples, people =>
    {
        writer.Write(people.Id);
        writer.Write(people.People);
        writer.Write(people.Ground);
        writer.Write(people.Building);
        writer.Write(people.Flag != null);
        if (people.Flag is SideId flag)
        {
            writer.Write(flag);
        }

        WriteAll(writer, people.Likings, liking =>
        {
            writer.Write(liking.Side);
            writer.Write(liking.Liking);
            writer.Write(liking.GrudgeCycles);
            WriteAll(writer, liking.Notes, note =>
            {
                writer.Write(note.Cycle);
                writer.Write((int)note.Reason);
                writer.Write(note.Liking);
                writer.Write(note.Wish);
            });
            WriteAll(writer, liking.Wishes, wish =>
            {
                writer.Write(wish.Have);
                writer.Write(wish.Want);
                writer.Write(wish.IsMet);
            });
        });
        writer.Write(people.IsRobbed);
        writer.Write(people.River != null);
        if (people.River is RiverView river)
        {
            writer.Write(river.From);
            writer.Write(river.To);
            writer.Write(river.Width);
            writer.Write(river.IsBack);
            writer.Write(river.CameIn);
            writer.Write(river.ComesIn);
        }
    });

    private static ValueList<PeopleView> ReadPeoples(PacketReader reader) => ReadAll(reader, () => new PeopleView(
        reader.ReadEntityId(),
        reader.ReadDefinitionId(),
        reader.ReadInt32(),
        reader.ReadEntityId(),
        reader.ReadBool() ? reader.ReadSide() : null,
        ReadAll(reader, () => new LikingView(
            reader.ReadSide(),
            reader.ReadInt32(),
            reader.ReadInt32(),
            ReadAll(reader, () => new PeopleNote(reader.ReadInt32(), (LikingReason)reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32())),
            ReadAll(reader, () => new WishProgress(reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool())))),
        reader.ReadBool())
    {
        River = reader.ReadBool() ? new RiverView(reader.ReadVector3(), reader.ReadVector3(), reader.ReadSingle(), reader.ReadBool(), reader.ReadInt32(), reader.ReadInt32()) : null,
    });
}

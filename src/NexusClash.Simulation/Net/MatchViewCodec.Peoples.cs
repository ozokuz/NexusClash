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
            writer.WriteOptional(liking.LastGift);
        });
        writer.Write(people.IsRobbed);
        writer.WriteOptional(people.Foreseen);
        writer.Write(people.Envoy != null);
        if (people.Envoy is EnvoyView envoy)
        {
            writer.Write(envoy.Side);
            writer.Write(envoy.Unit);
            writer.Write(envoy.Good);
            writer.Write(envoy.Amount);
            writer.Write(envoy.FavoursLeft);
        }

        WriteAll(writer, people.Favours, favour =>
        {
            writer.Write((int)favour.Kind);
            writer.Write(favour.For);
            writer.Write(favour.Against);
            writer.Write(favour.Cycles);
        });
        writer.Write(people.Court != null);
        if (people.Court is CourtView court)
        {
            WriteAll(writer, court.Offences, offence => WriteOffence(writer, offence));
            WriteAll(writer, court.Cases, each =>
            {
                writer.Write(each.Case.Id);
                writer.Write(each.Case.By);
                WriteOffence(writer, each.Case.Offence);
                writer.Write(each.Case.Cycle);
                writer.Write(each.Cycles);
            });
            WriteAll(writer, court.Debts, debt =>
            {
                writer.Write(debt.From);
                writer.Write(debt.To);
                writer.Write(debt.Good);
                writer.Write(debt.Amount);
            });
        }

        writer.Write(people.Truce != null);
        if (people.Truce is TruceView truce)
        {
            writer.Write(truce.IsReady);
            writer.Write(truce.Place != null);
            if (truce.Place is System.Numerics.Vector3 place)
            {
                writer.Write(place);
            }

            writer.Write(truce.ComesIn);
            writer.Write(truce.LeavesIn);
        }

        writer.Write(people.Stage != null);
        if (people.Stage is StageView stage)
        {
            writer.Write(stage.Host);
            writer.Write(stage.Last);
            writer.Write(stage.Crowd);
            writer.Write(stage.Wanted);
            writer.Write(stage.IsShow);
            writer.Write(stage.WasFull);
            writer.Write(stage.CyclesLeft);
        }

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
            ReadAll(reader, () => new WishProgress(reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool())))
        {
            LastGift = reader.ReadOptionalDefinitionId(),
        }),
        reader.ReadBool())
    {
        Foreseen = reader.ReadOptionalDefinitionId(),
        Envoy = reader.ReadBool() ? new EnvoyView(reader.ReadSide(), reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadInt32()) : null,
        Favours = ReadAll(reader, () => new FavourView((FavourKind)reader.ReadInt32(), reader.ReadSide(), reader.ReadOptionalSide(), reader.ReadInt32())),
        Court = reader.ReadBool()
            ? new CourtView(
                ReadAll(reader, () => ReadOffence(reader)),
                ReadAll(reader, () => new CaseView(new CourtCase(reader.ReadEntityId(), reader.ReadSide(), ReadOffence(reader), reader.ReadInt32()), reader.ReadInt32())),
                ReadAll(reader, () => new CourtDebt(reader.ReadSide(), reader.ReadSide(), reader.ReadDefinitionId(), reader.ReadInt32())))
            : null,
        Truce = reader.ReadBool() ? new TruceView(reader.ReadBool(), reader.ReadBool() ? reader.ReadVector3() : null, reader.ReadSingle(), reader.ReadSingle()) : null,
        Stage = reader.ReadBool()
            ? new StageView(reader.ReadOptionalSide(), reader.ReadOptionalSide(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool(), reader.ReadBool(), reader.ReadInt32())
            : null,
        River = reader.ReadBool() ? new RiverView(reader.ReadVector3(), reader.ReadVector3(), reader.ReadSingle(), reader.ReadBool(), reader.ReadInt32(), reader.ReadInt32()) : null,
    });

    private static void WriteOffence(PacketWriter writer, Offence offence)
    {
        writer.Write((int)offence.Kind);
        writer.Write(offence.By);
        writer.Write(offence.Against);
        writer.Write(offence.Good);
        writer.Write(offence.Amount);
        writer.Write(offence.Cycle);
    }

    private static Offence ReadOffence(PacketReader reader) => new((OffenceKind)reader.ReadInt32(), reader.ReadSide(), reader.ReadOwner(), reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadInt32());
}

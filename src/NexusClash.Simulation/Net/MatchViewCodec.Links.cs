using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Hoists, balloons and pipes on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteLinks(PacketWriter writer, ValueList<LinkView> links)
    {
        writer.WriteCount(links.Count);
        foreach (LinkView link in links)
        {
            writer.Write(link.Id);
            writer.Write(link.Side);
            writer.Write((byte)link.Kind);
            writer.Write(link.From);
            writer.Write(link.To);
            writer.Write(link.Share);
            WriteLoad(writer, link.Load);
            writer.Write((byte)(link.Trouble ?? 0));
            writer.WriteCompact(link.SecondsLeft);
            writer.Write(link.InAir != null);
            if (link.InAir is System.Numerics.Vector3 place)
            {
                writer.Write(place);
            }

            writer.WriteCompact(link.Hp);
            writer.WriteCompact(link.MaxHp);
            writer.Write(link.Detail != null);
            if (link.Detail is LinkDetail detail)
            {
                writer.Write(detail.A);
                writer.Write(detail.B);
                writer.WriteOptional(detail.Good);
                writer.WriteCompact(detail.ToA);
                writer.WriteCompact(detail.ToB);
                writer.WriteCount(detail.Choices.Count);
                foreach (DefinitionId good in detail.Choices)
                {
                    writer.Write(good);
                }

                writer.Write(detail.HostA);
                writer.Write(detail.HostB);
            }
        }
    }

    private static ValueList<LinkView> ReadLinks(PacketReader reader)
    {
        LinkView[] links = new LinkView[reader.ReadCount()];
        for (int i = 0; i < links.Length; i++)
        {
            LinkView link = new(
                reader.ReadEntityId(), reader.ReadSide(), reader.ReadEnum<LinkKind>(), reader.ReadVector3(), reader.ReadVector3(), reader.ReadSingle(), ReadLoad(reader), ReadTrouble(reader), (int)reader.ReadCompact());
            links[i] = link with
            {
                InAir = reader.ReadBool() ? reader.ReadVector3() : null,
                Hp = (int)reader.ReadCompact(),
                MaxHp = (int)reader.ReadCompact(),
                Detail = reader.ReadBool() ? ReadLinkDetail(reader) : null,
            };
        }

        return [.. links];
    }

    private static LinkTrouble? ReadTrouble(PacketReader reader)
    {
        byte trouble = reader.ReadByte();
        return trouble == 0 ? null
            : trouble <= (byte)LinkTrouble.NoGood ? (LinkTrouble)trouble
            : throw new System.IO.InvalidDataException($"No link has the trouble {trouble}.");
    }

    private static LinkDetail ReadLinkDetail(PacketReader reader)
    {
        LinkDetail detail = new(reader.ReadEntityId(), reader.ReadEntityId(), reader.ReadOptionalDefinitionId(), (int)reader.ReadCompact(), (int)reader.ReadCompact());
        DefinitionId[] choices = new DefinitionId[reader.ReadCount()];
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i] = reader.ReadDefinitionId();
        }

        return detail with { Choices = [.. choices], HostA = reader.ReadEntityId(), HostB = reader.ReadEntityId() };
    }
}

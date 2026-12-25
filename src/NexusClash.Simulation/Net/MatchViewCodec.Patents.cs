using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The Auction House and Patents on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteAuctionHouse(PacketWriter writer, AuctionHouseView? house)
    {
        writer.Write(house != null);
        if (house == null)
        {
            return;
        }

        writer.Write(house.Current != null);
        if (house.Current is AuctionView auction)
        {
            writer.Write(auction.Id);
            writer.Write((byte)auction.Kind);
            writer.WriteOptional(auction.Patent);
            writer.Write(auction.SecondsLeft);
            writer.Write(auction.Leader);
            writer.Write(auction.Bid.Hundredths);
            writer.Write(auction.NextBid.Hundredths);
        }

        writer.WriteCount(house.Upcoming.Count);
        foreach (UpcomingLotView lot in house.Upcoming)
        {
            writer.Write((byte)lot.Kind);
            writer.WriteOptional(lot.Patent);
            writer.Write(lot.SecondsToOpen);
        }

        writer.WriteCount(house.Patents.Count);
        foreach (PatentView patent in house.Patents)
        {
            writer.Write(patent.Patent);
            writer.Write(patent.Owner);
            writer.Write(patent.Licensee);
            writer.Write(patent.LicencePrice.Hundredths);
            writer.Write(patent.Offer?.To);
            writer.Write(patent.Offer?.Each.Hundredths ?? 0L);
        }
    }

    private static AuctionHouseView? ReadAuctionHouse(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        AuctionView? current = reader.ReadBool()
            ? new AuctionView(
                reader.ReadEntityId(), reader.ReadEnum<LotKind>(), reader.ReadOptionalDefinitionId(), reader.ReadSingle(), reader.ReadOptionalSide(),
                new Credits(reader.ReadInt64()), new Credits(reader.ReadInt64()))
            : null;
        var upcoming = new UpcomingLotView[reader.ReadCount()];
        for (int i = 0; i < upcoming.Length; i++)
        {
            upcoming[i] = new UpcomingLotView(reader.ReadEnum<LotKind>(), reader.ReadOptionalDefinitionId(), reader.ReadSingle());
        }

        var patents = new PatentView[reader.ReadCount()];
        for (int i = 0; i < patents.Length; i++)
        {
            PatentView patent = new(reader.ReadDefinitionId(), reader.ReadSide(), reader.ReadOptionalSide(), new Credits(reader.ReadInt64()), null);
            SideId? offeredTo = reader.ReadOptionalSide();
            Credits each = new(reader.ReadInt64());
            patents[i] = offeredTo is SideId to ? patent with { Offer = new LicenceOffer(to, each) } : patent;
        }

        return new AuctionHouseView(current, [.. upcoming], [.. patents]);
    }
}

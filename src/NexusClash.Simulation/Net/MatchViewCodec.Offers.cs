using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Offers and deals on the wire. One byte for each Side stands for them where there are none.</summary>
public static partial class MatchViewCodec
{
    private static void WriteOffers(PacketWriter writer, OffersView? offers)
    {
        writer.Write(offers != null);
        if (offers == null)
        {
            return;
        }

        writer.WriteCount(offers.Open.Count);
        foreach (OfferCardView offer in offers.Open)
        {
            writer.Write(offer.Id);
            writer.Write(offer.From);
            OfferTerms.Walk(new PacketWritingWalker(writer), offer.Terms);
            writer.Write(offer.SecondsLeft);
            writer.Write(offer.Driver);
            writer.Write(offer.Advance);
            writer.Write(offer.Port);
        }

        writer.WriteCount(offers.Deals.Count);
        foreach (DealView deal in offers.Deals)
        {
            writer.Write(deal.Id);
            writer.Write(deal.Other);
            writer.Write(deal.IsDriver);
            writer.Write(deal.Place);
            writer.Write(deal.PlaceAt);
            WriteLoad(writer, deal.Brings);
            WriteLoad(writer, deal.Fetches);
            writer.Write(deal.Times);
            writer.Write(deal.Rounds);
            writer.Write((byte)deal.Risk);
            writer.Write((byte)deal.Stage);
            writer.Write(deal.Brought);
            writer.Write(deal.Waiting);
            writer.Write(deal.Owed);
            writer.Write(deal.SecondsLeft);
            WriteOptionalByte(writer, (byte?)deal.End);
            writer.Write(deal.OnCarts);
            writer.Write(deal.HoldsGoods);
            writer.Write(deal.CanCallOff);
            writer.Write(deal.PromisedBy);
            writer.Write(deal.Rest);
            writer.Write(deal.Port);
        }

        writer.WriteCount(offers.Lodgings.Count);
        foreach (LodgingView lodging in offers.Lodgings)
        {
            writer.Write(lodging.Id);
            writer.Write(lodging.Other);
            writer.Write(lodging.IsHost);
            writer.Write(lodging.Places);
            writer.Write(lodging.Used);
            writer.WriteCount(lodging.Rooms.Count);
            foreach (EntityId room in lodging.Rooms)
            {
                writer.Write(room);
            }

            writer.WriteCount(lodging.Lodgers.Count);
            foreach (LodgerView lodger in lodging.Lodgers)
            {
                writer.Write(lodger.Building);
                WriteInside(writer, lodger.Unit);
            }

            writer.Write(lodging.CanCallOff);
        }

        writer.WriteCount(offers.Partners.Count);
        foreach (PartnerView partner in offers.Partners)
        {
            writer.Write(partner.Side);
            writer.Write(partner.HasMarketPost);
            writer.Write(partner.IsMuted);
            writer.Write(partner.Kept);
            writer.Write(partner.Broken);
            writer.Write(partner.HasRobbed);
            writer.Write(partner.Distrusts);
            writer.Write(partner.HasCrossed);
            writer.Write(partner.WasCrossed);
            writer.Write(partner.Port);
            writer.Write(partner.CommonPort);
        }

        writer.Write(offers.HasMarketPost);
        writer.Write((byte)offers.AdvancePercent);
    }

    private static void WriteGuests(PacketWriter writer, ValueList<SideId> guests)
    {
        writer.Write((byte)guests.Count);
        foreach (SideId guest in guests)
        {
            writer.Write(guest);
        }
    }

    private static ValueList<SideId> ReadGuests(PacketReader reader)
    {
        var guests = new SideId[reader.ReadByte()];
        for (int i = 0; i < guests.Length; i++)
        {
            guests[i] = reader.ReadSide();
        }

        return [.. guests];
    }

    private static OffersView? ReadOffers(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var open = new OfferCardView[reader.ReadCount()];
        for (int i = 0; i < open.Length; i++)
        {
            open[i] = new OfferCardView(reader.ReadEntityId(), reader.ReadOptionalSide(), OfferTerms.Walk(new PacketReadingWalker(reader), null), reader.ReadSingle(), reader.ReadOptionalSide()) { Advance = reader.ReadInt32(), Port = reader.ReadOptionalSide() };
        }

        var deals = new DealView[reader.ReadCount()];
        for (int i = 0; i < deals.Length; i++)
        {
            deals[i] = new DealView(
                reader.ReadEntityId(), reader.ReadSide(), reader.ReadBool(), reader.ReadEntityId(), reader.ReadVector3(),
                ReadLoad(reader) ?? throw new System.IO.InvalidDataException("A deal brings nothing."), ReadLoad(reader), reader.ReadInt32(), reader.ReadInt32(),
                reader.ReadEnum<OfferRisk>(), reader.ReadEnum<DealStage>(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadSingle(),
                reader.ReadBool() ? reader.ReadEnum<DealEnd>() : null)
            {
                OnCarts = reader.ReadInt32(),
                HoldsGoods = reader.ReadBool(),
                CanCallOff = reader.ReadBool(),
                PromisedBy = reader.ReadOptionalSide(),
                Rest = reader.ReadInt32(),
                Port = reader.ReadOptionalSide(),
            };
        }

        var lodgings = new LodgingView[reader.ReadCount()];
        for (int i = 0; i < lodgings.Length; i++)
        {
            (EntityId id, SideId other, bool isHost, int places, int used) = (reader.ReadEntityId(), reader.ReadSide(), reader.ReadBool(), reader.ReadInt32(), reader.ReadInt32());
            var rooms = new EntityId[reader.ReadCount()];
            for (int room = 0; room < rooms.Length; room++)
            {
                rooms[room] = reader.ReadEntityId();
            }

            var lodgers = new LodgerView[reader.ReadCount()];
            for (int lodger = 0; lodger < lodgers.Length; lodger++)
            {
                lodgers[lodger] = new LodgerView(reader.ReadEntityId(), ReadInside(reader));
            }

            lodgings[i] = new LodgingView(id, other, isHost, places, used, [.. rooms]) { Lodgers = [.. lodgers], CanCallOff = reader.ReadBool() };
        }

        var partners = new PartnerView[reader.ReadCount()];
        for (int i = 0; i < partners.Length; i++)
        {
            partners[i] = new PartnerView(reader.ReadSide(), reader.ReadBool(), reader.ReadBool(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool()) { Distrusts = reader.ReadBool(), HasCrossed = reader.ReadBool(), WasCrossed = reader.ReadBool(), Port = reader.ReadOptionalSide(), CommonPort = reader.ReadOptionalSide() };
        }

        return new OffersView([.. open], [.. deals], [.. lodgings], [.. partners]) { HasMarketPost = reader.ReadBool(), AdvancePercent = reader.ReadByte() };
    }
}

using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Stakes, buildings for sale and a Side's Claims on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteLand(PacketWriter writer, LandView? land)
    {
        writer.Write(land != null);
        if (land == null)
        {
            return;
        }

        writer.WriteCount(land.Stakes.Count);
        foreach (StakeView stake in land.Stakes)
        {
            writer.Write(stake.Id);
            writer.Write((byte)stake.Side);
            writer.WriteOptional(stake.Building);
            writer.Write(stake.Position);
            writer.Write(stake.Footprint);
            writer.Write(stake.SecondsLeft);
        }

        writer.WriteCount(land.ForSale.Count);
        foreach (OfferView offer in land.ForSale)
        {
            writer.Write(offer.Building);
            writer.Write((byte)offer.Side);
            writer.Write(offer.Definition);
            writer.Write(offer.Position);
            writer.Write(offer.Price);
            writer.Write(offer.IsBigger);
        }
    }

    private static LandView? ReadLand(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        var stakes = new StakeView[reader.ReadCount()];
        for (int i = 0; i < stakes.Length; i++)
        {
            stakes[i] = new StakeView(
                reader.ReadEntityId(),
                reader.ReadSide(),
                reader.ReadOptionalDefinitionId(),
                reader.ReadVector3(),
                reader.ReadVector2(),
                reader.ReadSingle());
        }

        var offers = new OfferView[reader.ReadCount()];
        for (int i = 0; i < offers.Length; i++)
        {
            offers[i] = new OfferView(reader.ReadEntityId(), reader.ReadSide(), reader.ReadDefinitionId(), reader.ReadVector3(), reader.ReadInt32(), reader.ReadBool());
        }

        return new LandView([.. stakes], [.. offers]);
    }

    private static void WriteSideLand(PacketWriter writer, SideLandView? land)
    {
        writer.Write(land != null);
        if (land != null)
        {
            writer.Write(land.Claims);
            writer.Write(land.ClaimsInUse);
            writer.Write(land.Charters);
            writer.Write(land.StockpileRoom);
        }
    }

    private static SideLandView? ReadSideLand(PacketReader reader) =>
        reader.ReadBool() ? new SideLandView(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()) : null;
}

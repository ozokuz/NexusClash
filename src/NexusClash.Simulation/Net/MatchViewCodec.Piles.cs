using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>The wire form of the Piles in a view.</summary>
public static partial class MatchViewCodec
{
    private static void WritePiles(PacketWriter writer, ValueList<GroundPileView> piles)
    {
        writer.WriteCount(piles.Count);
        foreach (GroundPileView pile in piles)
        {
            writer.Write(pile.Id);
            writer.Write(pile.Good);
            writer.Write(pile.Position);
            writer.Write(pile.Amount);
            writer.Write(pile.SecondsLeft);
        }
    }

    private static ValueList<GroundPileView> ReadPiles(PacketReader reader)
    {
        var piles = new GroundPileView[reader.ReadCount()];
        for (int i = 0; i < piles.Length; i++)
        {
            piles[i] = new GroundPileView(reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadVector3(), reader.ReadInt32(), reader.ReadSingle());
        }

        return [.. piles];
    }
}

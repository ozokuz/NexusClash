using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Tiers on the wire. One byte stands for a Side in a mode without them.</summary>
public static partial class MatchViewCodec
{
    private static void WriteTiers(PacketWriter writer, SideTierView? tier)
    {
        WriteTier(writer, tier);
        if (tier != null)
        {
            WriteTier(writer, tier.Colony);
        }
    }

    private static SideTierView? ReadTiers(PacketReader reader) => ReadTier(reader) is SideTierView tier ? tier with { Colony = ReadTier(reader) } : null;

    private static void WriteTier(PacketWriter writer, SideTierView? tier)
    {
        writer.Write(tier != null);
        if (tier == null)
        {
            return;
        }

        writer.Write((byte)tier.Tier);
        writer.Write(tier.ClosedAt.HasValue);
        if (tier.ClosedAt is System.Numerics.Vector3 place)
        {
            writer.Write(tier.ClosedSeconds);
            writer.Write(place);
        }

        writer.WriteCount(tier.Learned.Count);
        foreach (DefinitionId idea in tier.Learned)
        {
            writer.Write(idea);
        }

        writer.Write(tier.Upgrade != null);
        if (tier.Upgrade is not TierUpgradeView upgrade)
        {
            return;
        }

        writer.Write(upgrade.Hq);
        writer.Write(upgrade.IsRunning);
        writer.WriteCount(upgrade.Choices.Count);
        foreach (int choice in upgrade.Choices)
        {
            writer.Write((byte)choice);
        }

        writer.WriteCount(upgrade.Needs.Count);
        foreach (TierNeedView need in upgrade.Needs)
        {
            writer.Write((byte)need.Kind);
            writer.Write(need.Amount);
            WriteOptional(writer, need.Provided);
            writer.Write(need.IsMet);
        }

        writer.WriteOptional(tier.OpenHere);
    }

    private static SideTierView? ReadTier(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        SideTierView tier = new(reader.ReadByte());
        if (reader.ReadBool())
        {
            tier = tier with { ClosedSeconds = reader.ReadSingle(), ClosedAt = reader.ReadVector3() };
        }

        var learned = new DefinitionId[reader.ReadCount()];
        for (int i = 0; i < learned.Length; i++)
        {
            learned[i] = reader.ReadDefinitionId();
        }

        tier = tier with { Learned = [.. learned] };
        if (!reader.ReadBool())
        {
            return tier;
        }

        Matches.EntityId hq = reader.ReadEntityId();
        bool isRunning = reader.ReadBool();
        int[] choices = new int[reader.ReadCount()];
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i] = reader.ReadByte();
        }

        var needs = new TierNeedView[reader.ReadCount()];
        for (int i = 0; i < needs.Length; i++)
        {
            needs[i] = new TierNeedView(reader.ReadEnum<TierNeedKind>(), reader.ReadInt32(), ReadOptionalInt(reader), reader.ReadBool());
        }

        return tier with { Upgrade = new TierUpgradeView(hq, isRunning, [.. choices], [.. needs]), OpenHere = reader.ReadOptionalDefinitionId() };
    }
}

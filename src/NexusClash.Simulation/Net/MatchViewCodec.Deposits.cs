using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>
/// The Deposits of a view, as what makes them out of those the reader has already: a view knows thousands, of which few change. They are worked
/// out from the two lists of the viewer alone, so they tell nothing that the view itself doesn't, also not by their number or size.
/// </summary>
public static partial class MatchViewCodec
{
    /// <summary>Sent as a compact number, so only what is rare is worth a second byte.</summary>
    [System.Flags]
    private enum DepositChange
    {
        None = 0,
        IsVisible = 1,
        Yield = 2,
        Youth = 4,

        /// <summary>All of it follows, for one the reader doesn't have.</summary>
        Whole = 8,
        Gone = 16,

        /// <summary>It never held anything and stands, as last seen (<see cref="DepositView.StandsEmpty"/>).</summary>
        StandsEmpty = 32,

        /// <summary>With <see cref="Whole"/>: it is a piece of a fill, which is named.</summary>
        Fill = 64,

        /// <summary>With <see cref="Whole"/>: Stations send nobody to it (<see cref="DepositView.IsForStations"/>).</summary>
        NotForStations = 128,

        /// <summary>The viewer sees it burn (<see cref="DepositView.IsBurning"/>).</summary>
        Burning = 256,

        /// <summary>How much of it is cleared changed (<see cref="DepositView.ClearedPercent"/>).</summary>
        Cleared = 512,

        /// <summary>With <see cref="Whole"/>: nobody can clear it (<see cref="DepositView.IsFixed"/>).</summary>
        Fixed = 1024,
        All = (Fixed * 2) - 1,
    }

    /// <summary>Writes what turns <paramref name="before"/> into <paramref name="after"/>, both in entity-id order.</summary>
    private static void WriteDeposits(PacketWriter writer, ValueList<DepositView> before, ValueList<DepositView> after)
    {
        List<(DepositChange What, DepositView Deposit)> changes = [];
        int old = 0;
        foreach (DepositView deposit in after)
        {
            for (; old < before.Count && before[old].Id.Value < deposit.Id.Value; old++)
            {
                changes.Add((DepositChange.Gone, before[old]));
            }

            DepositView? known = old < before.Count && before[old].Id == deposit.Id ? before[old++] : null;
            if (known != deposit)
            {
                changes.Add((ChangeOf(known, deposit), deposit));
            }
        }

        for (; old < before.Count; old++)
        {
            changes.Add((DepositChange.Gone, before[old]));
        }

        writer.WriteCount(changes.Count);
        int last = 0;
        foreach ((DepositChange what, DepositView deposit) in changes)
        {
            writer.WriteCompact(deposit.Id.Value - last);
            last = deposit.Id.Value;
            writer.WriteCompact((int)what);
            if (what.HasFlag(DepositChange.Whole))
            {
                writer.Write(deposit.Good);
                writer.Write(deposit.Position);
                writer.WriteCompact(deposit.MaxYield);
                writer.Write((byte)deposit.Kind);
                writer.Write(deposit.Footprint);
            }

            if (what.HasFlag(DepositChange.Fill))
            {
                writer.Write(deposit.Fill!.Value);
            }

            if (what.HasFlag(DepositChange.Yield))
            {
                writer.WriteCompact(deposit.Yield);
            }

            if (what.HasFlag(DepositChange.Youth))
            {
                writer.Write((byte)deposit.Youth);
            }

            if (what.HasFlag(DepositChange.Cleared))
            {
                writer.Write((byte)deposit.ClearedPercent);
            }
        }
    }

    private static DepositChange ChangeOf(DepositView? known, DepositView deposit)
    {
        DepositChange what = (deposit.IsVisible ? DepositChange.IsVisible : DepositChange.None) | (deposit.StandsEmpty ? DepositChange.StandsEmpty : DepositChange.None)
            | (deposit.IsBurning ? DepositChange.Burning : DepositChange.None) | ((known?.ClearedPercent ?? 0) != deposit.ClearedPercent ? DepositChange.Cleared : DepositChange.None);
        if (known == null || known with { IsVisible = deposit.IsVisible, Yield = deposit.Yield, Youth = deposit.Youth, StandsEmpty = deposit.StandsEmpty, IsBurning = deposit.IsBurning, ClearedPercent = deposit.ClearedPercent } != deposit)
        {
            return what | (deposit.Fill != null ? DepositChange.Fill : DepositChange.None) | (deposit.IsForStations ? DepositChange.None : DepositChange.NotForStations) | (deposit.IsFixed ? DepositChange.Fixed : DepositChange.None) | DepositChange.Whole | DepositChange.Yield | DepositChange.Youth;
        }

        what |= known.Yield != deposit.Yield ? DepositChange.Yield : DepositChange.None;
        return what | (known.Youth != deposit.Youth ? DepositChange.Youth : DepositChange.None);
    }

    /// <summary>Reads the Deposits that come out of <paramref name="before"/>: the same list while nothing changed.</summary>
    private static ValueList<DepositView> ReadDeposits(PacketReader reader, ValueList<DepositView> before)
    {
        int count = reader.ReadCount();
        if (count == 0)
        {
            return before;
        }

        List<DepositView> after = new(before.Count + count);
        int old = 0;
        long last = 0;
        for (int i = 0; i < count; i++)
        {
            long step = reader.ReadCompact();
            long next = unchecked(last + step);
            if (step <= 0 || next is <= 0 or > int.MaxValue)
            {
                throw new InvalidDataException("The changed Deposits are not in order.");
            }

            last = next;
            EntityId id = new((int)next);
            for (; old < before.Count && before[old].Id.Value < id.Value; old++)
            {
                after.Add(before[old]);
            }

            DepositView? known = old < before.Count && before[old].Id == id ? before[old++] : null;
            DepositChange what = ReadChange(reader);
            if (what.HasFlag(DepositChange.Whole))
            {
                DefinitionId good = reader.ReadDefinitionId();
                Vector3 position = reader.ReadVector3();
                known = new DepositView(id, good, position, ReadYield(reader), 0, false, reader.ReadEnum<DepositKind>())
                {
                    Footprint = reader.ReadVector2(),
                    Fill = what.HasFlag(DepositChange.Fill) ? reader.ReadDefinitionId() : null,
                    IsForStations = !what.HasFlag(DepositChange.NotForStations),
                    IsFixed = what.HasFlag(DepositChange.Fixed),
                };
            }

            if (known == null)
            {
                throw new InvalidDataException($"Deposit {id} changed, which nobody told of before.");
            }

            if (what.HasFlag(DepositChange.Gone))
            {
                continue;
            }

            after.Add(known with
            {
                IsVisible = what.HasFlag(DepositChange.IsVisible),
                StandsEmpty = what.HasFlag(DepositChange.StandsEmpty),
                IsBurning = what.HasFlag(DepositChange.Burning),
                Yield = what.HasFlag(DepositChange.Yield) ? ReadYield(reader) : known.Yield,
                Youth = what.HasFlag(DepositChange.Youth) ? reader.ReadEnum<DepositYouth>() : known.Youth,
                ClearedPercent = what.HasFlag(DepositChange.Cleared) ? ReadPercent(reader) : known.ClearedPercent,
            });
        }

        for (; old < before.Count; old++)
        {
            after.Add(before[old]);
        }

        return [.. after];
    }

    private static DepositChange ReadChange(PacketReader reader) =>
        reader.ReadCompact() is >= 0 and <= (long)DepositChange.All and long what ? (DepositChange)what : throw new InvalidDataException("That is no change of a Deposit.");

    private static int ReadPercent(PacketReader reader) => reader.ReadByte() is <= 100 and byte percent ? percent : throw new InvalidDataException("That is no share of the work.");

    private static int ReadYield(PacketReader reader) =>
        reader.ReadCompact() is >= int.MinValue and <= int.MaxValue and long yield ? (int)yield : throw new InvalidDataException("That is no Yield.");
}

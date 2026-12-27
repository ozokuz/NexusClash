using System;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Map events on the wire. What a contest looks like is in <see cref="ContestViewCodec"/>.</summary>
public static partial class MatchViewCodec
{
    private static void WriteMapEvents(PacketWriter writer, MapEventsView? events)
    {
        writer.Write(events != null);
        if (events == null)
        {
            return;
        }

        WriteAll(writer, events.Deck, writer.Write);
        WriteAll(writer, events.Grounds, ground =>
        {
            writer.Write(ground.Position);
            writer.Write(ground.CellsX);
            writer.Write(ground.CellsZ);
        });
        WriteAll(writer, events.Played, writer.Write);
        WriteMapEvent(writer, events.Current);
        WriteMapEvent(writer, events.LeftOpen);
        writer.Write(events.Ramp != null);
        if (events.Ramp is ClosedRampView ramp)
        {
            writer.Write(ramp.Ground);
            writer.Write(ramp.IsOpen);
            writer.Write(ramp.Toll.Hundredths);
            WriteAll(writer, ramp.Shares, share =>
            {
                writer.Write(share.Side);
                writer.Write(share.PerMille);
            });
        }

        WriteStory(writer, events.Story);
        writer.Write(events.Last != null);
        if (events.Last is MapEventEnd last)
        {
            writer.Write(last.Event);
            writer.Write(last.ClosedAt);
            WriteAll(writer, last.Sides, share =>
            {
                writer.Write(share.Side);
                writer.Write(share.Score);
                writer.Write(share.Rank);
                writer.Write(share.Paid.Hundredths);
                writer.Write(share.Goods);
                writer.Write(share.Claims);
                writer.Write(share.Renown);
            });
            writer.Write(last.Contest != null);
            if (last.Contest is ContestView ended)
            {
                ContestViewCodec.Write(writer, ended);
            }
        }

        writer.Write(events.SpareClaims);
        writer.Write(events.SpareClaimPrice.Hundredths);
        writer.Write(events.EventSeed != null);
        if (events.EventSeed is int seed)
        {
            writer.Write(seed);
        }

        writer.Write(events.Open != null);
        if (events.Open is OpenCountryView open)
        {
            WriteAll(writer, open.Rings, ring =>
            {
                writer.Write(ring.Center);
                writer.Write(ring.Radius);
                writer.Write(ring.IsArena);
                writer.Write(ring.SecondsLeft);
            });
            WriteAll(writer, open.Renown, writer.Write);
            WriteAll(writer, open.Carts, carts =>
            {
                writer.Write(carts.Side);
                writer.Write(carts.Event);
                writer.Write(carts.Good);
                writer.Write(carts.Count);
            });
            WriteAll(writer, open.WinsIn, writer.Write);
            writer.Write(open.NobodyComesFor);
        }
    }

    private static MapEventsView? ReadMapEvents(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        ValueList<DefinitionId> deck = ReadAll(reader, reader.ReadDefinitionId);
        ValueList<EventGroundView> grounds = ReadAll(reader, () => new EventGroundView(reader.ReadVector3(), reader.ReadInt32(), reader.ReadInt32()));
        ValueList<DefinitionId> played = ReadAll(reader, reader.ReadDefinitionId);
        MapEventView? current = ReadMapEvent(reader);
        MapEventView? leftOpen = ReadMapEvent(reader);
        ClosedRampView? ramp = reader.ReadBool()
            ? new ClosedRampView(reader.ReadInt32(), reader.ReadBool(), new Credits(reader.ReadInt64()), ReadAll(reader, () => new WorkShare(reader.ReadSide(), reader.ReadInt32())))
            : null;
        StoryView? story = ReadStory(reader);
        MapEventEnd? last = reader.ReadBool()
            ? new MapEventEnd(
                reader.ReadDefinitionId(),
                reader.ReadInt64(),
                ReadAll(reader, () => new MapEventShare(reader.ReadSide(), reader.ReadInt32(), reader.ReadInt32(), new Credits(reader.ReadInt64()), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32())),
                reader.ReadBool() ? ContestViewCodec.Read(reader) : null)
            : null;
        return new MapEventsView(deck, grounds, played, current, last)
        {
            LeftOpen = leftOpen,
            Ramp = ramp,
            Story = story,
            SpareClaims = reader.ReadInt32(),
            SpareClaimPrice = new Credits(reader.ReadInt64()),
            EventSeed = reader.ReadBool() ? reader.ReadInt32() : null,
            Open = !reader.ReadBool() ? null : new OpenCountryView(
                ReadAll(reader, () => new RingView(reader.ReadVector3(), reader.ReadSingle(), reader.ReadBool(), reader.ReadSingle())),
                ReadAll(reader, reader.ReadInt32),
                ReadAll(reader, () => new EventCartsView(reader.ReadSide(), reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadInt32())))
            {
                WinsIn = ReadAll(reader, reader.ReadInt32),
                NobodyComesFor = reader.ReadSingle(),
            },
        };
    }

    private static void WriteStory(PacketWriter writer, StoryView? story)
    {
        writer.Write(story != null);
        if (story == null)
        {
            return;
        }

        writer.Write(story.Id);
        writer.Write(story.Step);
        WriteAll(writer, story.Steps, writer.Write);
        WriteAll(writer, story.Notes, note =>
        {
            writer.Write(note.Event);
            writer.Write((int)note.Deed);
            writer.Write(note.By ?? SideId.Neutral);
        });
        writer.Write(story.Owner ?? SideId.Neutral);
        writer.Write(story.Unit);
        writer.Write(story.Hungry);
        WriteAll(writer, story.Sides, side =>
        {
            writer.Write(side.Titles);
            writer.Write(side.TaxPaid);
            writer.Write(side.TaxGot);
            writer.Write(side.Hired);
            writer.Write(side.Rent);
        });
        WriteAll(writer, story.Plots, plot =>
        {
            writer.Write(plot.Land);
            writer.Write(plot.Center);
            writer.Write(plot.Holder ?? SideId.Neutral);
            writer.Write(plot.Cells);
        });
        writer.Write(story.HasCrowns);
        writer.WriteOptional(story.Foreseen);
    }

    private static StoryView? ReadStory(PacketReader reader) => !reader.ReadBool() ? null : new StoryView(
        reader.ReadDefinitionId(),
        reader.ReadInt32(),
        ReadAll(reader, reader.ReadDefinitionId),
        ReadAll(reader, () => new StoryNote(reader.ReadDefinitionId(), (StoryDeed)reader.ReadInt32(), SideOrNobody(reader.ReadOwner()))),
        SideOrNobody(reader.ReadOwner()),
        reader.ReadEntityId(),
        reader.ReadInt32())
    {
        Sides = ReadAll(reader, () => new StorySideView(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32())),
        Plots = ReadAll(reader, () => new StoryPlotView(reader.ReadSide(), reader.ReadVector3(), SideOrNobody(reader.ReadOwner()), reader.ReadInt32())),
        HasCrowns = reader.ReadBool(),
        Foreseen = reader.ReadOptionalDefinitionId(),
    };

    private static SideId? SideOrNobody(SideId side) => side == SideId.Neutral ? null : side;

    private static void WriteMapEvent(PacketWriter writer, MapEventView? mapEvent)
    {
        writer.Write(mapEvent != null);
        if (mapEvent == null)
        {
            return;
        }

        writer.Write(mapEvent.Id);
        writer.Write(mapEvent.Event);
        WriteAll(writer, mapEvent.Grounds, writer.Write);
        writer.Write(mapEvent.SecondsLeft);
        writer.Write(mapEvent.Contest != null);
        if (mapEvent.Contest is ContestView contest)
        {
            ContestViewCodec.Write(writer, contest);
        }
    }

    private static MapEventView? ReadMapEvent(PacketReader reader) => reader.ReadBool()
        ? new MapEventView(reader.ReadEntityId(), reader.ReadDefinitionId(), ReadAll(reader, reader.ReadInt32), reader.ReadSingle(), reader.ReadBool() ? ContestViewCodec.Read(reader) : null)
        : null;

    private static void WriteAll<T>(PacketWriter writer, ValueList<T> all, Action<T> write)
    {
        writer.WriteCount(all.Count);
        foreach (T each in all)
        {
            write(each);
        }
    }

    private static ValueList<T> ReadAll<T>(PacketReader reader, Func<T> read)
    {
        var all = new T[reader.ReadCount()];
        for (int i = 0; i < all.Length; i++)
        {
            all[i] = read();
        }

        return [.. all];
    }
}

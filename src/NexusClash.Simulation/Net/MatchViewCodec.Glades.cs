using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Glades on the wire.</summary>
public static partial class MatchViewCodec
{
    private static void WriteGlades(PacketWriter writer, GladesView? glades)
    {
        writer.Write(glades != null);
        if (glades == null)
        {
            return;
        }

        WriteAll(writer, glades.All, glade => WriteGlade(writer, glade));
        WriteAll(writer, glades.Guests, guest =>
        {
            writer.Write(guest.Side);
            writer.Write(guest.Guest);
        });
        WriteAll(writer, glades.Grudges, writer.Write);
        writer.Write(glades.Way != null);
        if (glades.Way is GladeWayView learned)
        {
            writer.Write(learned.Technology);
            writer.Write(learned.TimePercent);
            writer.Write(learned.Choices);
            writer.Write(learned.RewardPercent);
            writer.Write(learned.IsFree);
            writer.Write(learned.Wakes);
        }

        writer.Write(glades.HearsAll);
        WriteAll(writer, glades.Guardians, guardian =>
        {
            writer.Write(guardian.Unit);
            writer.Write(guardian.Definition);
            writer.Write(guardian.Side);
            writer.Write(guardian.Post);
            WriteAmounts(writer, guardian.Meal is GoodAmount meal ? [meal] : []);
            writer.Write(guardian.Power);
            writer.Write(guardian.SecondsLeft ?? -1f);
        });
        WriteAll(writer, glades.Burdens, burden =>
        {
            writer.Write(burden.Id);
            writer.Write(burden.Kind);
            writer.Write(burden.Glade);
            writer.Write(burden.Side);
            writer.Write(burden.Carrier);
            writer.Write(burden.Position);
            writer.Write(burden.At);
            writer.Write(burden.HatchSeconds ?? -1f);
            writer.Write(burden.IsAtWork);
            writer.Write(burden.IsForSale);
            writer.Write(burden.RestSeconds);
            writer.Write(burden.IsBeingStolen);
            writer.Write(burden.IsWrapped);
            writer.Write(burden.IsFetched);
        });
        WriteAll(writer, glades.Cases, found =>
        {
            writer.Write(found.By);
            writer.Write(found.Amount);
        });
        writer.Write(glades.ChairSeconds ?? -1f);
        writer.Write(glades.TruceSeconds);
        WriteAll(writer, glades.StoppedTimes, stopped =>
        {
            writer.Write(stopped.Position);
            writer.Write(stopped.Radius);
            writer.Write(stopped.SecondsLeft);
        });
        WriteAll(writer, glades.Stars, star =>
        {
            writer.Write(star.Position);
            writer.Write((byte)star.Kind);
        });
        WriteAll(writer, glades.LitWays, way =>
        {
            writer.Write(way.From);
            writer.Write(way.To);
        });
        WriteAll(writer, glades.Giants, giant =>
        {
            writer.Write(giant.Position);
            writer.Write(giant.End);
            writer.Write(giant.Seconds ?? -1f);
        });
    }

    private static GladesView? ReadGlades(PacketReader reader) => reader.ReadBool()
        ? new GladesView(ReadAll(reader, () => ReadGlade(reader)), ReadAll(reader, () => new GladeGuestView(reader.ReadSide(), reader.ReadDefinitionId())), ReadAll(reader, reader.ReadDefinitionId))
        {
            Way = reader.ReadBool() ? new GladeWayView(reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool(), reader.ReadBool()) : null,
            HearsAll = reader.ReadBool(),
            Guardians = ReadAll(reader, () => new GuardianView(
                reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadSide(), reader.ReadEntityId(), ReadAmounts(reader) is { Count: > 0 } meal ? meal[0] : null, reader.ReadInt32(), Known(reader.ReadSingle()))),
            Burdens = ReadAll(reader, () => new GladeBurdenView(
                reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadEntityId(), reader.ReadSide(), reader.ReadEntityId(), reader.ReadVector3(), reader.ReadEntityId(), Known(reader.ReadSingle()))
            {
                IsAtWork = reader.ReadBool(),
                IsForSale = reader.ReadBool(),
                RestSeconds = reader.ReadSingle(),
                IsBeingStolen = reader.ReadBool(),
                IsWrapped = reader.ReadBool(),
                IsFetched = reader.ReadBool(),
            }),
            Cases = ReadAll(reader, () => new CourtCaseView(reader.ReadSide(), reader.ReadInt32())),
            ChairSeconds = Known(reader.ReadSingle()),
            TruceSeconds = reader.ReadSingle(),
            StoppedTimes = ReadAll(reader, () => new StoppedTimeView(reader.ReadVector3(), reader.ReadSingle(), reader.ReadSingle())),
            Stars = ReadAll(reader, () => new StarView(reader.ReadVector3(), reader.ReadEnum<StarKind>())),
            LitWays = ReadAll(reader, () => new LitWayView(reader.ReadVector3(), reader.ReadVector3())),
            Giants = ReadAll(reader, () => new GiantView(reader.ReadVector3(), reader.ReadVector3(), Known(reader.ReadSingle()))),
        }
        : null;

    private static void WriteGlade(PacketWriter writer, GladeView glade)
    {
        writer.Write(glade.Id);
        writer.Write(glade.Position);
        writer.Write(glade.Cells);
        writer.Write(glade.Ring);
        writer.Write(glade.Cover);
        writer.Write((byte)(glade.Danger ?? 0));
        writer.WriteOptional(glade.Sign);
        writer.WriteOptional(glade.Hint);
        writer.Write(glade.HasFallenStone);
        writer.Write(glade.Content != null);
        if (glade.Content is GladeContentView content)
        {
            writer.Write(content.Id);
            WriteAll(writer, content.Choices, choice =>
            {
                writer.Write(choice.Id);
                WriteAmounts(writer, choice.Price);
                writer.Write(choice.Seconds);
                writer.Write((int)choice.Blocked);
                writer.Write((int)choice.BlockedByWay);
                writer.WriteOptional(choice.Lesson);
                WriteAll(writer, choice.Payments, payment =>
                {
                    writer.Write(payment.Side);
                    writer.Write(payment.Paid.Good);
                    writer.Write(payment.Paid.Amount);
                });
            });
            WriteAll(writer, content.Answers, answer =>
            {
                writer.Write(answer.Choice);
                writer.Write(answer.Side);
                writer.Write(answer.Partner);
                writer.Write(answer.IsByWay);
            });
            foreach (DefinitionId? part in new[] { content.Parts.Twist, content.Parts.Tenant, content.Parts.Ground, content.Parts.Prize, content.Parts.Begun, content.Parts.Hint })
            {
                writer.WriteOptional(part);
            }

            writer.Write(content.Twin);
            writer.Write(content.CloseSeconds ?? -1f);
            writer.Write(content.PointsTo);
            writer.Write(content.SecondsLeft ?? -1f);
            writer.Write(content.HasClockRun);
            writer.Write(content.HasCentre);
            writer.Write(content.KeepsPerMille);
            writer.Write(content.IsOver);
            writer.Write(content.Unrest ?? -1);
            writer.Write(content.IsAsleep);
        }

        WriteAll(writer, glade.Gone, writer.Write);
        writer.Write(glade.IsOpen);
        writer.Write((byte)glade.Gate);
        WriteAll(writer, glade.Lanes, lane =>
        {
            writer.Write(lane.Side);
            writer.Write(lane.Opening);
            WriteAll(writer, lane.Cells, writer.Write);
            writer.Write(lane.Done);
            writer.Write(lane.IsPaid);
        });
        WriteAll(writer, glade.Camps, camp =>
        {
            writer.Write(camp.Building);
            writer.Write(camp.Side);
            writer.WriteOptional(camp.Choice);
            writer.Write(camp.FilledPerMille);
            writer.Write(camp.Crew);
            WriteAmounts(writer, camp.Needs);
            writer.Write(camp.Partner);
            writer.Write(camp.IsByWay);
            writer.Write(camp.IsPuzzling);
        });
        writer.Write(glade.ShutSeconds);
        WriteAll(writer, glade.Forces, force =>
        {
            writer.Write(force.Side);
            writer.Write(force.Choice);
            writer.Write(force.FilledPerMille);
            writer.Write(force.Fighters);
        });
        writer.Write(glade.Call != null);
        if (glade.Call is GladeCallView call)
        {
            writer.Write(call.SecondsToCall);
            writer.Write(call.SecondsLeft);
            writer.Write(call.OpenedPerMille);
            writer.Write(call.Way != null);
            if (call.Way is SurveyWayView way)
            {
                writer.Write(way.Side);
                writer.Write(way.PerMille);
                writer.Write(way.Toll);
            }

            WriteAll(writer, call.Parties, party =>
            {
                writer.Write(party.Side);
                writer.Write(party.Unit);
                writer.Write(party.Good);
                writer.Write(party.Load);
                writer.Write(party.HasArrived);
                writer.Write(party.TurnSeconds ?? -1f);
            });
        }
    }

    private static GladeView ReadGlade(PacketReader reader)
    {
        (EntityId id, System.Numerics.Vector3 position, int cells, int ring, DefinitionId cover) = (reader.ReadEntityId(), reader.ReadVector3(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadDefinitionId());
        GladeDanger? danger = reader.ReadByte() is > 0 and byte stones ? (GladeDanger)stones : null;
        (DefinitionId? sign, DefinitionId? hint, bool hasFallenStone) = (reader.ReadOptionalDefinitionId(), reader.ReadOptionalDefinitionId(), reader.ReadBool());
        GladeView glade = new(
            id,
            position,
            cells,
            ring,
            cover,
            danger,
            sign,
            reader.ReadBool() ? ReadGladeContent(reader) : null,
            ReadAll(reader, reader.ReadInt32),
            reader.ReadBool());
        return glade with
        {
            Hint = hint,
            HasFallenStone = hasFallenStone,
            Gate = reader.ReadEnum<GladeGate>(),
            Lanes = ReadAll(reader, () => new GladeLaneView(reader.ReadSide(), reader.ReadDefinitionId(), ReadAll(reader, reader.ReadInt32), reader.ReadInt32(), reader.ReadBool())),
            Camps = ReadAll(reader, () => new GladeCampView(
                reader.ReadEntityId(), reader.ReadSide(), reader.ReadOptionalDefinitionId(), reader.ReadInt32(), reader.ReadInt32(), ReadAmounts(reader), reader.ReadOptionalSide())
            { IsByWay = reader.ReadBool(), IsPuzzling = reader.ReadBool() }),
            ShutSeconds = reader.ReadSingle(),
            Forces = ReadAll(reader, () => new GladeForceView(reader.ReadSide(), reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadInt32())),
            Call = reader.ReadBool()
                ? new GladeCallView(reader.ReadSingle(), reader.ReadSingle(), reader.ReadInt32(), reader.ReadBool() ? new SurveyWayView(reader.ReadSide(), reader.ReadInt32(), reader.ReadInt32()) : null, ReadAll(reader, () => new SurveyPartyView(
                    reader.ReadSide(), reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadBool(), Known(reader.ReadSingle()))))
                : null,
        };
    }

    private static GladeContentView ReadGladeContent(PacketReader reader)
    {
        DefinitionId id = reader.ReadDefinitionId();
        ValueList<GladeChoiceView> choices = ReadAll(reader, () => ReadGladeChoice(reader));
        ValueList<GladeAnswer> answers = ReadAll(reader, () => new GladeAnswer(reader.ReadDefinitionId(), reader.ReadSide(), reader.ReadOptionalSide(), reader.ReadBool()));
        GladeParts parts = new()
        {
            Twist = reader.ReadOptionalDefinitionId(),
            Tenant = reader.ReadOptionalDefinitionId(),
            Ground = reader.ReadOptionalDefinitionId(),
            Prize = reader.ReadOptionalDefinitionId(),
            Begun = reader.ReadOptionalDefinitionId(),
            Hint = reader.ReadOptionalDefinitionId(),
        };
        EntityId twin = reader.ReadEntityId();
        float? closeSeconds = Known(reader.ReadSingle());
        EntityId pointsTo = reader.ReadEntityId();
        return new GladeContentView(id, choices, answers, Known(reader.ReadSingle()), reader.ReadBool(), reader.ReadBool(), reader.ReadInt32(), reader.ReadBool()) { Parts = parts, Twin = twin, CloseSeconds = closeSeconds, PointsTo = pointsTo, Unrest = KnownCount(reader.ReadInt32()), IsAsleep = reader.ReadBool() };
    }

    private static GladeChoiceView ReadGladeChoice(PacketReader reader)
    {
        DefinitionId id = reader.ReadDefinitionId();
        (ValueList<GoodAmount> price, int seconds) = (ReadAmounts(reader), reader.ReadInt32());
        return new GladeChoiceView(id, price, (OrderRejection)reader.ReadInt32())
        {
            Seconds = seconds,
            BlockedByWay = (OrderRejection)reader.ReadInt32(),
            Lesson = reader.ReadOptionalDefinitionId(),
            Payments = ReadAll(reader, () => new GladePayment(id, reader.ReadSide(), new GoodAmount(reader.ReadDefinitionId(), reader.ReadInt32()))),
        };
    }

    private static int? KnownCount(int count) => count < 0 ? null : count;

    private static float? Known(float seconds) => seconds < 0f ? null : seconds;

    private static void WriteAmounts(PacketWriter writer, ValueList<GoodAmount> amounts) => WriteAll(writer, amounts, amount =>
    {
        writer.Write(amount.Good);
        writer.Write(amount.Amount);
    });

    private static ValueList<GoodAmount> ReadAmounts(PacketReader reader) => ReadAll(reader, () => new GoodAmount(reader.ReadDefinitionId(), reader.ReadInt32()));
}

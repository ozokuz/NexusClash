using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Net;

/// <summary>The second half of a <see cref="KnowHowView"/>, sent only where a building has any of it.</summary>
public static partial class MatchViewCodec
{
    private const ushort HasRations = 1;
    private const ushort HasCellar = 2;
    private const ushort HatchShut = 4;
    private const ushort IsACatcher = 8;
    private const ushort Listens = 16;
    private const ushort HasPromise = 32;
    private const ushort IsAlarmed = 64;
    private const ushort HasLevy = 128;
    private const ushort HasPosts = 256;
    private const ushort IsAnEngine = 512;
    private const ushort IsARoof = 1024;
    private const ushort HasWholeGlass = 2048;
    private const ushort RoofHasPower = 4096;
    private const ushort HasCrop = 8192;
    private const ushort IsColony = 16384;

    private static ushort SettlementFlagsOf(KnowHowView view) => (ushort)((view.Rations != null ? HasRations : 0) | (view.CellarPlaces > 0 ? HasCellar : 0) | (view.IsHatchShut ? HatchShut : 0)
        | (view.CaughtPercent != null ? IsACatcher : 0) | (view.Sounding != null ? Listens : 0) | (view.Promised != null ? HasPromise : 0) | (view.IsAlarmed ? IsAlarmed : 0)
        | (view.LevySeconds != null ? HasLevy : 0) | (view.Posted > 0 ? HasPosts : 0) | (view.Engine != null ? IsAnEngine : 0)
        | (view.Roof != null ? IsARoof : 0) | (view.Roof is { IsWhole: true } ? HasWholeGlass : 0) | (view.Roof is { HasPower: true } ? RoofHasPower : 0) | (view.Crop != null ? HasCrop : 0) | (view.IsColony ? IsColony : 0));

    private static void WriteSettlement(PacketWriter writer, KnowHowView view)
    {
        writer.Write(SettlementFlagsOf(view));
        if (view.Rations is int rations)
        {
            writer.Write((byte)rations);
        }

        if (view.CellarPlaces > 0)
        {
            writer.Write((byte)view.CellarPlaces);
            writer.Write((ushort)view.DiggingSeconds);
        }

        if (view.CaughtPercent is int full)
        {
            writer.Write((byte)full);
            writer.Write((ushort)view.Caught);
        }

        if (view.Promised is DefinitionId promised)
        {
            writer.Write(promised);
        }

        if (view.LevySeconds is int levy)
        {
            writer.Write((ushort)levy);
        }

        if (view.Posted > 0)
        {
            writer.Write((byte)view.Posted);
        }

        if (view.Engine is EngineView engine)
        {
            writer.Write(engine.HasPower);
            writer.Write((byte)(engine.Pulled is WeatherLever pulled ? (int)pulled + 1 : 0));
        }

        if (view.Crop is CropView crop)
        {
            writer.Write((byte)crop.Stage);
            writer.Write((byte)crop.Percent);
            writer.Write((ushort)crop.SecondsLeft);
        }

        if (view.Sounding is SoundingView sounding)
        {
            writer.Write((byte)sounding.Strikes);
            writer.Write((byte)sounding.Percent);
            writer.Write(sounding.Digs ?? -1);
            writer.WriteCount(sounding.Heard.Count);
            foreach (BuriedDeposit buried in sounding.Heard)
            {
                writer.Write(buried.Cell);
                writer.Write(buried.Good);
                writer.Write(buried.Position);
                writer.Write(buried.Yield);
            }
        }
    }

    private static KnowHowView ReadSettlement(PacketReader reader, KnowHowView view)
    {
        ushort flags = reader.ReadUInt16();
        view = view with { Rations = (flags & HasRations) != 0 ? reader.ReadByte() : null, IsHatchShut = (flags & HatchShut) != 0, IsAlarmed = (flags & IsAlarmed) != 0, IsColony = (flags & IsColony) != 0 };
        view = (flags & HasCellar) != 0 ? view with { CellarPlaces = reader.ReadByte(), DiggingSeconds = reader.ReadUInt16() } : view;
        view = (flags & IsACatcher) != 0 ? view with { CaughtPercent = reader.ReadByte(), Caught = reader.ReadUInt16() } : view;
        view = (flags & HasPromise) != 0 ? view with { Promised = reader.ReadDefinitionId() } : view;
        view = (flags & HasLevy) != 0 ? view with { LevySeconds = reader.ReadUInt16() } : view;
        view = (flags & HasPosts) != 0 ? view with { Posted = reader.ReadByte() } : view;
        view = (flags & IsAnEngine) != 0 ? view with { Engine = new EngineView(reader.ReadBool(), reader.ReadByte() is > 0 and byte lever ? (WeatherLever)(lever - 1) : null) } : view;
        view = (flags & IsARoof) != 0 ? view with { Roof = new RoofView((flags & HasWholeGlass) != 0, (flags & RoofHasPower) != 0) } : view;
        view = (flags & HasCrop) != 0 ? view with { Crop = new CropView((CropStage)reader.ReadByte(), reader.ReadByte(), reader.ReadUInt16()) } : view;
        return (flags & Listens) != 0 ? view with { Sounding = ReadSounding(reader) } : view;
    }

    private static void WriteBorders(PacketWriter writer, ValueList<BorderView> borders)
    {
        writer.WriteCount(borders.Count);
        foreach (BorderView border in borders)
        {
            writer.Write(border.Side);
            writer.Write(border.IsCrossed);
            writer.WriteCount(border.Stretches.Count);
            foreach (BorderStretch stretch in border.Stretches)
            {
                writer.Write(stretch.From);
                writer.Write(stretch.To);
            }
        }
    }

    private static ValueList<BorderView> ReadBorders(PacketReader reader)
    {
        var borders = new BorderView[reader.ReadCount()];
        for (int i = 0; i < borders.Length; i++)
        {
            SideId side = reader.ReadSide();
            bool isCrossed = reader.ReadBool();
            var stretches = new BorderStretch[reader.ReadCount()];
            for (int j = 0; j < stretches.Length; j++)
            {
                stretches[j] = new BorderStretch(reader.ReadVector3(), reader.ReadVector3());
            }

            borders[i] = new BorderView(side, [.. stretches], isCrossed);
        }

        return [.. borders];
    }

    private static void WriteWounded(PacketWriter writer, ValueList<WoundedView> wounded)
    {
        writer.WriteCount(wounded.Count);
        foreach (WoundedView unit in wounded)
        {
            writer.Write(unit.Id);
            writer.Write(unit.Side);
            writer.Write(unit.Definition);
            writer.Write(unit.Position);
            writer.Write(unit.Yaw);
            writer.Write((ushort)unit.SecondsLeft);
            writer.Write(unit.Carrier);
            writer.Write(unit.IsFetched);
        }
    }

    private static ValueList<WoundedView> ReadWounded(PacketReader reader)
    {
        var wounded = new WoundedView[reader.ReadCount()];
        for (int i = 0; i < wounded.Length; i++)
        {
            wounded[i] = new WoundedView(reader.ReadEntityId(), reader.ReadSide(), reader.ReadDefinitionId(), reader.ReadVector3(), reader.ReadSingle(), reader.ReadUInt16(), reader.ReadEntityId(), reader.ReadBool());
        }

        return [.. wounded];
    }

    private static SoundingView ReadSounding(PacketReader reader)
    {
        int strikes = reader.ReadByte();
        int percent = reader.ReadByte();
        int digs = reader.ReadInt32();
        var heard = new BuriedDeposit[reader.ReadCount()];
        for (int i = 0; i < heard.Length; i++)
        {
            heard[i] = new BuriedDeposit(reader.ReadInt32(), reader.ReadDefinitionId(), reader.ReadVector3(), reader.ReadInt32());
        }

        return new SoundingView(strikes, percent, digs < 0 ? null : digs, [.. heard]);
    }
}

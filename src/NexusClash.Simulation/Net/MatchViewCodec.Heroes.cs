using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Net;

/// <summary>Heroes, their buildings and what their abilities leave on the ground, as a view shows them.</summary>
public static partial class MatchViewCodec
{
    private static void WriteHero(PacketWriter writer, SideHeroView? hero)
    {
        writer.Write(hero != null);
        if (hero == null)
        {
            return;
        }

        writer.Write(hero.Unit);
        WriteOptionalDefinition(writer, hero.Definition);
        writer.Write(hero.Inside);
        writer.Write(hero.RespawnSeconds);
        writer.Write(hero.AwaySeconds);
    }

    private static SideHeroView? ReadHero(PacketReader reader) =>
        reader.ReadBool()
            ? new SideHeroView(reader.ReadEntityId(), ReadOptionalDefinition(reader), reader.ReadEntityId(), reader.ReadSingle())
            {
                AwaySeconds = reader.ReadSingle(),
            }
            : null;

    private static void WriteHeroPart(PacketWriter writer, HeroUnitView? hero)
    {
        writer.Write(hero != null);
        if (hero == null)
        {
            return;
        }

        writer.WriteCount(hero.Cooldowns.Count);
        foreach (float cooldown in hero.Cooldowns)
        {
            writer.Write(cooldown);
        }

        writer.Write(hero.Hero);
        writer.Write(hero.GoodsToRebuild);
        writer.WriteCount(hero.Choices.Count);
        foreach (DefinitionId choice in hero.Choices)
        {
            writer.Write(choice);
        }

        writer.Write(hero.RhythmSlot is AbilitySlot slot ? (int)slot : -1);
        writer.Write(hero.RhythmSeconds);
        writer.Write(hero.RhythmBonus);
        writer.WriteCount(hero.Scents.Count);
        foreach (ScentView scent in hero.Scents)
        {
            writer.Write(scent.Side);
            writer.Write(scent.Position);
            writer.Write(scent.Good);
        }
        writer.Write(hero.HitBonus);
    }

    private static HeroUnitView? ReadHeroPart(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        float[] cooldowns = new float[reader.ReadCount()];
        for (int i = 0; i < cooldowns.Length; i++)
        {
            cooldowns[i] = reader.ReadSingle();
        }

        HeroUnitView hero = new([.. cooldowns], reader.ReadDefinitionId(), reader.ReadInt32());
        var choices = new DefinitionId[reader.ReadCount()];
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i] = reader.ReadDefinitionId();
        }

        int slot = reader.ReadInt32();
        return hero with
        {
            Choices = [.. choices],
            RhythmSlot = slot >= 0 ? (AbilitySlot)slot : null,
            RhythmSeconds = reader.ReadSingle(),
            RhythmBonus = reader.ReadSingle(),
            Scents = ReadScents(reader),
            HitBonus = reader.ReadInt32(),
        };
    }

    private static ValueList<ScentView> ReadScents(PacketReader reader)
    {
        var scents = new ScentView[reader.ReadCount()];
        for (int i = 0; i < scents.Length; i++)
        {
            scents[i] = new ScentView(reader.ReadSide(), reader.ReadVector3(), reader.ReadDefinitionId());
        }

        return [.. scents];
    }

    private static void WriteHeroHome(PacketWriter writer, HeroHomeView? home)
    {
        writer.Write(home != null);
        if (home == null)
        {
            return;
        }

        writer.Write(home.IsHeroAlive);
        writer.Write(home.RespawnSeconds);
        writer.Write(home.ReviveCost.HasValue);
        if (home.ReviveCost is GoodAmounts cost)
        {
            WriteGoods(writer, cost);
        }
    }

    private static HeroHomeView? ReadHeroHome(PacketReader reader) =>
        reader.ReadBool()
            ? new HeroHomeView(reader.ReadBool(), reader.ReadSingle(), reader.ReadBool() ? ReadGoods(reader) : null)
            : null;

    private static void WriteAreas(PacketWriter writer, ValueList<AbilityAreaView> areas)
    {
        writer.WriteCount(areas.Count);
        foreach (AbilityAreaView area in areas)
        {
            writer.Write(area.Id);
            writer.Write(area.Side);
            writer.Write(area.Ability);
            writer.Write(area.Position);
            writer.Write(area.SecondsLeft);
            writer.Write(area.Carrier);
            writer.Write(area.Yaw);
            writer.Write(area.Length);
            writer.Write(area.SecondsUntilReady);
        }
    }

    private static ValueList<AbilityAreaView> ReadAreas(PacketReader reader)
    {
        var areas = new AbilityAreaView[reader.ReadCount()];
        for (int i = 0; i < areas.Length; i++)
        {
            areas[i] = new AbilityAreaView(
                reader.ReadEntityId(), reader.ReadSide(), reader.ReadDefinitionId(), reader.ReadVector3(), reader.ReadSingle(), reader.ReadEntityId())
            {
                Yaw = reader.ReadSingle(),
                Length = reader.ReadSingle(),
                SecondsUntilReady = reader.ReadSingle(),
            };
        }

        return [.. areas];
    }
}

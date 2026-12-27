using System;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>Colonies in which a Bot plays Cyan and has a Glade near it.</summary>
internal static class FieldBotStage
{
    public static readonly DefinitionId Hard = new("hard");

    /// <summary>A colony with twelve Workers and enough of everything near a Glade in fog, of which the first Calm has long gone by. All quiet contents look and sound the same from outside.</summary>
    public static (Match Match, MatchRunner Runner, ListeningBot Bot) InGlades(DefinitionId content, DefinitionId level, params string[] changes)
    {
        Match match = TestColonies.BeginWith(
            all => all.With(modes: [.. all.Modes.Select(mode => mode.Id != TestColonies.Mode ? mode : mode with
            {
                Glades = mode.Glades! with { Catalogue = [.. mode.Glades.Catalogue.Select(glade => glade.Danger == GladeDanger.Quiet ? glade with { Sign = new("smoke") } : glade)] },
                FieldBot = mode.FieldBot! with { FirstSeconds = 5 },
            })]),
            fogOfWar: true,
            changes: changes);
        match.AddGlade(TestGlades.Middle, content, TestGlades.Thicket, ring: 2);
        (MatchRunner runner, ListeningBot bot) = Play(match, level);
        return (match, runner, bot);
    }

    /// <summary>Gives Cyan eight more Workers and a full Depot in <paramref name="match"/>, and a Bot of <paramref name="level"/> its Seat.</summary>
    public static (MatchRunner Runner, ListeningBot Bot) Play(Match match, DefinitionId level)
    {
        EntityId hq = TestColonies.HqOf(match);
        for (int i = 0; i < 8; i++)
        {
            TestColonies.WorkerBeside(match, hq, new Vector3(6.5f, 0f, (i * 1.2f) - 4f));
        }

        EntityId depot = match.AddBuilding(SideId.Cyan, TestColonies.Depot, match.GetBuilding(hq).Position + new Vector3(0f, 0f, 9f));
        match.StageGoods(depot, StoreRole.Depot, [new GoodAmount(TestColonies.Planks, 40), new GoodAmount(TestColonies.Stone, 40), new GoodAmount(ShippedGoods.Wood, 40)]);
        ListeningBot bot = new(new MatchBot(SideId.Cyan, character: level));
        return (new MatchRunner(match, [bot], record: false), bot);
    }

    public static bool Until(MatchRunner runner, Func<bool> isSo, float seconds)
    {
        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond && !isSo(); tick++)
        {
            runner.Step();
        }

        return isSo();
    }
}

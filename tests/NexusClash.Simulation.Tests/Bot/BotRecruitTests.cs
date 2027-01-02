using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>How a Bot gets fighters where people arrive by themselves.</summary>
public sealed class BotRecruitTests
{
    /// <summary>While its people grumble a colony only gets Workers up to as many as a match begins with. A Bot that keeps all of those has no fighter for the rest of the match.</summary>
    [Fact]
    public void ABotWhosePeopleGrumbleTrainsWorkersThatOthersReplace()
    {
        Match match = TestColonies.BeginWith(shipped => shipped.With(botTuning: shipped.BotTuning with { OpeningDesiredWorkersMin = 12, MaxDesiredWorkers = 12 }));
        EntityId hq = TestColonies.HqOf(match);
        int opening = match.Mode.OpeningWorkers;
        for (int i = TestColonies.WorkersOf(match).Length; i < opening; i++)
        {
            TestColonies.WorkerBeside(match, hq, new Vector3(7f, 0f, (i * 1.5f) - 8f));
        }

        ScenarioStaging.AddNearHq(match, SideId.Cyan, new DefinitionId("barracks"), finished: true, reach: 10f);
        ScenarioStaging.AddNearHq(match, SideId.Cyan, new DefinitionId("house"), finished: true);
        ScenarioStaging.AddNearHq(match, SideId.Cyan, new DefinitionId("house"), finished: true);
        ScenarioStaging.SetGoods(match, SideId.Cyan, [new(new("metal"), 40), new(new("crystal"), 40), new(new("wood"), 40), new(new("mana"), 40), new(new("bread"), 40)]);
        MatchRunner runner = new(match, [new MatchBot(SideId.Cyan)], record: false);

        FieldBotStage.Until(runner, () => Fighters(match) >= 3 && Fighters(match) + TestColonies.WorkersOf(match).Length >= opening + 2, 300f);

        Assert.True(match.MoodStepOf(SideId.Cyan)!.ArrivalSpeed <= 0f, "Its people don't grumble.");
        Assert.True(Fighters(match) >= 3, $"It has {Fighters(match)} fighters and {TestColonies.WorkersOf(match).Length} Workers.");
        Assert.True(Fighters(match) + TestColonies.WorkersOf(match).Length >= opening + 2, "Nobody took their place.");
    }

    /// <summary>Food is made in several steps on the Mineral Planet. A hungry colony that Retrains those who would make it never eats again.</summary>
    [Fact]
    public void AHungryBotKeepsTheWorkersItsFoodTakes()
    {
        StagedMatch stage = ScenarioBuilder.OnGeneratedMap(9).InMode(TestColonies.Mode).InWorld(TestColonies.MineralPlanet).WithFactions(ShippedElarans.Id, TestFactions.Clankers)
            .WithBuilding(SideId.Cyan, new DefinitionId("barracks")).WithGoods(SideId.Cyan, [new(new("metal"), 60), new(new("crystal"), 60), new(new("ore"), 60), new(new("mana"), 60), new(new("rations"), 2)])
            .WithBot(SideId.Cyan).Build();

        stage.RunFor(90f);

        Assert.True(TestColonies.WorkersOf(stage.Match).Length > 6, $"{TestColonies.WorkersOf(stage.Match).Length} Workers are left and {Fighters(stage.Match)} fight.");
    }

    private static int Fighters(Match match) => match.Units.Concat(match.UnitsInside).Count(unit => unit is { Side: SideId.Cyan, IsAlive: true, Weapon: not null, Gathering: null });
}

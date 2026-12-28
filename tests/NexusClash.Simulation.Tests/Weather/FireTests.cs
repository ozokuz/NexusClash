using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Weather;

/// <summary>What Lightning does to a wood: a fire that goes from tree to tree, and what it leaves.</summary>
public sealed class FireTests
{
    private const ulong Guest = 2;
    private const string Strikes = "environments.forest_world.Storm.Hazards.lightning.Strikes.";
    private static readonly DefinitionId _trees = new("trees");
    private static readonly DefinitionId _woodStation = new("wood_station");

    [Fact]
    public void AStrikeBurnsAWoodUpToItsLimitAndLeavesAWayAndAKeyframeKnowsTheFire()
    {
        Match match = BeginWood(rows: 6);
        StrikesRecord strikes = StrikesOf(match);
        match.StageWeather(WeatherPhase.Storm);
        Assert.True(TestMatches.RunUntil(match, () => Burning(match).Length > 1, 30f), "The fire never went over.");
        Assert.All(match.Deposits, tree => Assert.False(tree.IsDepleted));

        SimulationKeyframe keyframe = match.CaptureKeyframe();
        BurnOut(match);
        ulong hash = match.ComputeStateHash();
        DepositState[] burnt = [.. match.Deposits.Where(tree => tree.IsDepleted)];
        Assert.Equal(strikes.FireMost, burnt.Length);
        Assert.All(burnt, tree => Assert.True(match.TrySampleNavMesh(tree.Position, 0.3f, out _), $"The place of {tree.Id} is still closed."));

        match.RestoreKeyframe(keyframe);
        Assert.NotEmpty(Burning(match));
        BurnOut(match);
        Assert.Equal(hash, match.ComputeStateHash());
    }

    /// <summary>A scout sees one end of a burning wood. The other end tells its Team nothing, on the Host or on a Guest, not even once it has burnt down.</summary>
    [Fact]
    public void ATeamLearnsOnlyOfTheFireItSees()
    {
        Match match = BeginWood(rows: 6, fogOfWar: true);
        match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(0.5f, 0f, -9f));
        TestMatches.RunTicks(match, 1);
        SnapshotOutbox host = new();
        SnapshotInbox guest = new();
        HashSet<EntityId> shown = [];
        HashSet<EntityId> hidden = [];
        Dictionary<EntityId, int> seen = [];
        match.StageWeather(WeatherPhase.Storm);
        void Look()
        {
            MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
            host.Begin([Guest]);
            Assert.Equal(view.Deposits, guest.Read(host.Next(Guest, view, [])).View.Deposits);
            EntityId[] told = [.. view.Deposits.Where(tree => tree.IsBurning).Select(tree => tree.Id)];
            Assert.Equal(Burning(match).Where(id => match.Fog.IsDepositVisible(SideId.Cyan, id)), told);
            foreach (DepositView tree in view.Deposits)
            {
                Assert.True(tree.IsVisible || tree.Yield == seen.GetValueOrDefault(tree.Id, tree.MaxYield), $"{tree.Id} changed out of sight.");
                seen[tree.Id] = tree.Yield;
            }

            shown.UnionWith(told);
            hidden.UnionWith(Burning(match).Except(told));
        }

        Assert.True(TestMatches.RunUntil(match, () => Burning(match).Length > 0, 30f));
        while (Burning(match).Length > 0)
        {
            Look();
            match.Step();
        }

        Look();
        Assert.NotEmpty(shown);
        Assert.NotEmpty(hidden);
    }

    /// <summary>The rain harms nobody here: it would send the Worker home.</summary>
    [Fact]
    public void AWorkerGoesOnAtABurningTreeAndAtTheNextOnceItIsGone()
    {
        Match match = BeginWood(rows: 1, Strikes + "FirePercent=0", Strikes + "FireSeconds=4", Strikes + "EverySeconds=1", "environments.forest_world.Storm.Hazards.rain.HarmPerMinute=0");
        EntityId tree = match.Deposits[0].Id;
        EntityId station = match.AddBuilding(SideId.Cyan, _woodStation, new Vector3(0f, 0f, -10f));
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestColonies.WorkerOf(match), new Vector3(0f, 0f, -6f));
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);
        GatheringState job = match.GetUnit(worker).Gathering!;
        Assert.True(TestMatches.RunUntil(match, () => job.CargoAmount == 1, 30f));
        match.StageWeather(WeatherPhase.Storm);
        Assert.True(TestMatches.RunUntil(match, () => match.IsBurning(tree), 5f));
        match.StageWeather(WeatherPhase.Calm);
        match.AddFill(_trees, match.GetDeposit(tree).Position + new Vector3(3f, 0f, 0f), FillDensity.Dense);
        int before = job.CargoAmount;
        Assert.True(TestMatches.RunUntil(match, () => !match.IsBurning(tree), 10f));

        Assert.True(match.GetDeposit(tree).IsDepleted);
        Assert.InRange(job.CargoAmount, before + 1, 9);
        Assert.True(TestMatches.RunUntil(match, () => job.CargoAmount == 10, 30f), "The Worker didn't fill up at the next tree.");
    }

    /// <summary>A closed wood, <paramref name="rows"/> trees deep and wide, and Lightning that always finds it, once in a while. Whatever burns there burns down.</summary>
    private static Match BeginWood(int rows, params string[] changes) => BeginWood(rows, false, changes);

    private static Match BeginWood(int rows, bool fogOfWar, params string[] changes)
    {
        Match match = TestColonies.BeginWith(_ => FilledMaps.Definitions, fogOfWar: fogOfWar,
            changes: [Strikes + "Reach=200", Strikes + "EverySeconds=20", Strikes + "FirePercent=100", Strikes + "DepositHarm=1000", .. changes]);
        for (int i = 0; i < rows * rows; i++)
        {
            match.AddFill(_trees, new Vector3((3f * (i % rows)) - (1.5f * rows) + 2f, 0f, 3f * (i / rows)), FillDensity.Dense);
        }

        TestMatches.RunTicks(match, 1);
        return match;
    }

    private static StrikesRecord StrikesOf(Match match) => match.Environment.Storm!.Hazards.First(hazard => hazard.Strikes != null).Strikes!;

    private static EntityId[] Burning(Match match) => [.. match.Deposits.Select(tree => tree.Id).Where(match.IsBurning)];

    /// <summary>Runs until the fire is out, in a Calm, so that nothing lights another.</summary>
    private static void BurnOut(Match match)
    {
        match.StageWeather(WeatherPhase.Calm);
        Assert.True(TestMatches.RunUntil(match, () => Burning(match).Length == 0, 120f), "The fire never went out.");
        TestMatches.RunTicks(match, 5);
    }
}

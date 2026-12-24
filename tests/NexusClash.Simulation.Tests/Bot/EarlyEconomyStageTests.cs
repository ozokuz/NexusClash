using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Shared.Scenarios;
using Xunit;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>
/// The early economy stage (<see cref="StageScenarios.EarlyEconomy"/>): from its HQ and opening
/// Workers alone each Bot puts up a Wood Station, assigns Workers to it and gathers Wood.
/// </summary>
public sealed class EarlyEconomyStageTests
{
    private const float MaxSeconds = 90f;

    [Theory]
    [InlineData(MatchFormat.OneVsOne)]
    [InlineData(MatchFormat.TwoVsTwo)]
    public void EachBotBuildsAWoodStationStaffsItAndGathersWood(MatchFormat format)
    {
        StagedMatch staged = StageScenarios.EarlyEconomy(format).Build();
        Match match = staged.Match;
        IReadOnlyList<SideId> sides = MatchFormats.Sides(format);
        var wood = sides.ToDictionary(side => side, side => WoodOf(match, side));
        HashSet<SideId> delivered = new();

        staged.RunUntil(() => delivered.Count == sides.Count, MaxSeconds, _ =>
        {
            foreach (SideId side in sides)
            {
                int now = WoodOf(match, side);
                if (now > wood[side] && HasStaffedWoodStation(match, side))
                {
                    delivered.Add(side);
                }

                wood[side] = now;
            }
        });

        foreach (SideId side in sides)
        {
            Assert.True(HasStaffedWoodStation(match, side), $"{side}'s Bot staffed no finished Wood Station within {MaxSeconds} s.");
            Assert.True(delivered.Contains(side), $"{side}'s Workers delivered no Wood within {MaxSeconds} s.");
        }
    }

    private static int WoodOf(Match match, SideId side) => match.Goods.Available(side, GoodsContext.SideWide).Wood;

    private static bool HasStaffedWoodStation(Match match, SideId side) =>
        match.Buildings.Any(station => station is { IsAlive: true, IsOperational: true } && station.Side == side && station.Definition == TestMatches.Station
            && match.Robots.Any(robot => robot.IsAlive && robot.Gathering is GatheringState job && job.Station == station.Id));
}

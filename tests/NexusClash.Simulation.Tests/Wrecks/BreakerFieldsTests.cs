using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Tests.Wildlife;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Wrecks;

/// <summary>Where wrecks fall on the Maps of the world that ships with them: the same for every Side, near no HQ, and only where a ring was.</summary>
public sealed class BreakerFieldsTests(ITestOutputHelper output)
{
    private static readonly DefinitionId _world = new("breaker_fields");

    /// <summary>The longest of the ways to what is as far for everybody may be so many times the shortest.</summary>
    private const float MostUneven = 1.6f;

    public static TheoryData<MatchFormat> Formats => [.. Enum.GetValues<MatchFormat>()];

    [Theory]
    [MemberData(nameof(Formats))]
    public void EveryStormBringsEachSideTheSameAsFarFromItsHq(MatchFormat format) => Check(format, seeds: 2);

    /// <summary>The same over many seeds, for a change to how Maps or the places of wrecks are laid.</summary>
    [Theory]
    [Trait("Category", "Soak")]
    [MemberData(nameof(Formats))]
    public void OverManySeeds(MatchFormat format) => Check(format, seeds: 20);

    private void Check(MatchFormat format, int seeds)
    {
        const int storms = 3;
        List<string> problems = [];
        int fewer = 0;
        List<string> uneven = [];
        for (int seed = 1; seed <= seeds; seed++)
        {
            Match match = WildlifeMapTests.Begin(_world, format, seed * 7919);
            SideId[] sides = [.. MatchFormats.Sides(format)];
            Vector3[] hqs = [.. sides.Select(side => match.GetBuilding(match.StartingHqOf(side)).Position)];
            for (int storm = 1; storm <= storms; storm++)
            {
                match.StageWeather(WeatherPhase.Omen, number: storm);
                match.Step();
                ComingDeposit[] brought = [.. match.ComingDeposits.Where(coming => coming.Storm == storm)];
                fewer += brought.Length < 8 ? 1 : 0;
                string where = $"{format} seed {seed} Storm {storm}";
                foreach (IGrouping<DefinitionId, ComingDeposit> kind in brought.GroupBy(coming => match.Environment.ComingDeposits!.Kinds[coming.Kind].Fill))
                {
                    int[] counts = [.. sides.Select(side => kind.Count(coming => coming.For == side))];
                    float[] ways = [.. sides.Select((side, i) => kind.Where(coming => coming.For == side).Select(coming => WildlifeMapTests.WayTo(match, hqs[i], coming.Place)).DefaultIfEmpty(0f).Average())];
                    output.WriteLine($"{where}: {kind.Key} {string.Join("/", ways.Select(way => $"{way:0}"))} m");
                    if (counts.Distinct().Count() > 1)
                    {
                        problems.Add($"{where}: {kind.Key} {string.Join("/", counts)}");
                    }

                    if (ways.Max() > ways.Min() * MostUneven)
                    {
                        uneven.Add($"{where}: {kind.Key} {string.Join("/", counts)} at {string.Join("/", ways.Select(way => $"{way:0}"))} m");
                    }
                }

                if (!brought.Any(coming => match.FillOf(coming.Kind).Good == ShippedGoods.Wood))
                {
                    problems.Add($"{where}: nobody gets Wood");
                }

                problems.AddRange(brought.Where(coming => hqs.Any(hq => Vector3.Distance(hq, coming.Place) < match.Environment.ComingDeposits!.ClearOfHq)).Select(coming => $"{where}: at an HQ"));
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));

        // The Wood that is promised to everybody comes even where no even places are left.
        Assert.True(uneven.Count * 50 <= seeds * storms, string.Join("\n", uneven));
        Assert.True(fewer * 10 <= seeds * storms * 3, $"{fewer} of {seeds * storms} Storms bring fewer than 8.");
    }

    /// <summary>Everything that came stands where its ring was, and nothing came without one.</summary>
    [Fact]
    public void NothingFallsOutsideARing()
    {
        Match match = WildlifeMapTests.Begin(_world, MatchFormat.OneVsOne, 7919);
        match.StageWeather(WeatherPhase.Omen, 1f);
        match.Step();
        Vector3[] rings = [.. match.ComingDeposits.Select(coming => coming.Place)];
        List<DepositCame> came = [];
        while (match.Weather!.Phase != WeatherPhase.Calm)
        {
            came.AddRange(match.Step().Events.OfType<DepositCame>());
        }

        Assert.Equal(rings.Length, came.Count);
        Assert.Empty(match.ComingDeposits);
        Assert.All(came, each => Assert.Contains(rings, ring => Flat(ring, each.Position) < 0.01f && (each.Deposit.IsNone || Flat(match.GetDeposit(each.Deposit).Position, ring) < 0.01f)));
        Assert.Contains(came, each => !each.Deposit.IsNone);

        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
    }

    /// <summary>In Short Combat three fall, each announced, and as far for both Sides.</summary>
    [Fact]
    public void AtFixedTimesEachIsAsFarForEverybody()
    {
        Match match = StandardMatches.Create(4242, MatchFormat.OneVsOne, [ShippedElarans.Id, ShippedElarans.Id], environment: _world);
        ComingDepositsRecord rules = match.Environment.ComingDeposits!;
        foreach (int at in rules.AtSeconds)
        {
            Run(at - rules.NoticeSeconds - 1);
            Assert.Empty(match.ComingDeposits);
            Run(at - rules.NoticeSeconds + 1);
            ComingDeposit coming = Assert.Single(match.ComingDeposits);
            float[] ways = [.. new[] { SideId.Cyan, SideId.Orange }.Select(side => WildlifeMapTests.WayTo(match, match.GetBuilding(match.StartingHqOf(side)).Position, coming.Place))];
            output.WriteLine($"at {at} s: {ways[0]:0} and {ways[1]:0} m");
            Assert.True(ways.Max() <= ways.Min() * MostUneven);
            Run(at + 1);
            Assert.Empty(match.ComingDeposits);
        }

        void Run(int second)
        {
            while (match.Tick < (long)second * TickRate.TicksPerSecond)
            {
                match.Step();
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Tests.Shared.Traces;

/// <summary>
/// The only place a <see cref="MatchTrace"/> reads game state. When a refactor renames or reshapes
/// that state, adapt the reads here so they give the same text; the baselines must not change. It
/// uses the match's public state only, never its state walk, state hash or a wire codec.
/// </summary>
internal static class MatchTraceReader
{
    public static TraceSample Sample(Match match) => new(
        match.Tick,
        [
            .. match.Robots.Select(robot => new TraceEntry("robot", Id(robot.Id), Describe(robot))),
            .. match.Buildings.Select(building => new TraceEntry("building", Id(building.Id), Describe(building))),
            .. match.Deposits.Select(deposit => new TraceEntry("deposit", Id(deposit.Id), Text(deposit.RemainingYield))),
            .. MatchFormats.Sides(match.Settings.Format).Select(side => new TraceEntry("goods", Name(side), DescribeGoods(match, side))),
            new TraceEntry("outcome", "match", Describe(match.Outcome)),
        ]);

    private static string Describe(RobotState robot) =>
        $"{robot.Definition} {Name(robot.Side)} hp={Text(robot.Hp)} at={Text(robot.Position)}";

    private static string Describe(BuildingState building) =>
        $"{building.Definition} {Name(building.Side)} hp={Text(building.Hp)} built={Text(building.ConstructionProgress)}";

    /// <summary>
    /// The Goods <paramref name="side"/> holds, by Good id in alphabetical order. A Good it has none of
    /// is left out, so a Good added to the catalogue that nobody holds changes no trace.
    /// </summary>
    private static string DescribeGoods(Match match, SideId side)
    {
        IEnumerable<string> held = GoodsOf(match, side)
            .Where(good => good.Amount != 0)
            .OrderBy(good => good.Good, StringComparer.Ordinal)
            .Select(good => $"{good.Good}:{Text(good.Amount)}");
        return string.Join(' ', held);
    }

    private static IEnumerable<(string Good, int Amount)> GoodsOf(Match match, SideId side)
    {
        GoodAmounts goods = match.Goods.Available(side, GoodsContext.SideWide);
        return
        [
            ("wood", goods.Wood),
            ("ore", goods.Ore),
            ("crystal", goods.Crystal),
            ("metal", goods.Metal),
            ("ammo", goods.Ammo),
        ];
    }

    private static string Describe(MatchOutcome outcome)
    {
        string defeated = string.Join(',', outcome.DefeatGroups.Select(group => string.Join('+', group.Select(Name))));
        string result = !outcome.IsOver ? "ongoing"
            : outcome.IsDraw ? "draw"
            : $"won by team {outcome.WinningTeam?.Index}";
        return $"{result} reason={outcome.EndReason} defeated={defeated} final={outcome.FinalTick.ToString(CultureInfo.InvariantCulture)}";
    }

    private static string Name(SideId side) => side.ToString().ToLowerInvariant();

    private static string Id(EntityId id) => Text(id.Value);

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>The shortest text that reads back as exactly <paramref name="value"/>.</summary>
    private static string Text(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string Text(Vector3 value) => $"{Text(value.X)},{Text(value.Y)},{Text(value.Z)}";
}

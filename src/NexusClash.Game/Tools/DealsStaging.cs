using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages everything Short Economy has on offer besides the Market: a Trader that has landed, signed contracts, and a Broker's Office with a loan.</summary>
internal static class DealsStaging
{
    private const int Runners = 3;

    /// <summary>Plays on until a Trader has landed, with three Workers of each Side running to it, and returns the point to look at.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, SideId own, SideId rival, bool lookAtLanding)
    {
        MatchController match = arena.MatchController;
        Simulation.Matches.Match simulation = match.Simulation!;
        ParityUiStaging.PlaceCompleted(match, BuildingIds.BrokersOffice, arena.PlayerHq.GlobalPosition + new Vector3(1.5f, 0f, 8.5f));
        match.Submit(MatchOrder.SetSellLine(rival, StagedGoods.Ore, 20, Credits.Of(14)));
        PlayTo(match, simulation.Mode.Economy!.Traders!.Times.AnnouncedAt(0) + 1);

        TraderVisit visit = simulation.Trader!;
        Vector3 landing = simulation.Landings[visit.Landing].Position.ToGodot();
        SideId[] sides = [own, rival];
        for (int i = 0; i < sides.Length; i++)
        {
            MatchStaging.SetGoods(match, sides[i], [new GoodAmount(visit.Good, 25)]);
            match.Submit(MatchOrder.SignContract(sides[i], simulation.Contracts.First(contract => contract.Side == null).Id));
            match.RunTicks(1);
        }

        match.Submit(MatchOrder.WatchRival(own, rival));
        match.Submit(MatchOrder.BorrowGood(own, StagedGoods.Ore));
        PlayTo(match, visit.LandsAt - (6 * TickRate.TicksPerSecond));
        for (int i = 0; i < sides.Length; i++)
        {
            float x = i == 0 ? -7f : 7f;
            EntityId[] runners = [.. Enumerable.Range(0, Runners).Select(n =>
                MatchStaging.SpawnUnit(match, sides[i], new DefinitionId("worker"), landing + new Vector3(x, 0f, n - 1f)))];
            match.Submit(MatchOrder.JoinRace(sides[i], runners, visit.Id));
        }

        PlayTo(match, visit.LandsAt + (3 * TickRate.TicksPerSecond));
        return lookAtLanding ? landing : match.LastView!.Market!.Exchange!.Position.ToGodot();
    }

    private static void PlayTo(MatchController match, long tick) => match.RunTicks((int)(tick - match.LastView!.Tick));
}

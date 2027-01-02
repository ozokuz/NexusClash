using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Keeps enough of a Side's people free to fight where Goods lie in stores and people have a mood. There a colony wants many hands, and after its losses hardly anybody new arrives:
/// without these two rules it would work on with nobody to attack or defend.
/// </summary>
internal sealed partial class BotEconomyDirector
{
    /// <summary>At most half of all the people the Side can have are Workers, however many its Stations, crews and haulers could use.</summary>
    private static int LeavingFighters(BotWorld w, int workers) =>
        w.Match.Stores == null ? workers : SimMath.Min(workers, (w.Match.HighestUnitCapOf(w.Side) + 1) / 2);

    /// <summary>
    /// One for each Good its food takes and one to build, while there is little to eat and it has to be made: a colony that turns these into fighters never cooks again, and hungry people neither
    /// work nor fight. 0 otherwise.
    /// </summary>
    private int HandsForFood(BotWorld w) => _foodChain.Count > 0 && IsShortOfFood(w) ? LeavingFighters(w, _foodChain.Count + 1) : 0;

    /// <summary>
    /// How many Workers stay when others Retrain: one fewer than a match begins with while the mood lets nobody come but to a Side with fewer than that. Each who becomes a fighter then
    /// makes room for another Worker, and no other way brings that Side more people.
    /// </summary>
    private int WorkersToKeep(BotWorld w, bool hasFullReserve)
    {
        int desired = SimMath.Max(DesiredWorkers(w, hasFullReserve), HandsForFood(w));
        return w.Match.MoodStepOf(w.Side) is { ArrivalSpeed: <= 0f } && w.Match.FactionOf(w.Side).Mood!.FewWorkersArrivalSpeed > 0f && !IsShortOfFood(w) && w.Match.HasRoomFor(w.Side, halfPlaces: 2)
            ? SimMath.Min(desired, w.Match.Mode.OpeningWorkers - 1)
            : desired;
    }
}

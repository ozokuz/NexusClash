namespace NexusClash.Simulation.Events;

/// <summary>What the Forbidden Glades ask for (Match.Forbidden.cs). Each effect says what it means.</summary>
internal partial interface IEventHost
{
    void HardenStorm(int steps);

    void FoundBase(ContestResult result, int homes);

    void GiveHomeGoods(ContestResult result, int perMille);
}

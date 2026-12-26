namespace NexusClash.Simulation.Events;

/// <summary>What the Forbidden Glades ask for (Match.Forbidden.cs). Each effect says what it means.</summary>
internal partial interface IEventHost
{
    void HardenStorm(int steps);

    void FoundBase(ContestResult result, int homes);

    void GiveHomeGoods(ContestResult result, int perMille);

    bool HasCase(SideId side, int withinSeconds);

    void SettleCase(ContestResult result, int withinSeconds, int perMille);

    void ForgiveDeeds(ContestResult result);

    void TakeChair(ContestResult result, int seconds);

    void KeepCrew(ContestResult result, int count);

    void HandOutRelic(ContestResult result, Definitions.ValueList<Glades.BurdenRecord> relics);
}

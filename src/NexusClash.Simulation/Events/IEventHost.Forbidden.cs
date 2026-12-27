using NexusClash.Simulation.Definitions;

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

    void RetireCrews(ContestResult result);

    bool HasRunningDanger(SideId side);

    void EndDanger(ContestResult result);

    void GiveFreePatent(ContestResult result);

    bool HasFreePatent();

    void GrowCovers(ContestResult result);

    void ThinCovers(ContestResult result, int cells, int within);

    void LoosenStar(ContestResult result, int damage, int cells, int seconds);

    void EndStorm(ContestResult result);

    void PassStarOn(ContestResult result, Effects.PassStarOn star);

    void TellOfRelics(ContestResult result, Glades.Whose whose);

    void OpenLock(ContestResult result, Effects.OpenLock opened);

    void StirSleeper(ContestResult result, Effects.StirSleeper stir);

    void SendGiant(ContestResult result, bool isTurned, int damage, int warnSeconds);

    void RaiseRow(ContestResult result, DefinitionId building, int count, int spacing);

    void HandOutRelic(ContestResult result, Definitions.ValueList<Glades.BurdenRecord> relics, Definitions.ValueList<EventEffect> otherwise);
}

using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Events;

/// <summary>What only effects in a Glade ask for (Match.GladeBeats.cs, Match.GladeEnds.cs). Each effect says what it means.</summary>
internal partial interface IEventHost
{
    void Repeat(ContestResult result, Repeat repeat);

    void EndRepeats(ContestResult result);

    void Blast(ContestResult result, Blast blast);

    void OpenDeposits(ContestResult result, DefinitionId good, int yield, int count);

    void GivePeople(ContestResult result, GivePeople people);

    void BringWeather(int perMille);

    void CallWorker(ContestResult result, Whose whose);

    void Sing(ContestResult result, Sing song);

    void AskGoods(ContestResult result, AskGoods asked);

    void LiftMood(ContestResult result, int steps, int weatherCycles);

    void HurtCrew(ContestResult result);

    void PlayCardFor(ContestResult result, PlayCardFor play);
}

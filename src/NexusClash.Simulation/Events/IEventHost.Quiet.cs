using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Effects;

namespace NexusClash.Simulation.Events;

/// <summary>What the Quiet Glades ask for (Match.QuietGlades.cs). Each effect says what it means.</summary>
internal partial interface IEventHost
{
    void PlayCardFor(ContestResult result, PlayCardFor play);

    void ClearMiddle(ContestResult result);

    void Deliver(ContestResult result, DeliverGoods goods);

    void KnowStorms(SideId side, int storms);

    void LeadHome(ContestResult result, LeadHome lead);

    void HarnessBeasts(SideId side, HarnessBeasts beasts);

    void OpenWay(ContestResult result, SideId side, OpenWay way);

    void ShortenSurveys(SideId side, ShortenSurveys way);

    void WakeGlade(ContestResult result, GladeDanger danger);
}

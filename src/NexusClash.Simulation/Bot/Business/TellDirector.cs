using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// Looks for whoever is behind the Schemes that hit a Bot. It finds some Tells after a while and never notices the others (<see cref="BotCharacterRecord.TellPerMille"/>), and who sent one it learns as everybody does,
/// once it has looked.
/// </summary>
internal sealed class TellDirector
{
    private readonly Delays<EntityId> _tells;
    private readonly Delays<(long Tick, CardTarget Subject)> _news;

    public TellDirector(MatchRandom random)
    {
        _tells = new Delays<EntityId>(random);
        _news = new Delays<(long, CardTarget)>(random);
    }

    public void Tick(IDesk desk)
    {
        BusinessBotRecord rules = desk.Rules;
        foreach (TellView tell in desk.View.Tells)
        {
            if (_tells.IsDue(tell.Id, desk.Seconds, rules.TellLeastSeconds, rules.TellMostSeconds, desk.Character.TellPerMille))
            {
                desk.Does(MatchOrder.ExposeScheme(tell.Victim ?? desk.Seat, tell.Id));
            }
        }

        foreach (TickerEntry entry in desk.View.Market?.Ticker ?? [])
        {
            if (entry.Subject is not CardTarget subject)
            {
                continue;
            }

            // It knows its own books, and everybody sees a ship that does come.
            bool isDoubtful = entry is SideInTrouble trouble ? trouble.Of == desk.Seat : Doubts.IsDoubtful(desk.View, entry) && desk.Seconds - TickRate.SecondsOf(entry.Tick) < rules.TellMostSeconds;
            if (isDoubtful && _news.IsDue((entry.Tick, subject), desk.Seconds, rules.TellLeastSeconds, rules.TellMostSeconds, desk.Character.TellPerMille))
            {
                desk.Does(MatchOrder.LookIntoNews(desk.Seat, entry.Tick, subject));
                _news.Never((entry.Tick, subject));
            }
        }
    }
}

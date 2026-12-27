using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>What the Choices of Glades do to the match (<see cref="IEventHost"/>): Goods, news of other Glades, a home, a guest on the steps, people that are offended, and Claims. Any Map event can bring these as well.</summary>
public sealed partial class Match
{
    /// <summary>Which people talk to whom no more, in the order it came to that.</summary>
    private readonly List<GladeGrudge> _gladeGrudges = [];

    internal IReadOnlyList<GladeGuest> GladeGuests => _gladeGuests;

    internal IReadOnlyList<GladeGrudge> GladeGrudges => _gladeGrudges;

    void IEventHost.GiveGoods(ContestResult result, GoodAmounts goods)
    {
        GoodAmounts part = [.. goods.Select(each => each with { Amount = (int)((long)each.Amount * result.PerMille / 1000) }).Where(each => each.Amount > 0)];
        foreach (SideId side in result.Winners)
        {
            if (_stores == null)
            {
                Goods.Deposit(side, GoodsContext.SideWide, part);
            }
            else if (result.Glade is GladeState glade && CampOf(glade, side) is GladeCamp camp && _stores.At(camp.Building) is { OutTray: GoodsStore tray } at)
            {
                foreach (GoodAmount each in part)
                {
                    _stores.Stage(at, tray, each.Good, each.Amount);
                }
            }
            else
            {
                _stores.Note(GoodsFlow.Deposited, part);
                Spill(part, result.Glade?.Position ?? HqPlaceOf(side));
            }
        }
    }

    void IEventHost.TellOfGlades(ContestResult result, SideId side, int count, bool waitsForCalm) =>
        _gladeNews.Add(new GladeNews(side, count, result.Glade?.Position ?? HqPlaceOf(side), waitsForCalm && _weather != null));

    void IEventHost.SettleInGlade(ContestResult result, SideId side, DefinitionId building, int healthPercent)
    {
        if (result.Glade is not GladeState glade || CentreOf(glade) is not NavFootprint centre)
        {
            return;
        }

        glade.HasCentre = false;
        PushCover(_glades.IndexOf(glade));
        BuildingState settled = CreateBuilding(side, Definitions.GetBuilding(building), BuildGrid.Near(Definitions.GetBuilding(building), centre.Center), underConstruction: false);
        if (healthPercent < 100)
        {
            DealDamage(settled.Id, settled.Hp - SimMath.Max(1, settled.Hp * healthPercent / 100), EntityId.None);
        }
    }

    void IEventHost.LeaveGuest(SideId side, DefinitionId guest, int moodSteps) => _gladeGuests.Add(new GladeGuest(side, guest, moodSteps));

    void IEventHost.TurnAway(SideId side, DefinitionId people)
    {
        if (!_gladeGrudges.Exists(grudge => grudge.Side == side && grudge.People == people))
        {
            _gladeGrudges.Add(new GladeGrudge(side, people));
        }
    }

    /// <summary>A guest moves into the first home its host finishes.</summary>
    private void HouseGuest(BuildingState building)
    {
        if (_gladeGuests.Count > 0 && Definitions.GetBuilding(building.Definition) is { Housing: > 0, IsHq: false })
        {
            int index = _gladeGuests.FindIndex(guest => guest.Side == building.Side);
            if (index >= 0)
            {
                _gladeGuests.RemoveAt(index);
            }
        }
    }

    /// <summary>Tells whoever earned it what is inside other Glades. What waits for a Calm is told in its first tick.</summary>
    private void TellGladeNews()
    {
        bool isCalmNew = _gladeNews.Count > 0 && _weather is { Phase: WeatherPhase.Calm } weather && weather.TicksLeft == TicksOf(WeatherPhase.Calm);
        for (int i = 0; i < _gladeNews.Count;)
        {
            GladeNews news = _gladeNews[i];
            if (news.WaitsForCalm && !isCalmNew)
            {
                i++;
                continue;
            }

            IEnumerable<GladeState> closed = _glades.Where(glade => !glade.IsOpen && !KnowsContent(news.Side, glade));
            closed = GladeRules!.Survey != null
                ? closed.Where(glade => glade.CallAt != null).OrderBy(glade => glade.CallAt)
                : closed.OrderBy(glade => SimMath.DistanceSquared(glade.Position, news.From)).ThenBy(glade => glade.Id.Value);
            foreach (GladeState glade in closed.Take(news.Count).ToArray())
            {
                glade.NoteNamed(news.Side);
            }

            _gladeNews.RemoveAt(i);
        }
    }
}

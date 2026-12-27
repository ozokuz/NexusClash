using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.MapEvents;
using NexusClash.Simulation;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>Which Worker feeds which beast with what, for the player's Orders at a <see cref="LeadBeasts"/>.</summary>
internal static class BeastFeeding
{
    /// <summary>What a right-click on Unit <paramref name="unit"/> has the player's Workers do; null when it is no beast, or the player has nothing it would follow.</summary>
    public static FeedWork? WorkFor(MatchController match, EntityId unit)
    {
        if (RulesOf(match) is not LeadBeasts rules || match.LastView?.Events?.Current?.Contest is not LeadBeastsView view)
        {
            return null;
        }

        int beast = view.Beasts.ToList().FindIndex(each => !each.Unit.IsNone && each.Unit == unit);
        return beast >= 0 && CheapestFor(match, rules, view.Beasts[beast]) >= 0 ? new FeedWork(beast) : null;
    }

    /// <summary>The spots for <paramref name="workers"/>, for as many as there is something to do.</summary>
    public static IEnumerable<(EntityId Worker, int Spot)> Plan(MatchController match, FeedWork work, IReadOnlyList<(EntityId Id, Vector3 At)> workers)
    {
        if (RulesOf(match) is not LeadBeasts rules || match.LastView is not MatchView seen || seen.Events?.Current?.Contest is not LeadBeastsView view)
        {
            yield break;
        }

        if (work.Beast >= 0)
        {
            foreach ((EntityId worker, _) in workers)
            {
                yield return (worker, rules.SpotOf(work.Beast, FoodFor(match, rules, view.Beasts[work.Beast], work.Food)));
            }

            yield break;
        }

        List<(int Number, Vector3 At, int Food)> free =
        [
            .. view.Beasts.Select((beast, i) => (Beast: beast, Number: i)).Where(each => !each.Beast.Unit.IsNone && !IsOurs(match, each.Beast))
                .Select(each => (each.Number, At: seen.Units.FirstOrDefault(unit => unit.Id == each.Beast.Unit)?.Position.ToGodot(), Food: FoodFor(match, rules, each.Beast, work.Food)))
                .Where(each => each.At != null && each.Food >= 0).Select(each => (each.Number, each.At!.Value, each.Food)),
        ];
        foreach ((EntityId worker, Vector3 at) in workers)
        {
            if (free.Count == 0)
            {
                yield break;
            }

            (int Number, Vector3 At, int Food) nearest = free.MinBy(beast => beast.At.DistanceSquaredTo(at));
            free.Remove(nearest);
            yield return (worker, rules.SpotOf(nearest.Number, nearest.Food));
        }
    }

    private static bool IsOurs(MatchController match, BeastView beast) => beast.Side is SideId side && match.TeamOf(side) == match.TeamOf(match.LocalSide);

    /// <summary>Food number <paramref name="wanted"/> where the beast would follow it, or the cheapest it would; negative for none.</summary>
    private static int FoodFor(MatchController match, LeadBeasts rules, BeastView beast, int wanted) => wanted < 0 ? CheapestFor(match, rules, beast) : wanted < WorseThan(match, rules, beast) ? wanted : -1;

    private static int CheapestFor(MatchController match, LeadBeasts rules, BeastView beast)
    {
        for (int food = WorseThan(match, rules, beast) - 1; food >= 0; food--)
        {
            if (match.LastView?.SideOf(match.LocalSide)?.Goods?[rules.Foods[food]] >= rules.Meal)
            {
                return food;
            }
        }

        return -1;
    }

    /// <summary>The first food that is too bad to call it away from a rival; all are good enough for one that is hungry or ours.</summary>
    private static int WorseThan(MatchController match, LeadBeasts rules, BeastView beast) => beast is { Side: not null, Food: { } food } && !IsOurs(match, beast) ? rules.Foods.ToList().IndexOf(food) : rules.Foods.Count;

    private static LeadBeasts? RulesOf(MatchController match) => match.LastView?.Events?.Current is { IsOpen: true } current ? MatchConfig.FindMapEvent(current.Event)?.Contest?.ToRecord() as LeadBeasts : null;
}

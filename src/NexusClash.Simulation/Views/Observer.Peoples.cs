using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;

namespace NexusClash.Simulation.Views;

/// <summary>Neutral peoples as a viewer knows them.</summary>
public static partial class Observer
{
    private static ValueList<PeopleView> PeoplesOf(Match match, SideId? seat) => match.Peoples.Count == 0 ? [] : [.. match.Peoples.Select(people => PeopleOf(match, people, seat))];

    private static PeopleView PeopleOf(Match match, PeopleState people, SideId? seat) => new(
        people.Id,
        people.Event,
        people.Ground,
        people.Building,
        people.Flag,
        [.. MatchFormats.Sides(match.Settings.Format).Select(side => LikingOf(match, people, side, seat))],
        people.IsRobbed)
    {
        River = people.River is RiverBed river ? new RiverView(river.From, river.To, river.Width, match.IsRiverBack(people), people.RiverCameIn, ComingOf(match, people, seat)) : null,
    };

    private static LikingView LikingOf(Match match, PeopleState people, SideId side, SideId? seat)
    {
        PeopleTie tie = people.Of(side);
        bool isKnown = seat is not SideId player || match.Control.MayOrder(player, side);
        return new LikingView(
            side,
            tie.Liking,
            tie.AngryUntil == 0 ? 0 : SimMath.Max(1, tie.AngryUntil - match.WeatherCycle),
            [.. tie.Notes],
            isKnown ? [.. people.Record.Wishes.Select(wish => wish.ProgressOf(match, people, side))] : []);
    }

    /// <summary>When the river comes back is a secret of the match. Only the Side with the flag hears it, and that late; a Spectator, who might tell, doesn't.</summary>
    private static int ComingOf(Match match, PeopleState people, SideId? seat) =>
        seat is SideId player && people.Flag is SideId holder && match.Control.MayOrder(player, holder)
        && people.Gift<KnowRiver>() is KnowRiver known && people.RiverCycle > 0 && people.RiverCycle <= match.WeatherCycle + known.Cycles
            ? people.RiverCycle
            : 0;
}

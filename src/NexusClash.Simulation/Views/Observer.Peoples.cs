using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Peoples.Gifts;
using NexusClash.Simulation.Peoples.Wishes;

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
        Foreseen = HasFlag(match, people, seat) && !match.NobodyComes ? people.Foreseen : null,
        Envoy = people.Envoy is Envoy envoy ? new EnvoyView(envoy.Side, envoy.Unit, envoy.Good, envoy.Amount, envoy.FavoursLeft) : null,
        Favours = [.. people.Favours.Select(favour => new FavourView(favour.Kind, favour.For, favour.Against == SideId.Neutral ? null : favour.Against, favour.Until + 1 - match.WeatherCycle))],
        Court = people.Court is Court court ? CourtOf(match, people, court, seat) : null,
        Truce = people.Valley is Valley valley && people.Gift<StandBetween>() != null
            ? new TruceView(people.Flag != null && !valley.HasStood && !match.NobodyComes, valley.ComesAt > 0 ? valley.Place : null, SecondsUntil(match, valley.ComesAt), SecondsUntil(match, valley.LeavesAt))
            : null,
        Stage = people.Stage is Stage stage && people.Record.WishOf<FillHouse>() is FillHouse house ? StageOf(match, stage, house, seat) : null,
        River = people.River is RiverBed river ? new RiverView(river.From, river.To, river.Width, match.IsRiverBack(people), people.RiverCameIn, ComingOf(match, people, seat)) : null,
    };

    private static StageView StageOf(Match match, Stage stage, FillHouse house, SideId? seat)
    {
        bool isKnown = stage.Host is SideId host && (seat is not SideId player || match.Control.MayOrder(player, host));
        return new StageView(
            stage.Host,
            stage.Last,
            isKnown ? stage.Crowd : 0,
            isKnown ? match.CrowdWanted(house, stage.Host!.Value) : 0,
            stage.IsShow,
            stage.WasFull,
            stage.Host == null ? 0 : SimMath.Max(1, stage.Since + house.StaysCycles - match.WeatherCycle));
    }

    private static CourtView CourtOf(Match match, PeopleState people, Court court, SideId? seat)
    {
        bool isOwn(SideId side) => seat is not SideId player || match.Control.MayOrder(player, side);
        return new CourtView(
            seat is SideId viewer ? [.. court.OpenTo(match, viewer)] : [.. court.Offences],
            [.. court.Cases.Where(each => isOwn(each.By) || isOwn(each.Offence.By)).Select(each => new CaseView(each, SimMath.Max(1, each.Cycle + court.WaitOf(match, people, each.By) - match.WeatherCycle)))],
            [.. court.Debts.Where(debt => isOwn(debt.From) || isOwn(debt.To))]);
    }

    private static LikingView LikingOf(Match match, PeopleState people, SideId side, SideId? seat)
    {
        PeopleTie tie = people.Of(side);
        bool isKnown = seat is not SideId player || match.Control.MayOrder(player, side);
        return new LikingView(
            side,
            tie.Liking,
            tie.AngryUntil == 0 ? 0 : SimMath.Max(1, tie.AngryUntil - match.WeatherCycle),
            [.. tie.Notes],
            isKnown ? [.. people.Record.Wishes.Select(wish => wish.ProgressOf(match, people, side))] : [])
        {
            LastGift = tie.LastGift,
        };
    }

    /// <summary>True for a player who gives Orders for the Side with the flag.</summary>
    private static bool HasFlag(Match match, PeopleState people, SideId? seat) => seat is SideId player && people.Flag is SideId holder && match.Control.MayOrder(player, holder);

    /// <summary>When the river comes back is a secret of the match. Only the Side with the flag hears it, and that late; a Spectator, who might tell, doesn't.</summary>
    private static int ComingOf(Match match, PeopleState people, SideId? seat) =>
        HasFlag(match, people, seat) && match.GiftFrom<KnowRiver>(people) is KnowRiver known && people.RiverCycle > 0 && people.RiverCycle <= match.WeatherCycle + known.Cycles
            ? people.RiverCycle
            : 0;
}

using System.Linq;
using NexusClash.Match;
using NexusClash.Peoples;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Peoples;
using NexusClash.Ui.Hud.Shocks;

namespace NexusClash.Ui.Hud.Hints;

/// <summary>The hints about Map events, neutral peoples, their envoys and Renown.</summary>
public sealed partial class FirstMatchHints
{
    public const string Rumour = "rumour";
    public const string EventCall = "event_call";
    public const string Neighbours = "neighbours";
    public const string Envoy = "envoy";
    public const string Renown = "renown";

    /// <summary>How near one of the player's own has to come to a settlement to meet who lives there, in metres.</summary>
    private const float MeetingDistance = 16f;

    private void FollowMapEvents(MatchView view)
    {
        if (view.Events is not MapEventsView events || _match!.ControlledSeat is not SideId player)
        {
            return;
        }

        if (events.Current is { IsOpen: false } coming && IsNew(Rumour))
        {
            Explain(Rumour, "The first Rumour",
                $"Something is about to happen{(coming.Grounds.Count > 0 ? ", and the Minimap shows where" : string.Empty)}: {MatchConfig.GetMapEventDisplayName(coming.Event)} begins in {ShockText.Clock(coming.SecondsLeft)}. Time to send a few Workers or to load what it may want. The Events panel {KeyText.Of(GameActions.ToggleEvents)} says the rest once the horn sounds. Whoever won the last event hears no Rumour of the next.", HudPanelTable.Events);
        }

        if (events.Open is { } open && (int)player < open.Renown.Count && open.Renown[(int)player] > 0 && PeoplesOf(_match)?.Victory is RenownVictoryRecord victory && IsNew(Renown))
        {
            Explain(Renown, "Your first Renown",
                $"Map events bring it, and so does the flag of a people, for as long as it flies for you. Whoever has {victory.Renown} and more than every rival for {PeopleText.Cycles(victory.Cycles)} wins the match. The Peoples panel {KeyText.Of(GameActions.TogglePeoples)} shows how much everybody has.", HudPanelTable.Peoples);
        }

        if (view.Peoples.Count > 0 && IsNew(Neighbours) && view.Peoples.FirstOrDefault(people => IsMetBy(view, events, people, player)) is PeopleView met)
        {
            ExplainNeighbours(met);
        }
    }

    private void HearMapEvent(TickEvent news)
    {
        if (news is MapEventTurned { IsOver: false } turned && _match!.ControlledSeat != null)
        {
            Explain(EventCall, "The first Map event",
                $"{MatchConfig.GetMapEventDisplayName(turned.Event)} is open to everybody. The Events panel {KeyText.Of(GameActions.ToggleEvents)} says what to do, what you get, what happens if nobody does it, and how long there is. You don't have to take part, but look at what a rival would win. Below it stands what else can come in this match.", HudPanelTable.Events);
        }
    }

    private void HearNeighbours(PeopleTurned news)
    {
        if (_match!.ControlledSeat is not SideId player)
        {
            return;
        }

        if (news.News is PeopleNews.EnvoyCame or PeopleNews.EnvoyOutdone or PeopleNews.EnvoyRefused)
        {
            string people = MatchConfig.GetPeopleDisplayName(news.People);
            Explain(Envoy, "The first envoy", news.Side == player && news.News == PeopleNews.EnvoyCame
                ? $"Yours stays with {people} now and speaks for you. Ask one favour in the Peoples panel {KeyText.Of(GameActions.TogglePeoples)}. A rival who brings a richer gift sends your envoy home, and so does an attack of yours."
                : $"An envoy of {(news.Side == player ? "yours" : SideNames.Of(news.Side))} went to {people}. Only one can stay there, the one with the richest gift, and it asks favours for its Side. The Peoples panel {KeyText.Of(GameActions.TogglePeoples)} says what was brought and what it takes to outdo it.", HudPanelTable.Peoples);
        }
        else if (news.News == PeopleNews.FlagRaised && _match.LastView?.Peoples.FirstOrDefault(people => people.People == news.People) is PeopleView people)
        {
            ExplainNeighbours(people);
        }
    }

    private void ExplainNeighbours(PeopleView people)
    {
        if (PeoplesOf(_match!) is PeoplesRecord rules)
        {
            Explain(Neighbours, "The first neighbours",
                $"{MatchConfig.GetPeopleDisplayName(people.People)}: they were here before anybody, and they are nobody's. Do all they want in a Weather cycle and they like you more. From {rules.FlagLiking} on they fly the flag of the Side they like best, which brings {rules.FlagRenown} Renown and what they give. The Peoples panel {KeyText.Of(GameActions.TogglePeoples)} says what they want. Attack them, and they remember it for {PeopleText.Cycles(rules.GrudgeCycles)}.", HudPanelTable.Peoples);
        }
    }

    private static bool IsMetBy(MatchView view, MapEventsView events, PeopleView people, SideId player)
    {
        System.Numerics.Vector3 home = events.Grounds[people.Ground].Position;
        return view.Units.Any(unit => unit.Side == player && System.Numerics.Vector3.DistanceSquared(unit.Position, home) < MeetingDistance * MeetingDistance);
    }

    private static PeoplesRecord? PeoplesOf(MatchController match) => match.Definitions?.ModeOrDefault(match.Config.Mode).Events?.Peoples;
}

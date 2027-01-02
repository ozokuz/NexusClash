using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Views;
using NexusClash.World.Environments;
using NexusClash.Ui.Hud.Glades;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Trade;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Notices;

/// <summary>What goes on on the Map: Map events, Glades, and what other Sides offer.</summary>
public sealed partial class MatchNotices
{
    /// <summary>For how long it is said that an event is over, as long as its card tells how it ended.</summary>
    private const float EventOverSeconds = 15f;

    private static IEnumerable<Notice> Events(MatchView view, SideId? reader)
    {
        if (view.Events?.Current is MapEventView current)
        {
            string name = MatchConfig.GetMapEventDisplayName(current.Event);
            // One that stays open says so in its card, and has no time to show.
            bool runs = !current.IsOpen || current.SecondsLeft > 0f;
            yield return new Notice($"event {current.Id} {current.IsOpen}", HudPanelTable.Events, current.IsOpen ? $"Event: {name}" : $"Rumour: {name}")
            {
                Icon = MatchConfig.FindMapEvent(current.Event)?.Icon,
                SecondsLeft = runs ? current.SecondsLeft : null,
                IsComing = !current.IsOpen,
                IsDeadline = runs,
                CanAct = reader != null && current.IsOpen,
            };
        }
        else if (view.Events?.Last is MapEventEnd last && TickRate.SecondsOf(view.Tick - last.ClosedAt) < EventOverSeconds)
        {
            yield return new Notice($"event over {last.ClosedAt}", HudPanelTable.Events, $"Over: {MatchConfig.GetMapEventDisplayName(last.Event)}") { Icon = MatchConfig.FindMapEvent(last.Event)?.Icon };
        }
    }

    /// <summary>What falls next, and how much more. It can be kept away from, and those who are there first have it.</summary>
    private static IEnumerable<Notice> Falls(MatchController match, MatchView view, SideId? reader)
    {
        // What moves does so all through the Storm, and its rings show where.
        FillDefinition? moves = match.Config.PlayedMovingFill;
        if (moves != null && view.ComingDeposits.Where(coming => coming.Fill.Value == moves.Id).Min(coming => coming.SecondsLeft) is float seconds)
        {
            yield return new Notice("moves", null, $"{moves.DisplayName} move soon") { SecondsLeft = seconds, IsComing = true, CanAct = reader != null };
        }

        ComingDepositView[] falling = [.. view.ComingDeposits.Where(coming => coming.SecondsLeft != null && coming.Fill.Value != moves?.Id).OrderBy(coming => coming.SecondsLeft)];
        if (falling.Length == 0)
        {
            yield break;
        }

        string more = falling.Length == 1 ? string.Empty : $", then {falling.Length - 1} more";
        yield return new Notice($"falls {falling[0].Id}", null, $"Falls soon: {match.Config.FindFill(falling[0].Fill)?.DisplayName}{more}")
        {
            SecondsLeft = falling[0].SecondsLeft,
            IsComing = true,
            CanAct = reader != null,
            Target = new NoticeTarget.Place(falling[0].Place.ToGodot()),
        };
    }

    private static IEnumerable<Notice> Glades(MatchController match, MatchView view, SideId? reader)
    {
        if (view.Glades is not GladesView glades || match.Config.GladesPlayed == null)
        {
            yield break;
        }

        foreach (GladeView glade in glades.All.Where(glade => glade.Content is not { IsOver: true }))
        {
            // What it hides behind is in the panel: the line has no room for it.
            string title = glade.Content == null ? "a Glade" : GladeText.Title(glade, match.Config);
            if (glade.Call is GladeCallView call)
            {
                SurveyPartyView? own = call.Parties.Where(party => party.Side == reader).Select(party => (SurveyPartyView?)party).FirstOrDefault();
                (string stage, string text, float seconds) = own?.TurnSeconds is float turn ? ("turn", $"Choose now: {title}", turn)
                    : call.SecondsToCall > 0f ? ("soon", glade.Content == null ? "A Glade is called next" : $"Called next: {title}", call.SecondsToCall)
                    : ("called", own == null ? glade.Content == null ? "Send a party to a Glade" : $"Send a party: {title}" : $"Your party: {title}", call.SecondsLeft);
                if (seconds > 0f)
                {
                    yield return new Notice($"glade {glade.Id} {stage}", HudPanelTable.Glades, reader == null && stage == "called" ? $"Called: {title}" : text)
                    {
                        SecondsLeft = seconds,
                        IsComing = stage == "soon",
                        IsDeadline = true,
                        CanAct = reader != null && (stage == "turn" || (stage == "called" && own == null)),
                        Target = new NoticeTarget.Glade(glade.Id),
                    };
                }
            }
            else if (glade.Content?.SecondsLeft is float left)
            {
                yield return new Notice($"glade {glade.Id} clock", HudPanelTable.Glades, GladeText.Title(glade, match.Config)) { SecondsLeft = left, IsDeadline = true, CanAct = reader != null, Target = new NoticeTarget.Glade(glade.Id) };
            }
        }
    }

    private static MapEventView? EventOf(EntityId asker, MatchView view) => new[] { view.Events?.Current, view.Events?.LeftOpen }.FirstOrDefault(each => each?.Id == asker);

    private static IEnumerable<Notice> Offers(MatchController match, MatchView view, SideId? reader)
    {
        foreach (OfferCardView offer in view.Sides.Where(side => reader == null || side.Side == reader).SelectMany(side => side.Offers?.Open.Where(offer => offer.Terms.To == side.Side) ?? []))
        {
            // The panel shows a Spectator the offers that each Side makes, so none of an event's.
            if (reader == null && offer.From == null)
            {
                continue;
            }

            yield return new Notice($"offer {offer.Id}", HudPanelTable.Trade, reader == null && offer.From is SideId from ? $"{SideNames.Of(from)} makes {SideNames.Of(offer.Terms.To)} an offer" : OffersText.Title(offer, view))
            {
                Icon = offer.Terms.Gives.Concat(offer.Terms.Asks).Select(item => item.Good is DefinitionId good ? match.Config.GetGoodDefinition(good)?.Icon : null).FirstOrDefault(icon => icon != null)
                    ?? ((OfferTerms.HelpIn(offer.Terms.Asks) ?? OfferTerms.HelpIn(offer.Terms.Gives)) is EntityId asker && EventOf(asker, view) is MapEventView asking ? MatchConfig.FindMapEvent(asking.Event)?.Icon : null),
                SecondsLeft = offer.SecondsLeft,
                IsDeadline = true,
                CanAct = reader != null,
                Target = offer.From is SideId partner ? new NoticeTarget.Partner(partner) : null,
            };
        }
    }
}

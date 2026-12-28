using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Hud.Mood;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Hud.Reasons;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Trade;
using NexusClash.Ui.Hud.Weather;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Notices;

/// <summary>What a colony worries about: Storms, air, what stands still, votes, Walkouts and deals that wait. What costs lives is urgent.</summary>
public sealed partial class MatchNotices
{
    /// <summary>People need this long to get inside or to be told to stay, so a Storm and a Walkout are loud earlier than other deadlines.</summary>
    private const float PeopleLoudSeconds = 30f;

    private static IEnumerable<Notice> Weather(MatchController match, MatchView view, SideId? reader)
    {
        if (view.Weather is not { Phase: not WeatherPhase.Calm } weather)
        {
            yield break;
        }

        bool isHere = weather.Phase == WeatherPhase.Storm;
        string name = match.Config.PlayedEnvironment.Storm?.NameOf(weather.Number) ?? "Storm";
        SideShelterView? shelter = reader is SideId side ? view.SideOf(side)?.Shelter : null;
        int outside = shelter == null ? 0 : Math.Max(0, shelter.Outside - StormBoard.CoveredIn(match, view, reader!.Value));
        yield return new Notice($"storm {weather.Number} {weather.Phase}", HudPanelTable.Weather, outside > 0 ? $"{name}: {MoodText.People(outside)} outside" : name)
        {
            SecondsLeft = weather.SecondsLeft,
            IsComing = !isHere,
            IsDeadline = !isHere,
            CanAct = shelter != null,
            LoudSeconds = PeopleLoudSeconds,
            IsUrgent = isHere && outside > 0,
        };
    }

    /// <summary>One line for all who lose HP for want of air, or will before they are back; it goes to one of them.</summary>
    private static IEnumerable<Notice> Air(MatchController match, MatchView view)
    {
        UnitView[] choking = [.. view.Units.Where(unit => match.Controls(unit.Side) && unit.Detail?.Air is AirView air && AirText.IsDeadly(air)).OrderBy(unit => unit.Detail!.Air!.SecondsLeft)];
        if (choking.Length > 0)
        {
            bool isEmpty = choking[0].Detail!.Air!.IsEmpty;
            yield return new Notice("air", null, $"{MoodText.People(choking.Length)}: {(isEmpty ? "no air left" : "air runs out")}") { IsUrgent = true, Place = choking[0].Position.ToGodot() };
        }
    }

    /// <summary>The cause that stops the most; the panel has them all.</summary>
    private static IEnumerable<Notice> Standstills(MatchController match, MatchView view)
    {
        IReadOnlyList<Alarm> alarms = Alarm.Of(view);
        if (alarms.Count > 0 && view.TryGetBuilding(alarms[0].Stopped[0], out BuildingView stopped))
        {
            ReasonStep cause = alarms[0].Cause;
            yield return new Notice($"alarm {cause.Kind} {cause.At} {cause.Other} {cause.Good} {cause.Place}", HudPanelTable.Standstills, ReasonText.Of(alarms[0], view, match.Config))
            {
                Building = stopped.Id,
                Place = stopped.Position.ToGodot(),
            };
        }
    }

    private static IEnumerable<Notice> Votes(MatchController match, MatchView view, SideId? reader)
    {
        if (view.Assembly is { Open: MotionView motion } assembly)
        {
            yield return new Notice($"vote {motion.By} {motion.Law} {motion.Named}", HudPanelTable.Trade, $"Vote: {LawText.NameOf(motion, match.Config)}")
            {
                SecondsLeft = motion.SecondsLeft,
                IsDeadline = true,
                CanAct = reader != null && assembly.Votes.All(vote => vote.Side != reader),
            };
        }
    }

    private static IEnumerable<Notice> Walkouts(MatchController match, MatchView view, SideId? reader)
    {
        foreach (SideView side in view.Sides.Where(side => reader == null || side.Side == reader))
        {
            if (side.Mood?.Wish is WishView wish)
            {
                string who = reader == null ? $"{SideNames.Of(side.Side)}: " : string.Empty;
                string wanted = wish.Good is DefinitionId good ? $", want {(wish.IsPromised ? $"{wish.Brought} of " : string.Empty)}{wish.Amount} {match.Config.Goods.GetDisplayName(good)}" : string.Empty;
                yield return new Notice($"walkout {side.Side}", HudPanelTable.Mood, $"{who}{MoodText.People(wish.People)} walked out{wanted}")
                {
                    Icon = wish.Good is DefinitionId icon ? match.Config.GetGoodDefinition(icon)?.Icon : null,
                    SecondsLeft = wish.SecondsLeft,
                    IsDeadline = true,
                    CanAct = reader != null && wish.Good != null,
                    LoudSeconds = PeopleLoudSeconds,
                };
            }
        }
    }

    private static IEnumerable<Notice> WaitingDeals(MatchController match, MatchView view, SideId? reader)
    {
        foreach ((DealView deal, string what) in reader is SideId side ? OffersText.WaitingFor(side, match, view) : [])
        {
            yield return new Notice($"deal {deal.Id}", HudPanelTable.Trade, $"Deal with {SideNames.Of(deal.Other)}: {what}") { SecondsLeft = deal.SecondsLeft, IsDeadline = true, CanAct = true, Partner = deal.Other };
        }
    }
}

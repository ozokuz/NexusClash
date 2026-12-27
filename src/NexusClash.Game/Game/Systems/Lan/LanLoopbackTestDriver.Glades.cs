using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "glades" two-process scenario: Long Combined with Glades and only those Map events in which Goods count. The Guest cuts its way into a Glade it knows nothing of but the stones, and answers it from a Camp.
/// Then it hears a Rumour, and brings Goods to the event. The Host stages Goods and Weather, or it would take many minutes. Host and Guest each write down what the Guest may know of Glades and events in every tick,
/// and <c>tools/run_lan_loopback.py</c> compares the two.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private const int GladeMapSeed = 4242;

    /// <summary>With this seed the first event is <see cref="_fair"/>.</summary>
    private const int FairEventSeed = 5;

    private const int GladeWorkers = 6;
    private const int GoodsForFair = 10;

    /// <summary>What isn't done by then never is.</summary>
    private const float MostSecondsAStep = 30f;

    private static readonly DefinitionId _gladeContent = new("warm_stove");
    private static readonly DefinitionId _colonist = new("human_worker");
    private static readonly DefinitionId _fair = new("truce_fair");

    private EntityId _glade;
    private bool _heardRumour;
    private string _wildsDone = string.Empty;

    /// <summary>All that the Guest knows of Glades and events, in one line.</summary>
    private static string WildsAccountOf(MatchView view)
    {
        IEnumerable<string> glades = view.Glades!.All.Select(glade =>
            $"{glade.Id.Value}: {glade.Danger}, {glade.Sign}, {glade.Gone.Count} gone, open {glade.IsOpen}, camps [{string.Join(' ', glade.Camps.Select(camp => $"{camp.Side} {camp.Choice} {camp.FilledPerMille} {camp.Crew}"))}], {ContentOf(glade)}");
        MapEventsView events = view.Events!;
        return string.Create(CultureInfo.InvariantCulture,
            $"{string.Join(" | ", glades)} | can come [{string.Join(' ', events.Deck)}], now {events.Current?.Event} {events.Current?.SecondsLeft:0.0} open {events.Current?.IsOpen} {SidesOf(events.Current?.Contest)}, last {events.Last?.Event} {SharesOf(events.Last)}, seed {events.EventSeed}");

        static string ContentOf(GladeView glade) => glade.Content is not { } content ? "nobody knows what is inside"
            : $"{content.Id} [{string.Join(' ', content.Choices.Select(choice => $"{choice.Id} {choice.Blocked}"))}] answered [{string.Join(' ', content.Answers.Select(answer => $"{answer.Side} {answer.Choice}"))}]";

        static string SidesOf(ContestView? contest) => contest is FieldView field ? string.Join(' ', field.Sides.Select(side => $"{side.Side} {side.Score} {side.Said}")) : string.Empty;

        static string SharesOf(MapEventEnd? end) => end == null ? string.Empty : string.Join(' ', end.Sides.Select(share => $"{share.Side} {share.Rank} {share.Score} {share.Renown}"));
    }

    private void TickGladesHost()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        if (_step == 0 && title != null)
        {
            HostGlades(title);
            AdvanceStep(1);
            return;
        }

        if (_step == 9)
        {
            // The Guest leaves once it has seen the end of the event, and the match with it.
            if (_stepElapsed > 5f)
            {
                Pass(_wildsDone);
            }

            return;
        }

        if ((_step == 1 && TryStartFromMatchSetup()) || RunningLongCombined() is not { Simulation: { } simulation } match)
        {
            return;
        }

        MatchView guest = Observer.Observe(simulation, Viewer.Of(SideId.Orange));
        if (_stepElapsed > MostSecondsAStep)
        {
            Fail($"Nothing came of step {_step} in {guest.Weather?.Phase} {guest.Weather?.Number} with {guest.Weather?.SecondsLeft:0} s left, over {simulation.Outcome.IsOver}: {WildsAccountOf(guest)}; the Guest's people: {string.Join(", ", guest.Units.Where(unit => unit.Side == SideId.Orange).Select(unit => $"{unit.Definition} at {unit.Position:0} does {unit.Detail?.Activity.Kind}"))}.");
            return;
        }

        if (_step == 1)
        {
            StageGlade(match, guest);
            match.TickCompleted += running =>
            {
                // Before the tick is written down and sent: staged between two ticks, the Guest could be sent another state of a tick than the Host wrote down.
                StageWilds(running, running.Simulation!);
                _accounts[running.Simulation!.Tick] = WildsAccountOf(Observer.Observe(running.Simulation, Viewer.Of(SideId.Orange)));
            };
            AdvanceStep(2);
        }
    }

    /// <summary>Stages what comes next at the end of a tick. <see cref="MatchStaging.SetWeather"/> would run another tick inside it.</summary>
    private void StageWilds(MatchController match, Simulation.Matches.Match simulation)
    {
        MatchView guest = Observer.Observe(simulation, Viewer.Of(SideId.Orange));
        GladeView? glade = guest.Glades!.Find(_glade);
        MapEventView? now = guest.Events!.Current;
        if (_step == 2 && glade is { Lanes.Count: > 0 } && _stepElapsed > 5f)
        {
            // However many cut, a Glade takes two minutes to open.
            GD.Print("[LanLoopback:Host] The Guest cuts its lane. Clearing the rest of the Cover.");
            simulation.StageOpenGlade(_glade, _gladeContent);
            MatchStaging.AddFinished(match, SideId.Orange, new DefinitionId("camp"), glade.Position.ToGodot() + new Vector3(0f, 0f, 2.6f));
            AdvanceStep(3);
        }
        else if (_step == 3 && glade!.Camps.FirstOrDefault(camp => camp.Side == SideId.Orange) is { Choice: { } choice } answering)
        {
            GD.Print($"[LanLoopback:Host] The Guest chose {choice}. Its Goods come by themselves.");
            MatchStaging.AddGoods(match, answering.Building, StoreRole.InTray, [.. glade.Content!.Choices.First(each => each.Id == choice).Price]);
            AdvanceStep(4);
        }
        else if (_step == 4 && glade!.Content!.Answers.Any(answer => answer.Side == SideId.Orange))
        {
            // The Rumour of the first event goes round soon after the first Storm broke, and its Call comes with the Calm after that.
            simulation.StageWeather(WeatherPhase.Omen, 2f, guest.Weather!.Number);
            AdvanceStep(5);
        }
        else if (_step == 5 && now != null)
        {
            simulation.StageWeather(WeatherPhase.Storm, 2f, guest.Weather!.Number);
            AdvanceStep(6);
        }
        else if (_step == 6 && now is { Contest: FieldView contest })
        {
            if (now.Event != _fair)
            {
                Fail($"The first event should be {_fair}, and is {now.Event}: look for another {nameof(FairEventSeed)}.");
                return;
            }

            StageFair(match, guest.Events.Grounds[now.Grounds[0]].Position.ToGodot(), contest.Parts.First(part => part.Good != null).Good!.Value);
            AdvanceStep(7);
        }
        else if (_step == 7 && now?.Contest is FieldView { Sides: var sides } && sides.Any(side => side.Side == SideId.Orange && side.Score > 0))
        {
            GD.Print("[LanLoopback:Host] The Guest sold something. The Omen ends the event.");
            simulation.StageWeather(WeatherPhase.Omen, 60f, guest.Weather!.Number);
            AdvanceStep(8);
        }
        else if (_step == 8 && guest.Events.Last is { } last)
        {
            _wildsDone = $"Host saw the Guest answer a Glade and come {last.Sides.First(share => share.Side == SideId.Orange).Rank}. of {last.Sides.Count} at {last.Event}, in {_accounts.Count} ticks.";
            AdvanceStep(9);
        }
    }

    private void HostGlades(TitleScreenController title)
    {
        DefinitionId elarans = new("elarans");
        HostLongCombined(title, elarans, elarans);
        MatchSettings settings = title.MatchSetup.Settings;
        MapEventSettings events = Enum.GetValues<MapEventKind>().Where(kind => kind != MapEventKind.Goods).Aggregate(settings.Economy.Events, (left, kind) => left.WithKind(kind, comes: false));
        title.MatchSetup.PlayUnlisted(settings with { MapSeed = GladeMapSeed, GladeDangers = GladeDangers.OnlyQuiet, Economy = settings.Economy with { Events = events } });
        SceneRoutes.EventSeed = FairEventSeed;
    }

    /// <summary>Workers of the Guest's at the edge of the Glade nearest to its HQ.</summary>
    private void StageGlade(MatchController match, MatchView guest)
    {
        MatchStaging.SetWeather(match, WeatherPhase.Calm, 300f);
        GladeView glade = NearestToGuest(match, guest);
        _glade = glade.Id;
        Vector3 edge = EdgeToGuest(match, glade);
        for (int i = 0; i < GladeWorkers; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Orange, _colonist, edge + new Vector3((i % 3) - 1f, 0f, i / 3));
        }

        GD.Print("[LanLoopback:Host] Staged Workers of the Guest's at a Glade.");
    }

    private static GladeView NearestToGuest(MatchController match, MatchView view) => view.Glades!.All.MinBy(glade => glade.Position.ToGodot().DistanceSquaredTo(match.OrangeHq!.GlobalPosition))!;

    private static Vector3 EdgeToGuest(MatchController match, GladeView glade)
    {
        Vector3 middle = glade.Position.ToGodot();
        return middle + (((match.OrangeHq!.GlobalPosition - middle) with { Y = 0f }).Normalized() * ((glade.Size.X * 0.5f) + 2f));
    }

    /// <summary>A Depot of the Guest's with <paramref name="good"/> near the fair, and people to carry it over.</summary>
    private static void StageFair(MatchController match, Vector3 place, DefinitionId good)
    {
        Vector3 home = ((match.OrangeHq!.GlobalPosition - place) with { Y = 0f }).Normalized();
        EntityId depot = MatchStaging.AddFinished(match, SideId.Orange, _depot, (place + (home * 16f)).Round());
        MatchStaging.AddGoods(match, depot, StoreRole.Depot, [new GoodAmount(good, GoodsForFair)]);
        for (int i = 0; i < 3; i++)
        {
            MatchStaging.SpawnUnit(match, SideId.Orange, _colonist, place + (home * 9f) + new Vector3(i, 0f, 0f));
        }
    }

    private void TickGladesGuest()
    {
        if (_step == 0)
        {
            JoinHostFromTitle();
            return;
        }

        if (RunningLongCombined() is not { LanSync.SnapshotsReceived: > 0 } match || match.LastView is not { Glades: { } glades, Events: { } events } view)
        {
            return;
        }

        _accounts[view.Tick] = WildsAccountOf(view);
        GladeView? glade = _glade.IsNone ? null : glades.Find(_glade);
        UnitView[] workers = [.. view.Units.Where(unit => unit.Side == SideId.Orange && unit.Definition == _colonist)];
        if (match.Config.GladeDangers != GladeDangers.OnlyQuiet || events.Deck.Any(id => match.Definitions!.ModeOrDefault(match.Config.Mode).Events!.Catalogue.First(each => each.Id == id).Kind != MapEventKind.Goods))
        {
            Fail($"The Guest doesn't play with the Host's Glades and kinds of event: {match.Config.GladeDangers}, {string.Join(' ', events.Deck)}.");
        }
        else if (_step == 1 && workers.Length > GladeWorkers)
        {
            glade = NearestToGuest(match, view);
            _glade = glade.Id;
            Vector3 edge = EdgeToGuest(match, glade);
            match.Submit(MatchOrder.OpenGlade(SideId.Orange, [.. workers.OrderBy(unit => unit.Position.ToGodot().DistanceSquaredTo(edge)).Take(GladeWorkers).Select(unit => unit.Id)], glade.Id, edge.ToNumerics()), MustDo("open the Glade"));
            AdvanceStep(2);
        }
        else if (_step == 2 && glade is { IsOpen: false } && (glade.Content != null || (glade.Danger is { } danger && danger != GladeDanger.Quiet)))
        {
            Fail($"The Guest knows too much of a closed Glade: {WildsAccountOf(view)}.");
        }
        else if (_step == 2 && view.Buildings.FirstOrDefault(building => building.Side == SideId.Orange && building.Definition.Value == "camp") is { } camp && glade is { Danger: not null, Content.Choices: var choices })
        {
            EntityId[] crew = [.. workers.OrderBy(unit => System.Numerics.Vector3.DistanceSquared(unit.Position, camp.Position)).Take(4).Select(unit => unit.Id)];
            match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, SideId.Orange, crew, camp.Id), MustDo("send a crew into the Camp"));
            match.Submit(MatchOrder.ChooseInGlade(SideId.Orange, camp.Id, choices.First(choice => choice.Blocked == OrderRejection.None).Id), MustDo("choose in the Glade"));
            AdvanceStep(3);
        }
        else if (_step == 3 && glade?.Content?.Answers.Any(answer => answer.Side == SideId.Orange) == true)
        {
            GD.Print("[LanLoopback:Guest] Answered the Glade.");
            AdvanceStep(4);
        }
        else if (_step == 4 && events.Current is { IsOpen: false })
        {
            _heardRumour = true;
        }
        else if (_step == 4 && events.Current is { Contest: FieldView contest } open && _heardRumour)
        {
            Vector3 place = events.Grounds[open.Grounds[0]].Position.ToGodot();
            EntityId[] near = [.. workers.Where(unit => unit.Position.ToGodot().DistanceTo(place) < 13f).Select(unit => unit.Id)];
            if (near.Length < 3)
            {
                return;
            }

            match.Submit(MatchOrder.DeliverToEvent(SideId.Orange, near, open.Id, contest.Parts.First(part => part.Good != null).Good!.Value), MustDo("bring Goods to the event"));
            AdvanceStep(5);
        }
        else if (_step == 5 && events.Last is { } last)
        {
            if (!last.Sides.Any(share => share.Side == SideId.Orange && share.Score > 0) || events.EventSeed != null)
            {
                Fail($"The Guest took part, and only the end of the match may tell the seed: {WildsAccountOf(view)}.");
                return;
            }

            Pass($"Guest answered a Glade it knew only the stones of, heard the Rumour of {last.Event} and sold Goods there.");
        }
    }
}

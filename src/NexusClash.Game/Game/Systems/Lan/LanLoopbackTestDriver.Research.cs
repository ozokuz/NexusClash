using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;
using NexusClash.Ui.Screens.Title;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "research" two-process scenario: Long Combined on open ground, with a Study Hall and its crew for each Side. The Guest studies, hears of its Breakthrough and pays less, goes one way
/// at a fork and is refused the other. Of the Host it hears how much it learns, and only what everybody hears by name. Host and Guest each write down what the Guest may know in every tick,
/// and <c>tools/run_lan_loopback.py</c> compares the two.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private const int DeedBuildings = 4;

    private static readonly DefinitionId _firstStudy = new("swing_crews");
    private static readonly DefinitionId _brokenThrough = new("standard_patterns");
    private static readonly DefinitionId _wayTaken = new("wind_and_water");
    private static readonly DefinitionId _wayClosed = new("boiler_houses");
    private static readonly DefinitionId _keptQuiet = new("rough_tracks");
    private static readonly DefinitionId _cried = new("rush_order");

    private readonly List<TickEvent> _researchNews = [];

    private EntityId _guestHall;
    private EntityId _hostHall;

    /// <summary>All that the Guest knows of both Sides' research, in one line.</summary>
    private static string ResearchAccountOf(MatchController match, MatchView view) => string.Join(" | ", view.Sides.Where(side => side.Research != null).OrderBy(side => side.Side).Select(side =>
    {
        ResearchView research = side.Research!;
        ResearchTree tree = match.TreeOf(side.Side)!;
        string told = $"{side.Side}: {string.Join(' ', research.Totals)}, heard {Names(research.Heard)}, seen {Names(research.Seen)}";
        return research.Notes is not { } notes ? $"{told}, no notes"
            : $"{told}, knows {Names(notes.Known)}, broken {Names(notes.Broken)}, closed {Names(notes.OutOfReach)}, prices {string.Join(' ', notes.Notes.Select(note => $"{tree[note.Technology].Id}={note.Price}"))}, "
                + $"studies {string.Join(' ', notes.Studies.Select(study => string.Create(CultureInfo.InvariantCulture, $"{tree[study.Technology].Id}={study.Knowledge:0.0}+{study.PerMinute:0.0}")))}";

        string Names(TechnologySet set) => $"[{string.Join(' ', tree.Technologies.Where((_, number) => set.Contains(number)).Select(technology => technology.Id))}]";
    }));

    private void TickResearchHost()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        if (_step == 0 && title != null)
        {
            // Clankers would need no crew.
            HostLongCombined(title, new DefinitionId("elarans"), new DefinitionId("elarans"));
            AdvanceStep(1);
        }
        else if (_step == 1 && !TryStartFromMatchSetup() && RunningLongCombined() is { } match)
        {
            StageHalls(match);
            match.TickCompleted += WriteResearch;
            AdvanceStep(2);
        }
        else if (_step == 6 && _stepElapsed > 5f)
        {
            Pass($"Host learned two technologies beside a Guest that went one way at a fork, in {_accounts.Count} ticks.");
        }

        void WriteResearch(MatchController running)
        {
            // Before the tick is written down and sent: staged between two ticks, the Guest could be sent another state of a tick than the Host wrote down.
            HurryStudies(running);
            _accounts[running.Simulation!.Tick] = ResearchAccountOf(running, Observer.Observe(running.Simulation, Viewer.Of(SideId.Orange)));
        }
    }

    private void HurryStudies(MatchController match)
    {
        if (_step == 2 && HurryStudy(match, SideId.Orange, _guestHall, _firstStudy))
        {
            GD.Print("[LanLoopback:Host] The Guest studies. Staging the deed of its Breakthrough.");
            for (int i = 0; i < DeedBuildings; i++)
            {
                MatchStaging.AddFinished(match, SideId.Orange, new DefinitionId("sawmill"), AtGuest(match, i * 7f, 25f));
            }

            AdvanceStep(3);
        }
        else if (_step == 3 && HurryStudy(match, SideId.Cyan, _hostHall, _keptQuiet))
        {
            AdvanceStep(4);
        }
        else if (_step == 4 && HurryStudy(match, SideId.Cyan, _hostHall, _cried))
        {
            AdvanceStep(5);
        }
        else if (_step == 5 && HurryStudy(match, SideId.Orange, _guestHall, _wayTaken))
        {
            AdvanceStep(6);
        }
    }

    /// <summary>A Study Hall with a crew for each Side: the Guest's in a Village, the Host's in a City that has nearly come to what everybody hears of.</summary>
    private void StageHalls(MatchController match)
    {
        MatchStaging.SetWeather(match, WeatherPhase.Calm, 300f);
        MatchStaging.SetTier(match, SideId.Orange, 1);
        MatchStaging.SetTier(match, SideId.Cyan, 3);
        Vector3 hq = match.PlayerHq!.GlobalPosition;
        _guestHall = StageHall(match, SideId.Orange, AtGuest(match, 14f, 14f));
        _hostHall = StageHall(match, SideId.Cyan, hq + new Vector3(hq.X < 0f ? 14f : -14f, 0f, hq.Z < 0f ? 14f : -14f));
        match.Simulation!.StageTechnologies(SideId.Cyan, new DefinitionId("waystations"), new DefinitionId("ration_cards"), new DefinitionId("common_store"));
        match.Submit(MatchOrder.Study(SideId.Cyan, _hostHall, _keptQuiet), MustDo("study first"));
        match.Submit(MatchOrder.QueueStudy(SideId.Cyan, _cried), MustDo("queue a study first"));
        GD.Print("[LanLoopback:Host] Staged a Study Hall for each Side.");
    }

    private EntityId StageHall(MatchController match, SideId side, Vector3 at)
    {
        MatchStaging.ClearGround(match, at, 9f);
        EntityId hall = MatchStaging.AddFinished(match, side, new DefinitionId("study_hall"), at);
        DefinitionId worker = match.Config!.UnitsOf(side).First(unit => unit.CanGather).DefinitionId;
        EntityId[] crew = [.. Enumerable.Range(0, 2).Select(i => MatchStaging.SpawnUnit(match, side, worker, at + new Vector3(i, 0f, at.Z < 0f ? 4f : -4f)))];
        match.Submit(MatchOrder.ForUnits(MatchOrderKind.Crew, side, crew, hall), MustDo("send a crew"));
        return hall;
    }

    /// <summary>Once <paramref name="side"/> has got somewhere with <paramref name="technology"/> by itself, gives it the Goods it takes and nearly all the Knowledge, which would take minutes. True when it has.</summary>
    private static bool HurryStudy(MatchController match, SideId side, EntityId hall, DefinitionId technology)
    {
        ResearchNotesView? notes = Observer.Observe(match.Simulation!, Viewer.Of(side)).SideOf(side)?.Research?.Notes;
        ResearchTree tree = match.TreeOf(side)!;
        if (tree.NumberOf(technology) is not int number || notes?.Studies.FirstOrDefault(study => study.IsOpen && study.Technology == number) is not { Knowledge: > 0f })
        {
            return false;
        }

        match.Simulation!.StageKnowledge(hall, notes.Of(tree, number).Price - 0.05f);
        MatchStaging.AddGoods(match, hall, StoreRole.InTray, tree[number].Goods);
        return true;
    }

    private System.Action<OrderOutcome> MustDo(string what) => outcome =>
    {
        if (!outcome.Succeeded)
        {
            Fail($"The {_role} could not {what}: {outcome.Rejection}.");
        }
    };

    private void TickResearchGuest()
    {
        if (_step == 0)
        {
            JoinHostFromTitle();
            return;
        }

        const SideId own = SideId.Orange;
        if (RunningLongCombined() is not { LanSync.SnapshotsReceived: > 0 } match || match.LastView is not { } view || view.SideOf(own)?.Research?.Notes is not { } notes
            || view.SideOf(SideId.Cyan)?.Research is not { } rival || match.TreeOf(own) is not { } tree)
        {
            return;
        }

        if (_heard != match)
        {
            _heard = match;
            match.ResearchNews += _researchNews.Add;
        }

        _accounts[view.Tick] = ResearchAccountOf(match, view);
        BuildingView? hall = view.Buildings.FirstOrDefault(building => building.Side == own && match.Definitions?.GetBuilding(building.Definition).Study != null);
        if (rival.Notes != null)
        {
            Fail("The Guest reads its rival's notes.");
        }
        else if (_step == 1 && hall != null)
        {
            match.Submit(MatchOrder.Study(own, hall.Id, _firstStudy), MustDo("study"));
            AdvanceStep(2);
        }
        else if (_step == 2 && notes.Known.Contains(tree.NumberOf(_firstStudy)!.Value) && Heard<BreakthroughMade>(made => made.Technology == _brokenThrough))
        {
            int broken = tree.NumberOf(_brokenThrough)!.Value;
            if (!notes.Broken.Contains(broken) || notes.Of(tree, broken).Price >= tree[broken].Knowledge || !Heard<TechnologyFinished>(finished => finished.Side == own && finished.Technology == _firstStudy))
            {
                Fail($"The Breakthrough should have made {_brokenThrough} cheaper: {ResearchAccountOf(match, view)}.");
                return;
            }

            GD.Print("[LanLoopback:Guest] Learned the first technology and heard of a Breakthrough. Going one way at the fork.");
            match.Submit(MatchOrder.Study(own, hall!.Id, _wayTaken), MustDo("study at the fork"));
            AdvanceStep(3);
        }
        else if (_step == 3 && notes.Known.Contains(tree.NumberOf(_wayTaken)!.Value))
        {
            if (!notes.OutOfReach.Contains(tree.NumberOf(_wayClosed)!.Value))
            {
                Fail($"The other way at the fork should be closed: {ResearchAccountOf(match, view)}.");
                return;
            }

            AdvanceStep(4);
            match.Submit(MatchOrder.Study(own, hall!.Id, _wayClosed), outcome =>
            {
                if (outcome.Rejection != OrderRejection.OtherWayTaken)
                {
                    Fail($"The Guest took the closed way of the fork: {outcome.Rejection}.");
                    return;
                }

                AdvanceStep(5);
            });
        }
        else if (_step == 5 && Heard<TechnologyFinished>(finished => finished.Side == SideId.Cyan && finished.Technology == _cried))
        {
            ResearchTree theirs = match.TreeOf(SideId.Cyan)!;
            bool wasTold = Heard<StudyBegan>(study => study.Side == SideId.Cyan && study.Technology == _cried && study.Position == default)
                && Heard<TechnologyFinished>(finished => finished is { Side: SideId.Cyan, Technology: null } && finished.Position == default && finished.Branch == theirs[theirs.NumberOf(_keptQuiet)!.Value].Branch);
            bool wasToldTooMuch = Heard<StudyBegan>(study => study.Side == SideId.Cyan && study.Technology != _cried)
                || Heard<TechnologyFinished>(finished => finished.Side == SideId.Cyan && finished.Technology is { } named && named != _cried)
                || Heard<BreakthroughMade>(made => made.Side == SideId.Cyan);
            TechnologySet all = default;
            if (!wasTold || wasToldTooMuch || rival.Named != all.With(theirs.NumberOf(_cried)!.Value))
            {
                Fail($"The Guest should know of the Host's {_cried} by name and that it learned something else (told: {wasTold}, too much: {wasToldTooMuch}): {ResearchAccountOf(match, view)}.");
                return;
            }

            Pass($"Guest learned {_firstStudy} and {_wayTaken}, heard of its Breakthrough for {_brokenThrough}, was refused {_wayClosed}, and knows {rival.Totals.Sum()} technologies of the Host's, one by name.");
        }

        bool Heard<T>(System.Func<T, bool> isIt) where T : TickEvent => _researchNews.OfType<T>().Any(isIt);
    }
}

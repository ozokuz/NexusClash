using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Glades put together from parts (<see cref="GladePartsRecord"/>). What most parts change is in what is inside (<see cref="WholeGlade"/>), so nothing else asks for them. Here is the rest: Glades that are one, a Cover that closes again, a
/// second danger, what lies there from the start, and books that somebody read.
/// </summary>
public sealed partial class Match
{
    /// <summary>Who sees whose Stockpile for good, in the order it came to that.</summary>
    private readonly List<OpenBook> _openBooks = [];

    /// <summary>What is inside <paramref name="glade"/>, with everything its parts change: only for whoever may know (<see cref="KnowsContent"/>).</summary>
    internal GladeRecord ContentOf(GladeState glade) => WholeOf(glade).Content;

    internal WholeGlade WholeOf(GladeState glade) => glade.Whole ??= WholeGlade.Of(GladeRules!.Get(glade.Content), glade.Parts, GladeRules.Parts, IsPlayed);

    /// <summary>The Centres in this match, for the Host's game to remember: a secret like the Event seed.</summary>
    public ValueList<DefinitionId> GladeCentres => [.. _glades.Select(glade => GladeRules!.Get(glade.Content).Place).Distinct()];

    /// <summary>Everything the Glades hold and why any of it shouldn't be there: only for tools and tests on the Host.</summary>
    internal IReadOnlyList<GladeListing> ListGlades()
    {
        if (GladeRules is not GladesRecord rules)
        {
            return [];
        }

        GladeFit fit = new(rules, GladeSettingOf(_makeable));
        return [.. _glades.Select(glade =>
        {
            GladeRecord centre = rules.Get(glade.Content);
            GladeCoverRecord cover = rules.GetCover(glade.Cover);
            GladeSetRecord? set = rules.Sets.FirstOrDefault(kind => kind.Danger == glade.Danger && kind.Ring == glade.Screen.Ring && kind.Places.Sharing == (glade.For.Count == 1 ? PlaceSharing.OnePerSide : PlaceSharing.Everyone));
            return new GladeListing(glade.Id, glade.Set, glade.For, glade.Danger, glade.Cover, centre.Place, glade.Content, glade.Parts, glade.Twin, GladeFit.ValueOf(cover, centre, WholeOf(glade)), set == null ? "no such set" : fit.WhyNot(set, [cover], centre, glade.Parts));
        })];
    }

    private bool IsPlayed(DefinitionId faction)
    {
        foreach (FactionRecord each in Factions)
        {
            if (each.Id == faction)
            {
                return true;
            }
        }

        return false;
    }

    private GladeSetting GladeSettingOf(HashSet<DefinitionId>? makeable) => new(
        Environment.Id, Settings.Format, [.. Factions.Select(faction => faction.Id)], makeable, PairsOfRivals() != null, GladeRules!.Camp is GladeCampRecord camp ? Definitions.GetBuilding(camp.Building).WidthCells : 0);

    /// <summary>Each Side with a rival of its own; null when somebody would be left over.</summary>
    private List<(SideId One, SideId Other)>? PairsOfRivals()
    {
        List<SideId> left = [.. _sides];
        List<(SideId, SideId)> pairs = [];
        while (left.Count > 0)
        {
            SideId one = left[0];
            int rival = left.FindIndex(side => !AreAllies(side, one));
            if (rival < 0)
            {
                return null;
            }

            pairs.Add((one, left[rival]));
            left.RemoveAt(rival);
            left.RemoveAt(0);
        }

        return pairs;
    }

    /// <summary>Makes one of each two Glades that <paramref name="ofSide"/> has for two rivals.</summary>
    private void TieTwins(Dictionary<SideId, GladeState> ofSide)
    {
        foreach ((SideId one, SideId other) in PairsOfRivals() ?? [])
        {
            if (ofSide.TryGetValue(one, out GladeState? first) && ofSide.TryGetValue(other, out GladeState? second))
            {
                (first.Twin, second.Twin) = (second.Id, first.Id);
            }
        }
    }

    /// <summary>What parts do once <paramref name="glade"/> is open, before anything else begins there.</summary>
    private void BeginParts(GladeState glade)
    {
        WholeGlade whole = WholeOf(glade);
        if (whole.Ground != null)
        {
            ApplyInGlade(glade, whole.Ground.Deposits, winner: null);
        }

        glade.ClosesAt = whole.Twist is { ClosesAfterSeconds: > 0 } closing ? _tick + TicksOf(closing.ClosesAfterSeconds) : null;
    }

    /// <summary>One tick of what parts do in an open Glade, answered or not.</summary>
    private void TickParts(GladeState glade)
    {
        if (glade.ClosesAt is long at && _tick >= at)
        {
            CloseCover(glade);
        }

        if (glade.IsOpen && !glade.Twin.IsNone && FindGlade(glade.Twin) is { IsOpen: true } twin)
        {
            FollowTwin(glade, twin);
        }
    }

    /// <summary>What was chosen in <paramref name="twin"/> was chosen in <paramref name="glade"/> as well, for whoever is there. One that is opened later finds it done.</summary>
    private void FollowTwin(GladeState glade, GladeState twin)
    {
        SideId there = glade.IsOver ? SideId.Neutral : WhoIsIn(glade);
        if (there == SideId.Neutral || IsOutOfPlay(there))
        {
            return;
        }

        foreach (GladeAnswer answer in twin.Answers.Skip(glade.Answers.Count).ToArray())
        {
            if (ContentOf(glade).Find(answer.Choice) is not GladeChoiceRecord choice || !CanStillChoose(glade, choice.Id))
            {
                continue;
            }

            if (choice.BeatsCreatures)
            {
                ((IEventHost)this).DirectCreatures(new ContestResult([]) { Glade = glade }, new CreatureTask(CreatureTaskKind.LieDown));
            }

            AnswerGlade(glade, choice, there, partner: null, isTwins: true);
            if (glade.IsOver)
            {
                return;
            }

            DropGoneChoices(glade);
        }
    }

    /// <summary>The Side with a crew at its Camp in <paramref name="glade"/>, or that with a Camp there, or else that which opened it.</summary>
    private SideId WhoIsIn(GladeState glade)
    {
        GladeCamp? camp = glade.Camps.Find(each => CrewAt(each) > 0) ?? glade.Camps.Find(each => _buildingsById.ContainsKey(each.Building));
        return camp == null ? glade.OpenedBy : _buildingsById[camp.Building].Side;
    }

    /// <summary>The other half of <paramref name="glade"/> wakes as well.</summary>
    private void WakeTwinOf(GladeState glade)
    {
        if (!glade.Twin.IsNone && FindGlade(glade.Twin) is { IsAsleep: true } twin)
        {
            WakeUp(twin);
        }
    }

    /// <summary>A Storm breaks, and the Covers it closes begin to.</summary>
    private void CloseCoversInStorm()
    {
        foreach (GladeState glade in _glades)
        {
            if (glade.IsOpen && GladeRules!.GetCover(glade.Cover).ClosesInStorm)
            {
                glade.ClosesAt = _tick;
            }
        }
    }

    /// <summary>True for a cell of a lane that was opened so that no Storm closes it.</summary>
    private bool IsHeldOpen(GladeState glade, int cell) => glade.Lanes.Exists(lane => lane.Cells.IndexOf(cell) is >= 0 and int at && at < lane.Next && GladeRules!.GetCover(glade.Cover).Find(lane.Opening)?.HoldsOpen == true);

    /// <summary>The Cover stands again wherever it did, but in lanes that are held open, and roads through it are gone. It waits while anybody is in a lane, pushes what lies there into the open space, and leaves a way alone that was built straight through.</summary>
    private void CloseCover(GladeState glade)
    {
        int[] closing = [.. glade.Cuts.Where(cell => !IsHeldOpen(glade, cell))];
        if (glade.HasWay || closing.Length == 0)
        {
            glade.ClosesAt = null;
            return;
        }

        if (glade.ShutCuts > 0 || closing.Any(cell => IsAnybodyAt(GroundOf(glade, cell)) || IsCartOn(glade, cell)))
        {
            glade.ClosesAt = _tick + TickRate.TicksPerSecond;
            return;
        }

        glade.ClosesAt = null;
        foreach (GroundPile pile in _piles.Where(pile => closing.Contains(glade.Screen.CellAt(pile.Position))))
        {
            Vector3 beside = Enumerable.Range(0, glade.Screen.Count)
                .Where(cell => !glade.Screen.IsOfRing(cell) && !(CentreOf(glade) is NavFootprint centre && Overlaps(centre, glade.Screen.CenterOf(cell), 0f, 0f)))
                .Select(glade.Screen.CenterOf)
                .MinBy(cell => SimMath.DistanceSquared(cell, pile.Position));
            pile.RollTo(beside with { Y = GroundHeightAt(beside) });
        }

        GladeLane[] done = [.. glade.Lanes.Where(lane => lane.Front == null)];
        foreach (int cell in closing)
        {
            GrowBack(glade, cell);
            if (_roads is not null && RoadCellAt(glade.Screen.CenterOf(cell)) is >= 0 and int road)
            {
                _roads.Set(road, default);
            }
        }

        // Nobody works at those any more: whoever wants a way in again begins a new one, and pays for it.
        foreach (GladeLane lane in done)
        {
            lane.Next = lane.Cells.Count;
        }

        PushCover(_glades.IndexOf(glade));
        _tickEvents.Add(new ForbiddenNews(_tick, glade.OpenedBy, glade.Position, ForbiddenNewsKind.CoverClosed, SideId.Neutral, null, 0));
    }

    private bool IsCartOn(GladeState glade, int cell)
    {
        NavFootprint ground = GroundOf(glade, cell);
        return _fleet != null && _fleet.Carts.Any(cart => Overlaps(ground, cart.Position, CartState.Length * 0.5f, CartState.Length * 0.5f));
    }

    /// <summary>The Cover stands on <paramref name="cell"/> again, and everybody who took it for gone sees that.</summary>
    private static void GrowBack(GladeState glade, int cell)
    {
        glade.PutBack(cell);
        foreach (bool[]? known in glade.KnownCuts)
        {
            if (known != null)
            {
                known[cell] = false;
            }
        }

        foreach (GladeLane lane in glade.Lanes)
        {
            if (lane.Cells.IndexOf(cell) is >= 0 and int at && at < lane.Next)
            {
                (lane.Next, lane.Work) = (at, 0);
            }
        }
    }

    /// <summary>True once somebody dealt with what moved into <paramref name="glade"/>, any answer drove it off, or nothing did.</summary>
    internal bool IsRidOfTenant(GladeState glade) => IsRidOfTenant(glade, glade.Answers.Count);

    /// <summary>The same after the first <paramref name="answers"/> answers.</summary>
    private bool IsRidOfTenant(GladeState glade, int answers) =>
        WholeOf(glade) is not { Tenant: GladeTenantRecord tenant } whole || (answers > 0 && (tenant.GoesWithAnyAnswer || glade.Answers.Take(answers).Any(answer => whole.IsTenants(answer.Choice))));

    /// <summary>What moved into <paramref name="glade"/> has just gone, so all work there is quicker. Every bar stays as full as it was: what is left of it still has to be paid.</summary>
    private void KeepBarsAsFull(GladeState glade)
    {
        WholeGlade whole = WholeOf(glade);
        foreach (GladeCamp camp in glade.Camps)
        {
            // Whoever waits for the clock of a Glade that sleeps wasn't slowed down.
            if (whole.Content.Find(camp.Choice) is GladeChoiceRecord choice && !(choice.HoldsToClock && glade.IsAsleep))
            {
                camp.Work = Quicker(camp.Work, choice);
            }
        }

        for (int i = 0; i < glade.Forces.Count; i++)
        {
            glade.Forces[i] = glade.Forces[i] with { Work = Quicker(glade.Forces[i].Work, whole.Content.Find(glade.Forces[i].Choice)!) };
        }

        int Quicker(int work, GladeChoiceRecord choice)
        {
            int slow = choice.Seconds * whole.Tenant!.TimePercent / 100;
            return whole.IsTenants(choice.Id) || slow <= choice.Seconds ? work : (int)((((long)work * choice.Seconds) + slow - 1) / slow);
        }
    }

    /// <summary>How long a crew takes for <paramref name="choice"/> in <paramref name="glade"/>, in seconds, with what else lives there.</summary>
    internal int SecondsOf(GladeState glade, GladeChoiceRecord choice) => WholeOf(glade) is { Tenant: not null } whole ? whole.SecondsOf(choice, IsRidOfTenant(glade)) : choice.Seconds;

    /// <summary>What the newest answer in <paramref name="glade"/>, which is <paramref name="choice"/>, brings. Of a Camp's answers only the first brings the Prize, as one crew could give many.</summary>
    private IEnumerable<EventEffect> EffectsNow(GladeState glade, GladeChoiceRecord choice)
    {
        WholeGlade whole = WholeOf(glade);
        return whole.EffectsOf(choice, IsRidOfTenant(glade, glade.Answers.Count - 1), GladeRules!.Survey != null || glade.Answers.Count(answer => !whole.IsTenants(answer.Choice)) <= 1);
    }

    /// <summary>True when the crew of <paramref name="camp"/> works for something that only its Faction can do, so that <paramref name="viewer"/> only sees that it does something.</summary>
    internal bool IsPuzzlingTo(SideId viewer, GladeState glade, GladeCamp camp) => ContentOf(glade).Find(camp.Choice) is GladeChoiceRecord choice && !IsKnownTo(viewer, choice);

    void IEventHost.ReadRivalBooks(ContestResult result, Whose whose)
    {
        foreach (SideId reader in result.Winners)
        {
            foreach (SideId owner in SidesOf(result, whose).Where(owner => !_openBooks.Contains(new OpenBook(reader, owner))))
            {
                _openBooks.Add(new OpenBook(reader, owner));
            }
        }
    }

    /// <summary>True when the Seat of <paramref name="seat"/> gives Orders for a Side that read what <paramref name="owner"/> has.</summary>
    private bool HasReadBooksOf(SideId seat, SideId owner)
    {
        foreach (OpenBook book in _openBooks)
        {
            if (book.Owner == owner && Control.MayOrder(seat, book.Reader))
            {
                return true;
            }
        }

        return false;
    }

    private void WalkGladeParts(IStateWalker walker) => WalkList<OpenBook>(walker, _openBooks, book => OpenBook.Walk(walker, book));
}

/// <summary>A Glade as whoever makes the game may read it: what was drawn, and why that shouldn't be there; null when all is well.</summary>
internal sealed record GladeListing(EntityId Id, int? Set, ValueList<SideId> For, GladeDanger Danger, DefinitionId Cover, DefinitionId Centre, DefinitionId Content, GladeParts Parts, EntityId Twin, int Value, string? Fault);

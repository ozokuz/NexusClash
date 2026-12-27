using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Peoples;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The neutral peoples of a mode that has them (<see cref="PeoplesRecord"/>). Which live on the Map, and at which of its places, is drawn when the match is made, and everybody sees them from then on. Each looks at
/// what every Side did when a Weather cycle is over, and what it thinks of whom is public, as is why. A mode without peoples holds and walks none of this.
/// </summary>
public sealed partial class Match : IPeopleHost
{
    private readonly List<PeopleState> _peoples = [];

    private PeoplesRecord? PeopleRules => _long == null ? null : Mode.Events?.Peoples;

    /// <summary>The neutral peoples of the match, in the order they were dealt.</summary>
    internal IReadOnlyList<PeopleState> Peoples => _peoples;

    /// <summary>The Weather cycle that is on, from 1.</summary>
    internal int WeatherCycle => _weather?.Number ?? 1;

    private PeopleState? PeopleOf(EntityId id)
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.Id == id)
            {
                return people;
            }
        }

        return null;
    }

    /// <summary>What <paramref name="side"/> has of the peoples whose flag it flies, of the kind <typeparamref name="T"/>; null for nothing.</summary>
    internal T? GiftOf<T>(SideId side)
        where T : PeopleGift
    {
        foreach (PeopleState people in _peoples)
        {
            if (people.Flag == side && GiftFrom<T>(people) is T gift)
            {
                return gift;
            }
        }

        return null;
    }

    /// <summary>What <paramref name="people"/> gives now of the kind <typeparamref name="T"/>. While nobody comes it gives nothing, so every rule about a gift asks here; what was begun before goes on.</summary>
    internal T? GiftFrom<T>(PeopleState people)
        where T : PeopleGift => NobodyComes ? null : people.Gift<T>();

    bool IPeopleHost.GivesNothing => NobodyComes;

    /// <summary>Deals the peoples to the places the Map keeps for them.</summary>
    private void OpenPeoples(GeneratedMap map)
    {
        if (PeopleRules is not PeoplesRecord rules || _weather == null)
        {
            return;
        }

        List<NeutralPeopleRecord> left = [.. rules.Catalogue.Where(each => each.Environments.Count == 0 || each.Environments.Contains(Environment.Id))];
        EventRandom.Shuffle(left);
        ReservedPlace[] places = [.. map.Reserved.Where(place => place.Use == rules.Places.Use)];
        EventRandom.Shuffle(places);
        foreach (ReservedPlace place in places)
        {
            // One that needs more than a place, such as a river, may fit at another.
            for (int i = 0; i < left.Count && _peoples.Count < rules.Count; i++)
            {
                if (TrySettle(left[i], place.Position))
                {
                    left.RemoveAt(i);
                    break;
                }
            }
        }
    }

    /// <summary>Has <paramref name="people"/> live near <paramref name="position"/>: how a test or a picture stages it.</summary>
    /// <returns>What Orders name; none when it can't live there.</returns>
    public EntityId StagePeople(DefinitionId people, Vector3 position)
    {
        PeoplesRecord rules = PeopleRules ?? throw new System.InvalidOperationException("No peoples in this Match mode.");
        if (!TrySettle(rules.Get(people), position))
        {
            return EntityId.None;
        }

        SendOutFolk(_peoples[^1]);
        Pathfinder.ApplyChanges();
        return _peoples[^1].Id;
    }

    /// <summary>Has <paramref name="people"/> like <paramref name="side"/> that much from now on, and flags go up and down as they would after a cycle. For staging.</summary>
    public void StageLiking(EntityId people, SideId side, int liking)
    {
        PeopleState state = PeopleOf(people) ?? throw new System.ArgumentException("No such people.", nameof(people));
        state.Of(side).Liking = liking;
        RaiseFlag(PeopleRules!, state);
    }

    /// <summary>Gives <paramref name="side"/> so much Renown more. For staging.</summary>
    public void StageRenown(SideId side, int renown) => AddRenown(side, renown);

    private bool TrySettle(NeutralPeopleRecord record, Vector3 position)
    {
        BuildingRecord settlement = Definitions.GetBuilding(record.Settlement);
        BuildPlacement placement = BuildGrid.Near(settlement, position);
        Vector3 center = GroundCenterOf(settlement, placement);
        RiverBed? river = record.River is RiverRecord rules ? FindRiver(rules, center) : null;
        if (record.River != null && river == null)
        {
            return false;
        }

        Vector2 size = new(SimMath.Max(settlement.WidthCells, settlement.DepthCells) * BuildGrid.CellSize);
        PeopleState people = new(AllocateId(), record, _eventGrounds.Count, _sides.Count) { River = river };
        _eventGrounds.Add(new ReservedPlace(default, _eventGrounds.Count == 0 ? 0 : _eventGrounds.Max(ground => ground.Set) + 1, PlaceSharing.Everyone, [.. _sides], center, size));
        people.Building = CreateBuilding(SideId.Neutral, settlement, placement, underConstruction: false).Id;
        people.RiverCycle = record.River == null ? 0 : EventRandom.Next(record.River.FirstCycle, record.River.LastCycle + 1);
        people.Equip(PlaceOf(people));
        _peoples.Add(people);
        return true;
    }

    /// <summary>True for the place of a people: no event is held there.</summary>
    private bool IsOfPeople(ReservedPlace ground)
    {
        foreach (PeopleState people in _peoples)
        {
            if (ReferenceEquals(_eventGrounds[people.Ground], ground))
            {
                return true;
            }
        }

        return false;
    }

    private void SendOutFolk()
    {
        foreach (PeopleState people in _peoples)
        {
            SendOutFolk(people);
        }
    }

    /// <summary>As many people as should walk about at the settlement do: who died is replaced by another.</summary>
    private void SendOutFolk(PeopleState people)
    {
        if (people.Record.Folk is not DefinitionId folk)
        {
            return;
        }

        people.Folk.RemoveAll(each => !_unitsById.ContainsKey(each));
        for (int i = people.Folk.Count; i < people.Record.FolkCount; i++)
        {
            if (FolkSpot(people, i) is Vector3 place)
            {
                people.Folk.Add(SpawnNeutral(folk, place, NeutralGoal.Wander(FolkReach, FolkPauseSeconds, place)));
            }
        }

        people.Folk.Sort((a, b) => a.Value.CompareTo(b.Value));
    }

    /// <summary>Where the one with number <paramref name="index"/> of its people walks about; null where nobody can stand.</summary>
    private Vector3? FolkSpot(PeopleState people, int index)
    {
        ReservedPlace ground = _eventGrounds[people.Ground];
        Vector3 spot = ground.Position + (Direction(index * 2 * SimMath.Pi / SimMath.Max(1, people.Record.FolkCount)) * ((ground.Size.X * 0.5f) + FolkReach));
        return TrySampleNavMesh(spot, WalkerSampleDistance, out Vector3 place) ? place : null;
    }

    /// <summary>How far from their settlement its people walk about, in metres, and how long one stands. It is only to be looked at, and no tuning.</summary>
    private const float FolkReach = 2f;

    private const float FolkPauseSeconds = 6f;

    /// <summary>A Weather cycle is over: every people makes up its mind about every Side, and then flags go up and down.</summary>
    private void JudgePeoples()
    {
        if (PeopleRules is not PeoplesRecord rules)
        {
            return;
        }

        foreach (PeopleState people in _peoples)
        {
            foreach (SideId side in _sides)
            {
                if (!IsOutOfPlay(side))
                {
                    Judge(rules, people, side);
                }

                people.Of(side).WasServed = people.IsServedNow(side);
                people.Of(side).Brought = 0;
            }
        }

        foreach (PeopleState people in _peoples)
        {
            people.Favours.RemoveAll(favour => favour.Until < WeatherCycle);
            people.Court?.EndCycle(this, people);
            EndShows(people);
            if (people.Valley is Valley valley)
            {
                valley.StruckFirst = null;
            }

            RaiseFlag(rules, people);
            ServeFlag(people, isNewSide: false);
            SendOutFolk(people);
            if (_buildingsById.TryGetValue(people.Building, out BuildingState? settlement))
            {
                settlement.Repair(settlement.MaxHp);
            }
        }

        WatchRenown(isNewCycle: true);
    }

    private void Judge(PeoplesRecord rules, PeopleState people, SideId side)
    {
        PeopleTie tie = people.Of(side);
        bool areMet = !people.IsShutTo(side);
        for (int i = 0; i < people.Record.Wishes.Count; i++)
        {
            WishAnswer answer = people.Record.Wishes[i].Judge(this, people, side);
            if (answer == WishAnswer.Insulted)
            {
                BearGrudge(rules, people, side, LikingReason.Insult, WeatherCycle + rules.GrudgeCycles, i);
                return;
            }

            areMet &= answer == WishAnswer.Met;
        }

        if (areMet)
        {
            NoteDeed(side, DeedKind.HelpSettlement, of: people.Id.Value);
        }

        if (tie.AngryUntil > 0)
        {
            if (WeatherCycle >= tie.AngryUntil)
            {
                tie.AngryUntil = 0;
                Note(rules, tie, LikingReason.Forgave);
            }
        }
        else if (areMet && tie.Liking < rules.MostLiking)
        {
            tie.Liking++;
            Note(rules, tie, LikingReason.WishesMet);
        }
        else if (!areMet && people.Record.Forgets && tie.Liking > 0)
        {
            tie.Liking--;
            Note(rules, tie, LikingReason.WishesUnmet);
        }
    }

    /// <summary>From now until cycle <paramref name="until"/> <paramref name="people"/> doesn't like <paramref name="side"/> at all, whatever it does.</summary>
    private void BearGrudge(PeoplesRecord rules, PeopleState people, SideId side, LikingReason reason, int until, int wish = -1)
    {
        PeopleTie tie = people.Of(side);
        bool isNew = tie.AngryUntil == 0;
        tie.AngryUntil = SimMath.Max(tie.AngryUntil, until);
        tie.Liking = 0;
        if (people.Envoy?.Side == side)
        {
            SendEnvoyHome(people, PeopleNews.EnvoyThrownOut);
        }

        if (isNew)
        {
            Note(rules, tie, reason, wish);
            _tickEvents.Add(new PeopleTurned(_tick, side, PlaceOf(people), people.Event, PeopleNews.Grudge));
        }

        RaiseFlag(rules, people);
    }

    private void Note(PeoplesRecord rules, PeopleTie tie, LikingReason reason, int wish = -1)
    {
        tie.Notes.Add(new PeopleNote(WeatherCycle, reason, tie.Liking, wish));
        if (tie.Notes.Count > rules.NotesKept)
        {
            tie.Notes.RemoveAt(0);
        }
    }

    /// <summary>The flag of the Side that <paramref name="people"/> likes best flies there. Of two it likes as much, the one that has it keeps it, or else the one that brought more; when that is the same too, nobody has it.</summary>
    private void RaiseFlag(PeoplesRecord rules, PeopleState people)
    {
        SideId? best = null;
        bool isTie = false;
        foreach (SideId side in _sides)
        {
            if (IsOutOfPlay(side) || people.StandingOf(side) < rules.FlagLiking)
            {
                continue;
            }

            int more = best is SideId other ? IsLikedMore(people, side, other) : 1;
            isTie = more == 0 || (isTie && more < 0);
            best = more > 0 ? side : best;
        }

        SideId? flag = isTie ? null : best;
        if (flag == people.Flag)
        {
            return;
        }

        if (people.Flag is SideId before)
        {
            people.Flag = null;
            AddRenown(before, -rules.FlagRenown);
            _tickEvents.Add(new PeopleTurned(_tick, before, PlaceOf(people), people.Event, PeopleNews.FlagLowered));
        }

        if (flag is SideId holder)
        {
            people.Flag = holder;
            if (people.Valley is Valley valley)
            {
                valley.HasStood = false;
            }

            AddRenown(holder, rules.FlagRenown);
            _tickEvents.Add(new PeopleTurned(_tick, holder, PlaceOf(people), people.Event, PeopleNews.FlagRaised));
        }

        ServeFlag(people);
    }

    /// <summary>Above 0 when <paramref name="one"/> comes before <paramref name="other"/>, below 0 the other way round, 0 when nothing tells them apart.</summary>
    private static int IsLikedMore(PeopleState people, SideId one, SideId other)
    {
        (PeopleTie a, PeopleTie b) = (people.Of(one), people.Of(other));
        return people.StandingOf(one) != people.StandingOf(other) ? people.StandingOf(one).CompareTo(people.StandingOf(other))
            : people.Flag == one ? 1
            : people.Flag == other ? -1
            : a.BroughtInAll.CompareTo(b.BroughtInAll);
    }

    /// <summary>One of <paramref name="group"/> was bought or is out: it flies no flag any more.</summary>
    private void LeavePeoples(List<SideId> group)
    {
        if (PeopleRules is not PeoplesRecord rules)
        {
            return;
        }

        foreach (PeopleState people in _peoples)
        {
            foreach (SideId side in group)
            {
                people.Of(side).Liking = IsOutOfPlay(side) ? 0 : people.Of(side).Liking;
            }

            if (people.Envoy is Envoy envoy && IsOutOfPlay(envoy.Side))
            {
                SendEnvoyHome(people, PeopleNews.EnvoyRecalled);
            }

            RaiseFlag(rules, people);
            if (people.Stage?.Host is SideId host && IsOutOfPlay(host))
            {
                LeaveTown(people, friend: null);
            }
        }
    }

    /// <summary>Everybody hears who attacked a people. It costs Renown once in each cycle, and all peoples bear a grudge.</summary>
    /// <param name="target">What was hit: a settlement, or somebody who lives there.</param>
    private void NoteHitOnPeople(EntityId target, SideId? attacker)
    {
        if (_peoples.Count == 0 || attacker is not SideId side || side == SideId.Neutral || PeopleRules is not PeoplesRecord rules)
        {
            return;
        }

        PeopleState? attacked = _peoples.Find(people => people.Building == target || people.Folk.Contains(target) || people.Lighters.Exists(lighter => lighter.Unit == target));
        if (attacked == null || attacked.Of(side).AttackedIn == WeatherCycle)
        {
            return;
        }

        attacked.Of(side).AttackedIn = WeatherCycle;
        NoteOffence(OffenceKind.AttackedPeople, side, SideId.Neutral);
        AddRenown(side, -rules.AttackRenown);
        _tickEvents.Add(new PeopleTurned(_tick, side, PlaceOf(attacked), attacked.Event, PeopleNews.Attacked));
        foreach (PeopleState people in _peoples)
        {
            // What is left of this cycle doesn't count.
            BearGrudge(rules, people, side, people == attacked ? LikingReason.AttackedThem : LikingReason.AttackedOthers, WeatherCycle + 1 + rules.GrudgeCycles);
        }
    }

    void IEventHost.OffendPeoples(SideId side)
    {
        foreach (PeopleState people in _peoples)
        {
            BearGrudge(PeopleRules!, people, side, LikingReason.TookStore, WeatherCycle + 1 + PeopleRules!.GrudgeCycles);
        }
    }

    /// <summary>The fighters of <paramref name="side"/> were the first across the border of another: every people likes it less.</summary>
    private void NoteBorderBroken(SideId side)
    {
        foreach (PeopleState people in _peoples)
        {
            PeopleTie tie = people.Of(side);
            if (tie.Liking > 0 && PeopleRules is { BorderLiking: > 0 } rules)
            {
                tie.Liking = SimMath.Max(0, tie.Liking - rules.BorderLiking);
                Note(rules, tie, LikingReason.CrossedBorder);
                RaiseFlag(rules, people);
            }
        }
    }

    void IEventHost.ImpressNeighbours(ContestResult result, int liking)
    {
        if (result.Glade is not GladeState glade || PeopleRules is not PeoplesRecord rules || Neighbours.NearestTo(glade.Position, _peoples.Select(PlaceOf)) is not (>= 0 and int nearest))
        {
            return;
        }

        PeopleState people = _peoples[nearest];
        foreach (SideId side in result.Winners)
        {
            PeopleTie tie = people.Of(side);
            int now = tie.AngryUntil > 0 ? tie.Liking : SimMath.Max(0, SimMath.Min(rules.MostLiking, tie.Liking + liking));
            if (now != tie.Liking)
            {
                tie.Liking = now;
                Note(rules, tie, liking > 0 ? LikingReason.WasGentle : LikingReason.WasRude);
            }
        }

        RaiseFlag(rules, people);
    }

    /// <summary>Lays the settlement that <paramref name="amount"/> damage would bring down low at 1 HP, and has what it had fall out of it, once. Returns the damage the building takes: all of it where no people lives.</summary>
    private int LayLowSettlement(BuildingState building, int amount)
    {
        if (building.Side != SideId.Neutral || _peoples.Find(people => people.Building == building.Id) is not PeopleState people || amount < building.Hp - 1)
        {
            return amount;
        }

        if (!people.IsRobbed)
        {
            people.IsRobbed = true;
            Hosted(people, () => ((IEventHost)this).Lay(people.Record.Crates, ((IEventHost)this).OpenPlaceNear(PlaceOf(people) + new Vector3(0f, 0f, (_eventGrounds[people.Ground].Size.Y * 0.5f) + FolkReach))));
        }

        return building.Hp - 1;
    }

    /// <summary>True for a settlement that was laid low: there is nothing left to attack until its people have put it up again.</summary>
    private bool IsLaidLow(BuildingState building) => building.Side == SideId.Neutral && building.Hp <= 1 && _peoples.Exists(people => people.Building == building.Id);

    private void AddRenown(SideId side, int renown)
    {
        if (_long != null)
        {
            _long.Renown[(int)side] += renown;
        }
    }

    internal Vector3 PlaceOfPeople(EntityId people) => PlaceOf(PeopleOf(people)!);

    private Vector3 PlaceOf(PeopleState people) => _eventGrounds[people.Ground].Position;

    private void WalkPeoples(IStateWalker walker)
    {
        if (PeopleRules is not PeoplesRecord rules)
        {
            return;
        }

        WalkRenown(walker);
        int count = _peoples.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _peoples.Clear();
            for (int i = 0; i < count; i++)
            {
                _peoples.Add(new PeopleState(EntityId.None, rules.Catalogue[0], 0, _sides.Count));
            }
        }

        foreach (PeopleState people in _peoples)
        {
            people.Walk(walker, rules);
            WalkGround(walker, people);
        }

        WalkList<EnvoyErrand>(walker, _envoyErrands, errand => EnvoyErrand.Walk(walker, errand));
    }

    /// <summary>Its place follows from no Map: it was drawn, and one that moves has another by now.</summary>
    private void WalkGround(IStateWalker walker, PeopleState people)
    {
        ReservedPlace? ground = people.Ground < _eventGrounds.Count ? _eventGrounds[people.Ground] : null;
        Vector3 position = ground?.Position ?? default;
        float size = ground?.Size.X ?? 0f;
        walker.Walk(ref position);
        walker.Walk(ref size);
        if (!walker.IsReading)
        {
            return;
        }

        ReservedPlace read = new(default, ground?.Set ?? (_eventGrounds.Count == 0 ? 0 : _eventGrounds.Max(each => each.Set) + 1), PlaceSharing.Everyone, [.. _sides], position, new Vector2(size));
        if (ground != null)
        {
            _eventGrounds[people.Ground] = read;
        }
        else
        {
            _eventGrounds.Add(read);
        }
    }
}

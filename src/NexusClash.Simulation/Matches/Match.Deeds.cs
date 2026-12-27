using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Research;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Breakthroughs: a Side that does the deed of a technology pays less for it. Rules report what happens with <see cref="NoteDeed"/>, wherever it happens and whoever may want to know, and
/// what is a state rather than an event is looked for once a second in <see cref="LookForDeeds"/>. Everything counts from the first tick, for as long as somebody can still use it. Which deeds
/// a match can see at all is in Match.DeedChances.cs.
/// </summary>
public sealed partial class Match
{
    /// <summary>Where each Worker took up what it carries, while somebody wants to know how far loads go.</summary>
    private readonly SortedDictionary<EntityId, Vector3> _loadedAt = [];

    /// <summary>Whether <paramref name="side"/> can still use a deed of <paramref name="kind"/>. Ask this first where finding out what to report costs something.</summary>
    private bool WantsDeed(SideId side, DeedKind kind) => ResearchOf(side) is SideResearch research && research.Wants(kind);

    /// <summary>Where the first HQ of <paramref name="side"/> stood when the match began; without a Map only while it stands.</summary>
    private System.Numerics.Vector3? StartOf(SideId side) =>
        Map != null ? Map.GetHqPosition(side) : _buildingsById.TryGetValue(StartingHqOf(side), out BuildingState? hq) ? hq.Position : null;

    /// <summary>The Team of <paramref name="viewer"/> sees <paramref name="deposit"/> for the first time, which counts for each of its Sides when it lies nearer to an enemy's first HQ than to their own.</summary>
    internal void NoteFind(SideId viewer, DepositState deposit)
    {
        foreach (SideId side in _sides)
        {
            if (AreAllies(side, viewer) && WantsDeed(side, DeedKind.FindFarDeposit) && _sides.Any(other => !AreAllies(side, other) && FromStart(other) < FromStart(side)))
            {
                NoteDeed(side, DeedKind.FindFarDeposit, what: deposit.Id.Value);
            }
        }

        float FromStart(SideId side) => StartOf(side) is System.Numerics.Vector3 start ? UnitMover.FlatDistance(start, deposit.Position) : float.MaxValue;
    }

    /// <summary>
    /// Says that <paramref name="side"/> did something, or that it happened to it. A caller leaves out what a Side does to itself or its Team: <see cref="NoteDeedBy"/> asks that.
    /// </summary>
    /// <param name="of">The one it was, for a deed that has to be of one: its entity, or a number for whatever <see cref="DeedKind"/> says.</param>
    /// <param name="what">What tells it from others of its kind.</param>
    /// <param name="good">The Good it was done with.</param>
    /// <param name="since">For what takes a while, the tick it began: it counts only when that is no longer ago than the deed's <see cref="DeedRecord.Seconds"/>.</param>
    private void NoteDeed(SideId side, DeedKind kind, int amount = 1, int of = 0, int what = 0, DefinitionId? good = null, long? since = null)
    {
        if (amount <= 0 || ResearchOf(side) is not SideResearch research || !research.Wants(kind))
        {
            return;
        }

        for (int number = 0; number < research.Deeds.Length; number++)
        {
            if (research.CounterOf(number) is DeedCounter counter && counter.Deed.Kind == kind
                && (counter.Deed.Goods.Count == 0 || (good is DefinitionId with && counter.Deed.Goods.Contains(with)))
                && (since is not long began || _tick - began <= TicksOf(counter.Deed.Seconds))
                && (counter.Deed.Span is not (DeedSpan.Storm or DeedSpan.StormSurvived) || IsStormOn))
            {
                counter.Count(_tick, amount, of, what);
                BreakThroughWhenDone(side, research, number);
            }
        }
    }

    /// <summary>As <see cref="NoteDeed"/>, for what <paramref name="by"/> did to <paramref name="side"/>, when that is an enemy; nobody and nothing neutral is one.</summary>
    private void NoteDeedBy(SideId? by, SideId side, DeedKind kind, int amount = 1, int of = 0, int what = 0)
    {
        if (by is SideId enemy && enemy != SideId.Neutral && side != SideId.Neutral && !AreAllies(enemy, side))
        {
            NoteDeed(side, kind, amount, of, what);
        }
    }

    private void BreakThroughWhenDone(SideId side, SideResearch research, int technology)
    {
        if (research.CounterOf(technology) is not { IsDone: true })
        {
            return;
        }

        research.BreakThrough(technology, Mode.Research!.BreakthroughPerMille);
        if (ShownTo(side).Contains(technology))
        {
            _tickEvents.Add(new BreakthroughMade(_tick, side, PlaceOfStudiesOf(side, research), research.Tree[technology].Id));
        }
    }

    /// <summary>Where a Side hears its bell: over a building where it studies, else at its HQ.</summary>
    private Vector3 PlaceOfStudiesOf(SideId side, SideResearch research)
    {
        foreach (Study study in research.Studies)
        {
            if (_buildingsById.TryGetValue(study.Building, out BuildingState? building))
            {
                return building.Position;
            }
        }

        return HqPlaceOf(side);
    }

    /// <summary>Once a second for each Side, each in a tick of its own: what it has or holds now, what has ended since, and what it sees others use.</summary>
    private void LookForDeeds()
    {
        if (_tick % TickRate.TicksPerSecond == 0)
        {
            ForgetLoads();
        }

        foreach (SideId side in _sides)
        {
            if ((_tick + (int)side) % TickRate.TicksPerSecond != 0)
            {
                continue;
            }

            SideResearch research = ResearchOf(side)!;
            if (research.Patterns is StandardPatterns patterns)
            {
                LookForFaults(side, patterns);
            }

            LookAtBuildings(side, research);
            LookFromHq(side);
            LookForHeldPlaces(side);
            LookIntoColonies(side);
            LookFarAway(side);
            if (research.Wants(DeedKind.HoldGoods))
            {
                NoteDeed(side, DeedKind.HoldGoods, _stores?.KindsHeldBy(side) ?? 0);
            }

            if (research.Wants(DeedKind.LeadRenown) && _sides.All(other => other == side || RenownOf(other) < RenownOf(side)))
            {
                NoteDeed(side, DeedKind.LeadRenown);
            }

            if (research.Wants(DeedKind.JoinLevels))
            {
                NoteDeed(side, DeedKind.JoinLevels, LevelsJoinedBy(side));
            }

            for (int number = 0; number < research.Deeds.Length; number++)
            {
                research.CounterOf(number)?.EndSecond(_tick);
            }

            if (research.Wants(DeedKind.RunOutOfFood) && Eats(side) && UnitCountOf(side) > 0 && !HasFood(side))
            {
                NoteDeed(side, DeedKind.RunOutOfFood);
            }

            TickHearsay(side, research);
        }
    }

    /// <summary>On how many levels of the ground <paramref name="side"/> has buildings that one road leads to. Only the lowest and highest of a kind are worth a look at the roads.</summary>
    private int LevelsJoinedBy(SideId side)
    {
        List<(int Level, BuildingState Building)> own = [];
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsStanding && _roads!.DoorsOf(building.NavFootprint).Count > 0)
            {
                own.Add((Map!.Terrain.LevelAt(building.Position), building));
            }
        }

        int most = 0;
        for (int i = 0; i < own.Count && own.Exists(other => other.Level != own[0].Level); i++)
        {
            HashSet<int> levels = [own[i].Level];
            foreach ((int level, BuildingState other) in own)
            {
                if (!levels.Contains(level) && _roads!.Joins(own[i].Building.NavFootprint, other.NavFootprint))
                {
                    levels.Add(level);
                }
            }

            most = SimMath.Max(most, levels.Count);
        }

        return most;
    }

    /// <summary>What buildings of <paramref name="side"/> do now. Everything about them that is counted every second belongs in this one walk.</summary>
    private void LookAtBuildings(SideId side, SideResearch research)
    {
        bool looksForGoods = research.Wants(DeedKind.StandWithoutGoods);
        bool looksForPower = research.Wants(DeedKind.WorkWithoutGenerators);
        bool looksForTypes = research.Wants(DeedKind.OwnOfOneType);
        bool looksForCrews = research.Wants(DeedKind.KeepCrew);
        bool looksForWork = research.Wants(DeedKind.KeepWorking);
        if (!looksForGoods && !looksForPower && !looksForTypes && !looksForCrews && !looksForWork)
        {
            return;
        }

        int withoutGoods = 0;
        int withPower = 0;
        bool burns = false;
        Dictionary<DefinitionId, int>? types = looksForTypes ? [] : null;
        int most = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side != side || !building.IsOperational)
            {
                continue;
            }

            withoutGoods += building.AutomaticFactory?.Block == ProductionBlock.MissingGoods ? 1 : 0;
            if (types != null && building.AutomaticFactory != null && !IsGenerator(building))
            {
                types[building.Definition] = types.GetValueOrDefault(building.Definition) + 1;
                most = SimMath.Max(most, types[building.Definition]);
            }

            if (looksForWork && building.AutomaticFactory != null && building.Works.HasWorked)
            {
                NoteDeed(side, DeedKind.KeepWorking, of: building.Id.Value);
            }

            if (looksForCrews && building.AutomaticFactory != null && CrewOf(building) != null && WorkSpeedOf(building) > 0f && CrewMarkOf(building) is int crew and not 0)
            {
                NoteDeed(side, DeedKind.KeepCrew, of: crew);
            }

            burns |= IsGenerator(building) && building.Power.IsLit;
            withPower += looksForPower && PowerWantedBy(building) > 0 && WorkSpeedOf(building) > 0f ? 1 : 0;
        }

        NoteDeed(side, DeedKind.StandWithoutGoods, withoutGoods);
        NoteDeed(side, DeedKind.OwnOfOneType, most);
        NoteDeed(side, DeedKind.WorkWithoutGenerators, burns ? 0 : withPower);
    }

    /// <summary>A number for these very people in this building, those out for a meal among them; 0 when nobody belongs there.</summary>
    private int CrewMarkOf(BuildingState building)
    {
        int mark = 0;
        foreach (UnitState unit in _unitsInside)
        {
            mark = unit.Inside == building.Id && unit.IsOfCrew ? unchecked(mark + Mixed(unit.Id)) : mark;
        }

        foreach (UnitState unit in _units)
        {
            mark = unit.NeedTrip is NeedTrip trip && trip.Crew == building.Id ? unchecked(mark + Mixed(unit.Id)) : mark;
        }

        return mark == 0 ? 0 : unchecked((mark * 31) + building.Id.Value);
    }

    /// <summary>A number for <paramref name="id"/> of which no two sums are alike, as those of the ids themselves would be: 1 and 4, 2 and 3.</summary>
    private static int Mixed(EntityId id)
    {
        uint mixed = unchecked((uint)id.Value * 0x9E3779B1u);
        return unchecked((int)((mixed ^ (mixed >> 15)) * 0x85EBCA77u));
    }

    /// <summary>Who did it when a Storm damages a building; a Side is its number plus one.</summary>
    private const int ByStorm = -1;

    /// <summary>The Storm did <paramref name="harm"/> to <paramref name="building"/>, which may be the end of it.</summary>
    private void HarmByStorm(BuildingState building, int harm)
    {
        DealDamage(building.Id, SimMath.Max(1, harm), EntityId.None);
        NoteDeed(building.Side, DeedKind.HaveBuildingDamaged, of: ByStorm, what: building.Id.Value);
        if (ResearchOf(building.Side) is SideResearch research)
        {
            research.IsHarmedByStorm = true;
        }

        NoteDeed(building.Side, building.IsAlive ? DeedKind.HaveBuildingHitByStorm : DeedKind.LoseBuildingToStorm, what: building.Id.Value);
    }

    /// <summary>The Storm that is on ends for <paramref name="side"/>, of whose people it caught so many in the open.</summary>
    private void EndStormOfDeeds(SideId side, int caught)
    {
        if (ResearchOf(side) is not SideResearch research)
        {
            return;
        }

        if (caught == 0 && !research.IsHarmedByStorm && !IsOutOfPlay(side) && UnitCountOf(side) > 0)
        {
            NoteDeed(side, DeedKind.PassStormUnharmed);
        }

        research.IsHarmedByStorm = false;
        for (int number = 0; number < research.Deeds.Length; number++)
        {
            if (research.CounterOf(number) is DeedCounter counter)
            {
                counter.EndStorm(id => _buildingsById.TryGetValue(new EntityId(id), out BuildingState? building) && building.IsAlive && building.Side == side);
                BreakThroughWhenDone(side, research, number);
            }
        }
    }

    /// <summary><paramref name="carrier"/> has a load from here on, which <see cref="NoteLoadBrought"/> asks for. A load it goes on with keeps the place where it took it.</summary>
    private void NoteLoadTaken(UnitState carrier)
    {
        NoteTakenFromGlade(carrier);
        if (WantsDeed(carrier.Side, DeedKind.CarryFar))
        {
            _loadedAt.TryAdd(carrier.Id, carrier.Position);
        }
    }

    private void NoteLoadBrought(UnitState carrier, Haul haul)
    {
        NoteSupplied(carrier.Side, haul.To, haul.Good, haul.Amount);
        NoteDeed(carrier.Side, DeedKind.BringLoad, what: carrier.Id.Value);
        if (_loadedAt.Remove(carrier.Id, out Vector3 from))
        {
            Vector2 size = Map?.Size ?? Settings.MapSize;
            NoteDeed(carrier.Side, DeedKind.CarryFar, (int)(UnitMover.FlatDistance(from, carrier.Position) * 100f / SimMath.Max(size.X, size.Y)));
        }
    }

    /// <summary>Goods came to <paramref name="to"/>, by hand or through the air: that is a deed when it is a place that keeps them, other than an HQ, and no road leads there.</summary>
    private void NoteSupplied(SideId side, EntityId to, DefinitionId good, int amount)
    {
        if (WantsDeed(side, DeedKind.SupplyWithoutRoad) && _stores?.At(to) is BuildingStores { Site: null } at && (at.Depot ?? at.Larder ?? at.OnShelf) != null
            && _buildingsById.TryGetValue(to, out BuildingState? place) && !IsHq(place) && _roads!.DoorsOf(place.NavFootprint).Count == 0)
        {
            NoteDeed(side, DeedKind.SupplyWithoutRoad, amount, of: to.Value, good: good);
        }
    }

    /// <summary><paramref name="building"/> uses <paramref name="goods"/> up, which haulers brought it.</summary>
    private void NoteUsedUp(BuildingState building, GoodAmounts goods)
    {
        if (building.Side == SideId.Neutral || !WantsDeed(building.Side, DeedKind.UseWhatWasCarried))
        {
            return;
        }

        foreach (GoodAmount used in goods)
        {
            NoteDeed(building.Side, DeedKind.UseWhatWasCarried, used.Amount, of: UseOf(building.Id, used.Good), good: used.Good);
        }
    }

    /// <summary>A Cart or a pipe brought <paramref name="good"/> to <paramref name="to"/>: what that used of it before counts no more.</summary>
    private void NoteBroughtOtherwise(SideId side, EntityId to, DefinitionId good)
    {
        if (WantsDeed(side, DeedKind.UseWhatWasCarried))
        {
            ResearchOf(side)!.ForgetDeedOf(DeedKind.UseWhatWasCarried, UseOf(to, good));
        }
    }

    /// <summary>One number for a building and a Good it uses.</summary>
    private int UseOf(EntityId building, DefinitionId good) => (building.Value * _stores!.Goods.Count) + _stores.IndexOf(good);

    /// <summary>Whoever is gone or has empty hands takes its next load anew.</summary>
    private void ForgetLoads()
    {
        if (_loadedAt.Count == 0)
        {
            return;
        }

        foreach (EntityId carrier in new List<EntityId>(_loadedAt.Keys))
        {
            if (!_unitsById.TryGetValue(carrier, out UnitState? unit) || unit.Gathering is not { HasCargo: true })
            {
                _loadedAt.Remove(carrier);
            }
        }
    }

    private void WalkLoads(IStateWalker walker)
    {
        if (_research == null)
        {
            return;
        }

        int count = _loadedAt.Count;
        walker.Walk(ref count);
        KeyValuePair<EntityId, Vector3>[] loads = walker.IsReading ? new KeyValuePair<EntityId, Vector3>[count] : [.. _loadedAt];
        foreach ((EntityId carrier, Vector3 from) in loads)
        {
            int id = carrier.Value;
            Vector3 place = from;
            walker.Walk(ref id);
            walker.Walk(ref place);
            if (walker.IsReading)
            {
                _loadedAt[new EntityId(id)] = place;
            }
        }
    }
}

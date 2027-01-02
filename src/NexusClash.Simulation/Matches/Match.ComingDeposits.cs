using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Deposits that come while a match runs (<see cref="ComingDepositsRecord"/>, ADR 0052): when they are announced, and what happens when one comes down. Where they
/// come is in Match.ComingDeposits.Places.cs, and whose buildings they flatten in Match.ComingDeposits.Losses.cs. Chance comes from the Event seed and a count, so nobody knows a place before everybody does. A world without any holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    private readonly List<ComingDeposit> _coming = [];
    private readonly List<CameDeposit> _came = [];

    /// <summary>The Storm whose Deposits were chosen last, and how many of the fixed times and how many calls of a shock had theirs.</summary>
    private int _comingStorm;
    private int _comingTimes;
    private int _comingCalls;

    private ComingDepositsRecord? ComingRules => Environment.ComingDeposits;

    /// <summary>What is announced, or about to be, in the order it was chosen. Who may know of one yet says <see cref="KnowsComing"/>.</summary>
    public IReadOnlyList<ComingDeposit> ComingDeposits => _coming;

    /// <summary>True once <paramref name="side"/> may know where <paramref name="coming"/> comes down. One of a Storm shows with the Omen, which a Side with a Weather Vane has earlier.</summary>
    internal bool KnowsComing(SideId side, ComingDeposit coming) => coming.Storm == 0 || PhaseFor(side) != WeatherPhase.Calm;

    /// <summary>The ground it will cover.</summary>
    internal NavFootprint RingOf(ComingDeposit coming) => new(coming.Place, FillOf(coming).Footprint);

    internal FillRecord FillOf(ComingDeposit coming) => coming.Moves > 0 ? MovingFill! : FillOf(coming.Kind);

    internal FillRecord FillOf(int kind) => Environment.FindFill(ComingRules!.Kinds[kind].Fill)!;

    /// <summary>The seconds until <paramref name="coming"/> comes down; null while it isn't sold yet.</summary>
    internal float? SecondsToComing(ComingDeposit coming) => coming.At < 0 ? null
        : coming.Storm == 0 ? TickRate.SecondsOf((int)SimMath.Max(0, coming.At - _tick))
        : IsStormOn ? TickRate.SecondsOf((int)SimMath.Max(0, coming.At - StormTicksSoFar))
        : SecondsToStormOrEnd + TickRate.SecondsOf((int)coming.At);

    private int StormTicksSoFar => TicksOf(WeatherPhase.Storm) - _weather!.TicksLeft;

    /// <summary>Who alone may take from <paramref name="deposit"/>, as it bought it before it came; null for everybody.</summary>
    internal SideId? TakerOf(DepositState deposit) => CameOf(deposit.Id)?.Owner;

    /// <summary>The Deposits only one Side may take from.</summary>
    internal ValueList<Views.BoughtDepositView> BoughtDeposits()
    {
        List<Views.BoughtDepositView> bought = [];
        foreach (CameDeposit came in _came)
        {
            if (came.Owner is SideId owner)
            {
                bought.Add(new Views.BoughtDepositView(came.Deposit, owner));
            }
        }

        return bought.Count == 0 ? [] : [.. bought];
    }

    private CameDeposit? CameOf(EntityId deposit) => _came.Count == 0 ? null : _came.Find(came => came.Deposit == deposit);

    internal bool MayTakeFrom(SideId side, DepositState deposit) => TakerOf(deposit) is not SideId owner || IsOutOfPlay(owner) || OwnerOf(owner) == OwnerOf(side) || AreAllies(owner, side);

    /// <summary>The Deposits that came, still stand as far as <paramref name="side"/> knows, can be taken apart and are not somebody else's.</summary>
    internal IEnumerable<DepositState> CameFor(SideId side)
    {
        foreach (CameDeposit came in _came)
        {
            if (_deposits.TryGet(came.Deposit, out DepositState? deposit) && deposit.Fill is FillRecord fill && CanBeTakenApart(Environment, fill) && StandsFor(side, deposit) && MayTakeFrom(side, deposit))
            {
                yield return deposit;
            }
        }
    }

    /// <summary>Has a Deposit of kind <paramref name="kind"/> come down at <paramref name="place"/> in <paramref name="seconds"/>: how a test or a screenshot stages one.</summary>
    public ComingDeposit StageComing(int kind, Vector3 place, float seconds, SideId? owner = null)
    {
        ComingDeposit coming = new(AllocateId(), kind, SnapRing(FillOf(kind), place), 0, _tick + (long)(seconds * TickRate.TicksPerSecond), owner, IsOwned: owner != null);
        _coming.Add(coming);
        return coming;
    }

    private void TickComingDeposits()
    {
        if (!HasRings)
        {
            return;
        }

        _came.RemoveAll(came => GetDeposit(came.Deposit).IsDepleted);

        // Those of a Storm that somebody ended before its time never come.
        _coming.RemoveAll(coming => coming.Storm > 0 && coming.Storm < _weather!.Number);
        CallOffHeldFalls();
        if (ComingRules is ComingDepositsRecord rules)
        {
            PlanWithStorm(rules);
            PlanAtTimes(rules);
        }

        PlanMoves();
        TellOfRings();
        for (int i = 0; i < _coming.Count; i++)
        {
            ComingDeposit coming = _coming[i];
            if (IsDue(coming, 0) && (coming.Moves == 0 || TryMovePiece(coming)))
            {
                _coming.RemoveAt(i--);
                if (coming.Moves == 0)
                {
                    Land(ComingRules!, coming);
                }
            }
            else if (_tick % (TickRate.TicksPerSecond / 2) == 0 && StepOffSecondsOf(coming) is int seconds && IsDue(coming, TicksOf(seconds)))
            {
                StepOutOf(coming);
            }
        }

        if (MovingRules != null)
        {
            UncoverWhatIsFree();
            StopBuildingsOnClosedGround();
        }
    }

    /// <summary>True in a match that announces what lands somewhere or moves there.</summary>
    private bool HasRings => ComingRules != null || MovingRules != null;

    private int? StepOffSecondsOf(ComingDeposit coming) => coming.Moves > 0 ? MovingRules!.StepOffSeconds : ComingRules!.Impact?.StepOffSeconds;

    /// <summary>True when <paramref name="coming"/> comes down within <paramref name="ticks"/> from now.</summary>
    private bool IsDue(ComingDeposit coming, long ticks) =>
        coming.At >= 0 && (coming.Storm == 0 ? _tick + ticks >= coming.At : IsStormOn && coming.Storm == _weather!.Number && StormTicksSoFar + ticks >= coming.At);

    /// <summary>Chooses what the next Storm brings a moment before the first Side can see its Omen.</summary>
    private void PlanWithStorm(ComingDepositsRecord rules)
    {
        if ((rules.PerStorm == 0 && rules.Ceiling == null) || !IsTimeToPlan(_comingStorm))
        {
            return;
        }

        WeatherState weather = _weather!;
        _comingStorm = weather.Number;
        List<ChosenRing> chosen = rules.Ceiling is CeilingRecord ceiling ? ChooseFalls(rules, ceiling, weather.Number) : ChooseForEachSide(rules, weather.Number);
        long first = TicksOf(WeatherPhase.Storm) * rules.FirstPercent / 100;
        long last = TicksOf(WeatherPhase.Storm) * rules.LastPercent / 100;
        int turn = 0;
        for (int i = 0; i < chosen.Count; i++)
        {
            // Those that flatten a building of each Side come at once: somebody may end the Storm in between.
            turn = !chosen[i].Hits.IsNone && i > 0 && !chosen[i - 1].Hits.IsNone ? turn : i;
            _coming.Add(new ComingDeposit(AllocateId(), chosen[i].Kind, chosen[i].Place, weather.Number, first + ((last - first) * turn / SimMath.Max(1, chosen.Count - 1)), rules.Ceiling == null ? chosen[i].Side : null, Hits: chosen[i].Hits));
        }
    }

    /// <summary>True when what the next Storm does has to be settled now, as the first Side can soon see its Omen, and wasn't for a Storm after number <paramref name="planned"/>.</summary>
    private bool IsTimeToPlan(int planned) => Weather is WeatherState weather && weather.Phase != WeatherPhase.Storm && planned < weather.Number
        && (weather.Phase != WeatherPhase.Calm || weather.TicksLeft <= TicksOf(Definitions.EarliestForecastSeconds) + LongestHeadStart() + 1);

    private void PlanAtTimes(ComingDepositsRecord rules)
    {
        if (_comingTimes >= rules.AtSeconds.Count || _tick < TicksOf(rules.AtSeconds[_comingTimes] - rules.NoticeSeconds))
        {
            return;
        }

        int number = _comingTimes++;
        foreach ((int kind, Vector3 place) in ChooseForEverybody(rules, number, 1))
        {
            _coming.Add(new ComingDeposit(AllocateId(), kind, place, 0, TicksOf(rules.AtSeconds[number])));
        }
    }

    /// <summary>A shock brings some, and the Auction House sells each of them before it comes, one after the other. What nobody wants is everybody's.</summary>
    private void Bring(BringDeposits effect)
    {
        if (ComingRules is not ComingDepositsRecord rules)
        {
            return;
        }

        bool isSold = _auctionHouse != null;
        int call = _comingCalls++;
        int lots = 0;
        foreach ((int kind, Vector3 place) in ChooseForEverybody(rules, rules.AtSeconds.Count + call, effect.Count))
        {
            _coming.Add(new ComingDeposit(AllocateId(), kind, place, 0, isSold ? -1 : _tick + TicksOf(effect.SoldSeconds)));
            _auctionHouse?.MutableUpcoming.Insert(lots++, new UpcomingLot(LotKind.ComingDeposit, FillOf(kind).Id, _tick));
        }
    }

    /// <summary>The one that is under the hammer, or comes under it next: they are sold in the order they were chosen.</summary>
    internal ComingDeposit? ComingForSale => _coming.Find(coming => coming.At < 0);

    /// <summary>The lot is over: what was sold comes down soon, for <paramref name="winner"/> alone, or for everybody when nobody bid.</summary>
    private void SettleComing(SideId? winner)
    {
        if (ComingForSale is not ComingDeposit sold)
        {
            return;
        }

        int seconds = 0;
        foreach (CardInPlay card in _cards)
        {
            seconds = SimMath.Max(seconds, CardRecordOf(card.Card).EffectOf<BringDeposits>()?.SoldSeconds ?? 0);
        }

        _coming[_coming.IndexOf(sold)] = sold with { At = _tick + TicksOf(seconds), For = winner, IsOwned = winner != null };
    }

    /// <summary>Everybody on foot who stands still in the ring leaves it, whoever they belong to: they were warned. Whoever is on the way somewhere goes on.</summary>
    private void StepOutOf(ComingDeposit coming)
    {
        NavFootprint ring = RingOf(coming);
        SiteArea area = new(ring.Center, ring.Size.X * 0.5f, ring.Size.Y * 0.5f, Definitions.Rules.PlacementUnitClearancePadding);
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && !unit.IsAloft && !unit.Mover.IsMoving && IsUnder(unit, area)
                && TryFindStepAsidePlace(unit, _stepAsideClaims, area, null, out Vector3 place, out Vector3[] path))
            {
                unit.Mover.StepAside(this, place, path, Definitions.Rules.StepAsideStoppingDistance);
                StayAside(unit, place);
                _stepAsideClaims.Add(place);
            }
        }
    }

    private static bool IsUnder(UnitState unit, SiteArea area) => area.DistanceTo(unit.Position) < unit.Radius;

    /// <summary>
    /// <paramref name="coming"/> comes down. An HQ is never harmed: over one it burns up. Else it flattens what is in its ring and stands there. Where something still stands then, or where it would
    /// shut somebody in, it breaks up, and what is left of it lies there.
    /// </summary>
    private void Land(ComingDepositsRecord rules, ComingDeposit coming)
    {
        NavFootprint ring = RingOf(coming);
        FillRecord fill = FillOf(coming);
        if (_buildings.Exists(building => building.IsAlive && IsHq(building) && IsUnderRing(building, ring)))
        {
            _tickEvents.Add(new DepositCame(_tick, SideId.Neutral, coming.Place, EntityId.None, fill.Id));
            return;
        }

        if (rules.Impact is ImpactRecord impact)
        {
            Flatten(impact, ring, coming.Hits);
        }

        bool breaksUp = _buildings.Exists(building => building.IsAlive && IsUnderRing(building, ring)) || HasDepositIn(ring) || IsAnybodyOn(ring) || (!CanWalkRound(ring) && ShutsAnybodyIn(ring));
        DepositState? stands = breaksUp ? null : CreateFill(fill, coming.Place with { Y = GroundHeightAt(coming.Place) }, fill.UsualDensity);
        if (stands != null)
        {
            _came.Add(new CameDeposit(stands.Id, coming.Kind, coming.IsOwned ? coming.For : null, IsTorn: false));
            Fog.DiscoverForAll(stands);
        }
        else
        {
            int held = SimMath.Max(1, ScaledYield(fill.At(fill.UsualDensity).Amount));
            DropPile(fill.Rough?.Good ?? fill.Good, TrySampleNavMesh(coming.Place, ring.Size.X, out Vector3 beside) ? beside : coming.Place, fill.Rough?.AmountOf(held) ?? held, Mode.ClearedGoodsSeconds);
        }

        _tickEvents.Add(new DepositCame(_tick, SideId.Neutral, coming.Place, stands?.Id ?? EntityId.None, fill.Id));
    }

    private static bool IsUnderRing(BuildingState building, NavFootprint ring) =>
        PlacementPreview.FootprintsOverlap(ring.Center, ring.Size.X * 0.5f, ring.Size.Y * 0.5f, building.Position, building.Footprint);

    private bool HasDepositIn(NavFootprint ring)
    {
        foreach (DepositState deposit in _deposits.Touching(ring.Center, ring.Size.X * 0.5f, ring.Size.Y * 0.5f))
        {
            if (!deposit.IsDepleted && PlacementPreview.FootprintsOverlap(ring.Center, ring.Size.X * 0.5f, ring.Size.Y * 0.5f, deposit.Position, deposit.Footprint))
            {
                return true;
            }
        }

        return false;
    }

    private void Flatten(ImpactRecord impact, NavFootprint ring, EntityId meant)
    {
        SiteArea area = new(ring.Center, ring.Size.X * 0.5f, ring.Size.Y * 0.5f, 0f);
        foreach (UnitState unit in _units.FindAll(unit => unit.IsAlive && !unit.IsAloft && IsUnder(unit, area)))
        {
            DealDamage(unit.Id, unit.MaxHp * impact.UnitHarm / 100, EntityId.None);
        }

        foreach (BuildingState building in _buildings.FindAll(building => building.IsAlive && building.Side != SideId.Neutral && IsUnderRing(building, ring) && (building.Id == meant || !_spared.Contains(building.Id))))
        {
            if (impact.BuildingHarm == 0)
            {
                continue;
            }

            foreach (UnitState unit in UnitsInsideOf(building.Id))
            {
                LeaveBuilding(unit, building);
            }

            HarmByStorm(building, (int)((long)building.MaxHp * impact.BuildingHarm / 100L));
        }

        foreach (CartState cart in new List<CartState>(_fleet?.Carts ?? []))
        {
            if (cart.Place == CartPlace.Road && area.DistanceTo(cart.Position) <= 0f)
            {
                LoseCart(_fleet!, cart);
            }
        }

        foreach (GroundPile pile in _piles)
        {
            if (area.DistanceTo(pile.Position) <= 0f)
            {
                _stores?.Note(GoodsFlow.Flattened, [new GoodAmount(pile.Good, pile.Amount)]);
                pile.Take(pile.Amount);
            }
        }

        BuildOverRoads(ring);
    }

    /// <summary>Somebody took something out of <paramref name="piece"/> with care, or tore it. What was inside lies there with the last of it, when nobody tore.</summary>
    private void NoteTakenFromCame(DepositState piece, bool withCare)
    {
        if (CameOf(piece.Id) is not CameDeposit came)
        {
            return;
        }

        if (!withCare && !came.IsTorn)
        {
            _came[_came.IndexOf(came)] = came with { IsTorn = true };
        }
        else if (withCare && !came.IsTorn && piece.IsDepleted)
        {
            _came.Remove(came);
            ComingKindRecord kind = ComingRules!.Kinds[came.Kind];
            foreach (GoodAmount found in kind.Find)
            {
                DropPile(found.Good, piece.Position, found.Amount, kind.FindSeconds);
            }
        }
    }

    /// <summary>True for a Good that Deposits which come give or hold, as far as a match without stores has to ask: every Worker carries it, and an HQ takes it when no Station does.</summary>
    internal bool ComesHere(DefinitionId good)
    {
        foreach (ComingKindRecord kind in ComingRules?.Kinds ?? [])
        {
            FillRecord fill = Environment.FindFill(kind.Fill)!;
            if (fill.Good == good || fill.Rough?.Good == good || kind.Find[good] > 0)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsFoundIn(FillRecord fill, DefinitionId good)
    {
        foreach (ComingKindRecord kind in ComingRules!.Kinds)
        {
            if (kind.Fill == fill.Id && kind.Find[good] > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What <paramref name="good"/> out of such a Deposit is for <paramref name="side"/>: a Faction that lives off wrecks and has no use for it makes its own Good of it.</summary>
    internal DefinitionId OnceHome(SideId side, DefinitionId good)
    {
        FactionRecord faction = FactionOf(side);
        return _stores == null && ComesHere(good) && (faction.Wreckage?.Good ?? faction.UnusedGoodsBecome) is DefinitionId instead && !Definitions.GoodsUsedBy(faction).Contains(good) ? instead : good;
    }

    private void WalkComingDeposits(IStateWalker walker)
    {
        if (!HasRings)
        {
            return;
        }

        WalkList<ComingDeposit>(walker, _coming, coming => ComingDeposit.Walk(walker, coming));
        WalkList<CameDeposit>(walker, _came, came => CameDeposit.Walk(walker, came));
        SideWeather.WalkIds(walker, _spared);
        SideWeather.WalkIds(walker, _daring);
        walker.Walk(ref _comingStorm);
        walker.Walk(ref _comingTimes);
        walker.Walk(ref _comingCalls);
        WalkMovingPieces(walker);
    }
}

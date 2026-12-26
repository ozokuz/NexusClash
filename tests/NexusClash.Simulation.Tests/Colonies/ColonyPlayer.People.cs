using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>Who does what: everybody has a job of the plan, and those who are free build, dig, bring Goods to what no Depot serves, and haul.</summary>
internal sealed partial class ColonyPlayer
{
    /// <summary>A job somebody has: at a Station or in a building (<paramref name="At"/>), or free.</summary>
    private readonly record struct Post(string Name, EntityId At);

    private readonly Dictionary<EntityId, Post> _jobs = [];
    private readonly Dictionary<EntityId, long> _told = [];
    private readonly HashSet<ColonyPlan.Job> _enough = [];

    private IEnumerable<UnitState> People() => _match.Units.Concat(_match.UnitsInside).Where(unit => unit is { IsAlive: true, Gathering: not null, Builder: not null, Hero: null } && unit.Side == side);

    private void SendPeople()
    {
        // Whoever stands apart is nobody's to send for now.
        List<UnitState> people = [.. People().Where(unit => unit is { Protest: null, Hurt: null, HasSeized: false } && !unit.IsFlat)];
        long second = _match.Tick / TickRate.TicksPerSecond;
        if (second % 5 == 0)
        {
            Share(people);
            MindHaulers();
        }

        if (_match.IsBellOn(side) || _match.IsStormOn)
        {
            return;
        }

        foreach (UnitState unit in people)
        {
            if (_jobs.TryGetValue(unit.Id, out Post post) && !IsBusy(unit) && _match.Tick - _told.GetValueOrDefault(unit.Id, -10_000) > 12 * TickRate.TicksPerSecond)
            {
                Tell(unit, post);
            }
        }

        Employ([.. people.Where(unit => _jobs.TryGetValue(unit.Id, out Post post) && post.Name == ColonyPlan.Free && !IsBusy(unit) && unit.Crewing.IsNone)]);
        BuyWorkers(people.Count);
    }

    /// <summary>Somebody who eats, charges, fetches air or sleeps is left alone.</summary>
    private bool IsBusy(UnitState unit) => unit.Meal != null || unit.Refuge != null || unit.Hurt != null || unit.Battery is { IsCharging: true } || unit.Air is { IsAway: true } || _match.Fleet!.CartOf(unit.Id) != null;

    /// <summary>Shares the people out over the jobs of the plan, the most urgent first, and moves as few as it can.</summary>
    private void Share(List<UnitState> people)
    {
        foreach (EntityId gone in _jobs.Keys.Except(people.Select(unit => unit.Id)).ToArray())
        {
            _jobs.Remove(gone);
        }

        Dictionary<Post, int> wanted = [];
        int left = people.Count;
        foreach (ColonyPlan.Job job in plan.Jobs[PlanTier])
        {
            if (job.Until < int.MaxValue)
            {
                int stock = Stock(job.Of ?? job.Place);
                if (stock >= job.Until)
                {
                    _enough.Add(job);
                }
                else if (stock < job.Until * 0.7f)
                {
                    _enough.Remove(job);
                }
            }

            if (_enough.Contains(job))
            {
                continue;
            }

            foreach (EntityId at in PlacesOf(job))
            {
                Post post = new(job.Place, at);
                int more = Math.Min(left, job.People - wanted.GetValueOrDefault(post));
                if (more > 0)
                {
                    wanted[post] = wanted.GetValueOrDefault(post) + more;
                    left -= more;
                }
            }
        }

        // Each outer Depot has somebody who hauls there, and whoever is left over is free.
        Post free = new(ColonyPlan.Free, default);
        wanted[free] = wanted.GetValueOrDefault(free) + left;
        List<UnitState> idle = [];
        foreach (IGrouping<Post, UnitState> group in people.Where(unit => _jobs.ContainsKey(unit.Id)).GroupBy(unit => _jobs[unit.Id]).ToArray())
        {
            idle.AddRange(group.Skip(wanted.GetValueOrDefault(group.Key)));
        }

        idle.AddRange(people.Where(unit => !_jobs.ContainsKey(unit.Id)));
        foreach ((Post post, int count) in wanted)
        {
            int missing = count - people.Count(unit => _jobs.TryGetValue(unit.Id, out Post has) && has == post && !idle.Contains(unit));
            for (; missing > 0 && idle.Count > 0; missing--)
            {
                UnitState nearest = idle.MinBy(unit => (unit.Gathering!.HasCargo ? 20f : 0f) + (post.At.IsNone ? 0f : Distance(unit.Position, _match.GetBuilding(post.At).Position)))!;
                idle.Remove(nearest);
                _jobs[nearest.Id] = post;
                _told.Remove(nearest.Id);
            }
        }
    }

    private IEnumerable<EntityId> PlacesOf(ColonyPlan.Job job)
    {
        if (job.Place == ColonyPlan.Free)
        {
            return [default];
        }

        DefinitionId id = new(job.Place);
        BuildingState? station = Standing().FirstOrDefault(building => GatheredAt(building) == id);
        return station != null ? [station.Id] : [.. Standing().Where(building => building.Definition == id && _match.CrewOf(building) != null).Select(building => building.Id)];
    }

    private void Tell(UnitState unit, Post post)
    {
        if (post.Name != ColonyPlan.Free && !_match.Buildings.Any(building => building.Id == post.At && building.IsAlive))
        {
            _jobs.Remove(unit.Id);
            return;
        }

        if (!unit.Crewing.IsNone && unit.Crewing != post.At)
        {
            Submit(MatchOrder.ReleaseCrew(side, unit.Crewing, [unit.Id]));
            return;
        }

        bool isGathering = unit.Gathering!.IsOnLoopingOrder && unit.Gathering.Phase != GatheringPhase.Idle;
        if (post.Name == ColonyPlan.Free)
        {
            if (isGathering && !unit.Gathering.HasCargo)
            {
                Move(unit, Hq.Position + new Vector3(4f, 0f, (unit.Id.Value % 5) - 2f));
            }

            return;
        }

        BuildingState at = _match.GetBuilding(post.At);
        if (GatheredAt(at) != null)
        {
            if (!isGathering || (unit.Gathering.Station != at.Id && unit.Gathering.StationAfterUnload != at.Id))
            {
                Order(MatchOrder.ForUnits(MatchOrderKind.AssignWorker, side, [unit.Id], at.Id), unit);
            }
        }
        else if (unit.Crewing != at.Id)
        {
            Order(MatchOrder.ForUnits(MatchOrderKind.Crew, side, [unit.Id], at.Id), unit);
        }
    }

    private void Order(MatchOrder order, params IEnumerable<UnitState> units)
    {
        foreach (UnitState unit in units)
        {
            _told[unit.Id] = _match.Tick;
        }

        Submit(order);
    }

    private void Move(UnitState unit, Vector3 to) => Order(MatchOrder.GroupMove(MatchOrderKind.Move, side, [unit.Id], to, 1f, 0.5f), unit);

    /// <summary>What the free ones do now: build where Goods lie, bring Goods where nobody else does, dig roads, turn cold Generators, and haul the rest of the time.</summary>
    private void Employ(List<UnitState> free)
    {
        List<UnitState> hands = [.. free.Where(unit => !unit.IsWorking && _match.Stores!.AskOf(unit.Id) == null && _match.Roads!.JobOf(unit.Id) == null)];
        int builders = free.Count(unit => unit.Builder!.Phase != BuilderPhase.Idle);
        int spare = Math.Max(1, (int)(free.Count * 0.6f)) - builders - free.Count(unit => _match.Stores!.AskOf(unit.Id) != null || _match.Roads!.JobOf(unit.Id) != null);
        foreach (BuildingState site in Own().Where(building => building.IsUnderConstruction || building.Works.Planned != UpgradeKind.None).OrderBy(site => site.Id))
        {
            bool isServed = _match.Stores!.CircleOf(site.Id)?.Depot.Building == Hq.Id;
            GoodAmounts due = DueAt(site);
            if (!isServed && due.Count > 0)
            {
                int carriers = free.Count(unit => _match.Stores.AskOf(unit.Id)?.To == site.Id);
                for (; carriers < (site.IsUnderConstruction ? 3 : 1) && spare > 0 && Take(site.Position) is UnitState carrier; carriers++, spare--)
                {
                    Order(MatchOrder.Carry(side, [carrier.Id], site.Id), carrier);
                }
            }

            int busy = free.Count(unit => unit.Builder!.ConstructionSite == site.Id && unit.Builder.Phase != BuilderPhase.Idle);
            int useful = !site.IsUnderConstruction ? 0 : due.Count == 0 ? 3 : _match.HasGoodsToBuild(site) ? 1 : 0;
            for (; busy < useful && spare > 0 && Take(site.Position) is UnitState builder; busy++, spare--)
            {
                Order(MatchOrder.ForUnits(MatchOrderKind.Build, side, [builder.Id], site.Id), builder);
            }
        }

        if (_match.Roads!.PlansOf(side).Count > 0)
        {
            int plan = _match.Roads.PlansOf(side).Keys.Min();
            int digging = free.Count(unit => _match.Roads.JobOf(unit.Id) != null);
            Vector3 place = _match.Roads.CenterOf(plan);
            for (; digging < 2 && spare > 0 && Take(place) is UnitState digger; digging++, spare--)
            {
                Order(MatchOrder.WorkOnRoads(side, [digger.Id], (plan % _match.BuildGrid.CellsX, plan / _match.BuildGrid.CellsX)), digger);
            }
        }

        foreach (BuildingState generator in Standing().Where(building => building.Power.IsCold && _match.CountAtWheel(building, withComing: true) == 0))
        {
            if (Take(generator.Position) is UnitState first && Take(generator.Position) is UnitState second)
            {
                Order(MatchOrder.ForUnits(MatchOrderKind.StartGenerator, side, [first.Id, second.Id], generator.Id), first, second);
            }
        }

        foreach (BuildingState depot in Standing("depot"))
        {
            int there = free.Count(unit => _match.Stores!.DepotOfHauler(unit.Id) == depot.Id || (Distance(unit.Position, depot.Position) < CircleReach && !unit.IsWorking));
            if (there == 0 && free.Count > 3 && Take(depot.Position) is UnitState hauler && _match.Tick - _sent.GetValueOrDefault(depot.Id, -10_000) > 40 * TickRate.TicksPerSecond)
            {
                _sent[depot.Id] = _match.Tick;
                Move(hauler, depot.Position + new Vector3(0f, 0f, 3.5f));
            }
        }

        // What lies at a Depot without a line, and is short at home, is carried there by hand.
        foreach (BuildingState station in Standing().Where(building => GatheredAt(building) != null))
        {
            DefinitionId good = GatheredAt(station)!.Value;
            if (Stock(good) < 30 && _match.Stores!.CircleOf(station.Id)?.Depot is { Depot: GoodsStore there } depot && depot.Building is EntityId from && from != Hq.Id && _match.Stores.HeldIn(there)[good] >= 4
                && !_match.Fleet!.Lines.Any(line => line.From == from && line.Good == good && _match.Fleet.CountOn(line) > 0)
                && free.Count(unit => _match.Stores.AskOf(unit.Id) is { } ask && ask.From == from && ask.To == Hq.Id) < 2 && Take(_match.GetBuilding(from).Position) is UnitState porter)
            {
                Order(MatchOrder.Carry(side, [porter.Id], Hq.Id, from, good), porter);
            }
        }

        UnitState? Take(Vector3 near)
        {
            UnitState? nearest = hands.MinBy(unit => Distance(unit.Position, near) + (_match.Stores!.HaulOf(unit.Id) == null ? 0f : 15f));
            if (nearest != null)
            {
                hands.Remove(nearest);
            }

            return nearest;
        }
    }

    private readonly Dictionary<EntityId, long> _sent = [];

    private void MindHaulers()
    {
        foreach (BuildingState depot in Standing().Where(building => building.Id == Hq.Id || building.Definition == new DefinitionId("depot")))
        {
            int haulers = depot.Id == Hq.Id ? _match.Mode.Stores!.MaxHaulers : 1;
            if (_match.Stores!.At(depot.Id) is BuildingStores at && at.Haulers != haulers)
            {
                Submit(MatchOrder.SetHaulers(side, depot.Id, haulers));
            }
        }
    }

    /// <summary>One more Worker at a time from each factory for them, up to the Unit cap.</summary>
    private void BuyWorkers(int count)
    {
        DefinitionId worker = _match.FactionOf(side).OpeningUnits[0].Unit;
        foreach (BuildingState factory in Standing().Where(building => _match.Definitions.GetBuilding(building.Definition).Produces.Contains(worker)))
        {
            if (count < _match.UnitCapOf(side) && factory.ProductionBuilding is { HasActiveBuild: false, Waiting.Count: 0 })
            {
                Submit(MatchOrder.EnqueueUnit(side, factory.Id, worker));
            }
        }
    }
}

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
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>Who does what: everybody has a job of the plan, and those who are free build, dig, bring Goods to what no Depot serves, and haul.</summary>
internal sealed partial class ColonyPlayer
{
    /// <summary>A job somebody has: at a Station or in a building (<paramref name="At"/>), or free.</summary>
    private readonly record struct Post(string Name, EntityId At);

    private readonly Dictionary<EntityId, Post> _jobs = [];
    private readonly Dictionary<EntityId, long> _told = [];
    private readonly Dictionary<ColonyPlan.Job, int> _enough = [];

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

        Employ([.. people.Where(unit => _jobs.TryGetValue(unit.Id, out Post post) && post.Name == ColonyPlan.Free && !IsBusy(unit) && CrewOf(unit).IsNone)]);
        BuyWorkers(people.Count);
    }

    /// <summary>The building it works in or is on its way to for that; <see cref="IsBusy"/> tells of those who are inside for another reason.</summary>
    private static EntityId CrewOf(UnitState unit) => unit.Inside.IsNone ? unit.Crewing : unit.Inside;

    /// <summary>Somebody who eats, charges, fetches air or sleeps is left alone.</summary>
    private bool IsBusy(UnitState unit) => (unit.NeedTrip != null && Meals > 0) || unit.Refuge != null || unit.Hurt != null || unit.Battery is { IsCharging: true } || unit.Air is { IsAway: true } || _match.Fleet!.CartOf(unit.Id) != null;

    private int Meals => Stock("rations") + Stock("bread") + Stock("paste");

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
            if (job.Until < int.MaxValue && !PlacesOf(job).Any(at => WantsWasteOf(_match.GetBuilding(at))))
            {
                int stock = StockFor(job);
                if (stock < _enough.GetValueOrDefault(job, -1))
                {
                    _enough.Remove(job);
                }
                else if (stock >= job.Until)
                {
                    _enough.TryAdd(job, (int)(job.Until * 0.8f));
                }

                // More of it would only lie in the tray.
                if (stock >= 8 && PlacesOf(job).ToArray() is { Length: > 0 } places && places.All(at => _match.WhyStopped(_match.GetBuilding(at))?.Steps[0].Kind == ReasonKind.OutTrayFull))
                {
                    continue;
                }
            }

            // Workshops leave what the next Station costs.
            if ((_enough.ContainsKey(job) && !PlacesOf(job).Any(at => WantsWasteOf(_match.GetBuilding(at)))) || (Tier > 0 && ((job.Of == "metal" && Stock("ore") < 12) || (job.Of == "planks" && Stock("wood") + Stock("petrified_wood") < 20))))
            {
                continue;
            }

            foreach (EntityId at in PlacesOf(job))
            {
                Post post = new(job.Place, at);
                int places = !at.IsNone && _match.CrewOf(_match.GetBuilding(at)) != null ? _match.PlacesOf(_match.GetBuilding(at)) : int.MaxValue;
                int more = Math.Min(left, Math.Min(places, job.People) - wanted.GetValueOrDefault(post));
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

    /// <summary>How much there is of what a job is for, where it is needed: in the HQ, or in the Depot beside it when it is used up there and no line takes it away.</summary>
    private int StockFor(ColonyPlan.Job job)
    {
        DefinitionId good = new(job.Of ?? job.Place);
        return PlacesOf(job).Select(at => _match.Stores!.CircleOf(at)?.Depot).FirstOrDefault() is { Depot: GoodsStore there } depot && depot.Building != Hq.Id
            && _match.Fleet!.Lines.All(line => line.From != depot.Building || line.Good != good) ? _match.Stores!.HeldIn(there)[good] : Stock(good);
    }

    private IEnumerable<EntityId> PlacesOf(ColonyPlan.Job job)
    {
        if (job.Place == ColonyPlan.Free)
        {
            return [default];
        }

        DefinitionId id = new(job.Place);
        BuildingState[] stations = [.. Standing().Where(building => GatheredAt(building) == id)];
        return stations.Length > 0 ? [.. stations.Where(building => !IsDugOut(building, 0)).Take(2).Select(building => building.Id)] : [.. Standing().Where(building => building.Definition == id && _match.CrewOf(building) != null).Select(building => building.Id)];
    }

    private void Tell(UnitState unit, Post post)
    {
        if (post.Name != ColonyPlan.Free && !_match.Buildings.Any(building => building.Id == post.At && building.IsAlive))
        {
            _jobs.Remove(unit.Id);
            return;
        }

        EntityId crew = CrewOf(unit);
        if (!crew.IsNone && crew != post.At)
        {
            Submit(MatchOrder.ReleaseCrew(side, crew, [unit.Id]));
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
        else if (crew != at.Id)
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
        List<UnitState> hands = [.. free.Where(unit => !unit.IsWorking && _match.WheelOf(unit.Id).IsNone && _match.Stores!.AskOf(unit.Id) == null && _match.Roads!.JobOf(unit.Id) == null)];
        int builders = free.Count(unit => unit.Builder!.Phase != BuilderPhase.Idle);
        int spare = Math.Max(1, free.Count <= 6 ? free.Count - 1 : (int)(free.Count * 0.7f)) - builders - free.Count(unit => _match.Stores!.AskOf(unit.Id) != null || _match.Roads!.JobOf(unit.Id) != null);
        foreach (BuildingState site in Own().Where(building => building.IsUnderConstruction || building.Works.Planned != UpgradeKind.None).OrderBy(site => site.Id))
        {
            bool isServed = _match.Stores!.CircleOf(site.Id)?.Depot.Building == Hq.Id;
            GoodAmounts due = DueAt(site);
            if (!isServed && due.Count > 0)
            {
                int carriers = free.Count(unit => _match.Stores.AskOf(unit.Id)?.To == site.Id);
                foreach (GoodAmount cost in due.Where(cost => Stock(cost.Good) > 0))
                {
                    for (int each = 0; each < 2 && carriers < (site.IsUnderConstruction ? 4 : 1) && each * _match.Mode.Stores!.HandLoad < cost.Amount && spare > 0 && Take(site.Position) is UnitState carrier; each++, carriers++, spare--)
                    {
                        Order(MatchOrder.Carry(side, [carrier.Id], site.Id, Hq.Id, cost.Good), carrier);
                    }
                }
            }

            int busy = free.Count(unit => unit.Builder!.ConstructionSite == site.Id && unit.Builder.Phase != BuilderPhase.Idle);
            int useful = !site.IsUnderConstruction ? 0 : due.Count == 0 ? 3 : _match.HasGoodsToBuild(site) ? 1 : 0;
            for (; busy < useful && spare > 0 && Take(site.Position) is UnitState builder; busy++, spare--)
            {
                Order(MatchOrder.ForUnits(MatchOrderKind.Build, side, [builder.Id], site.Id), builder);
            }
        }

        // A Commons that no Depot serves gets by hand what there is most of.
        DefinitionId treat = _shelf.Count > 0 ? _shelf.MaxBy(Stock) : default;
        foreach (BuildingState commons in Standing("commons").Where(building => _match.Stores!.CircleOf(building.Id) == null && _shelf.Count > 0 && Stock(treat) > 0 && !free.Any(unit => _match.Stores.AskOf(unit.Id)?.To == building.Id)))
        {
            if (_match.WhyStopped(commons) != null && Take(commons.Position) is UnitState porter)
            {
                Order(MatchOrder.Carry(side, [porter.Id], commons.Id, Hq.Id, treat), porter);
            }
        }

        // So does a Cart Yard that found its place at another Depot, for the Carts that are ordered there.
        foreach (BuildingState yard in Standing("cart_yard").Where(building => _match.Stores!.CircleOf(building.Id)?.Depot.Building != Hq.Id && _match.Fleet!.YardOf(building.Id) is { Wanted: > 0 }))
        {
            foreach (GoodAmount price in _match.Mode.Carts!.Price.Where(price => Stock(price.Good) > 0 && _match.Stores!.HeldIn(_match.Stores.At(yard.Id)!.InTray!)[price.Good] < price.Amount
                && free.Count(unit => _match.Stores!.AskOf(unit.Id) is { } ask && ask.To == yard.Id && ask.Good == price.Good) < 2))
            {
                if (Take(yard.Position) is UnitState porter)
                {
                    Order(MatchOrder.Carry(side, [porter.Id], yard.Id, Hq.Id, price.Good), porter);
                }
            }
        }

        // It mends with whatever there is most of that mends.
        DefinitionId mends = _match.Mode.Supply!.MendGoods.MaxBy(Stock);
        foreach (BuildingState broken in Standing().Where(building => building.Conditions.IsBroken && Stock(mends) > 0 && !free.Any(unit => _match.Stores!.AskOf(unit.Id)?.To == building.Id)))
        {
            if (spare > 0 && Take(broken.Position) is UnitState mender)
            {
                spare--;
                Order(MatchOrder.Carry(side, [mender.Id], broken.Id, Hq.Id, mends), mender);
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

        // Whoever is flat stands about until a friend gives it some charge.
        foreach (UnitState flat in People().Where(unit => unit.IsFlat && unit.Inside.IsNone && _match.Tick - _told.GetValueOrDefault(unit.Id, -10_000) > 20 * TickRate.TicksPerSecond))
        {
            if (hands.Where(unit => unit.Battery is { } battery && battery.Charge * 2 > battery.Full).MinBy(unit => Distance(unit.Position, flat.Position)) is UnitState friend)
            {
                hands.Remove(friend);
                _told[flat.Id] = _match.Tick;
                Order(MatchOrder.ForUnits(MatchOrderKind.GiveCharge, side, [friend.Id], flat.Id), friend);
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
        foreach (BuildingStores depot in _match.Stores!.Buildings.Where(at => at.Side == side && at.Depot != null && at.Building != Hq.Id).ToArray())
        {
            foreach (GoodAmount lies in _match.Stores.HeldIn(depot.Depot!).Where(lies => lies.Amount >= 4 && Stock(lies.Good) < 20 && _atHome.Contains(lies.Good)))
            {
                if (!_match.Fleet!.Lines.Any(line => line.From == depot.Building && line.Good == lies.Good && _match.Fleet.CountOn(line) > 0)
                    && free.Count(unit => _match.Stores.AskOf(unit.Id) is { } ask && ask.From == depot.Building && ask.To == Hq.Id) < 2 && Take(depot.Position) is UnitState porter)
                {
                    Order(MatchOrder.Carry(side, [porter.Id], Hq.Id, depot.Building, lies.Good), porter);
                }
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

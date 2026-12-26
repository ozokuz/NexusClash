using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// Keeps the Workers of a Bot in business at work: a builder for every site, then everyone where they bring most (<see cref="WorkPlan"/>). A Worker with a
/// job keeps it unless another brings clearly more. It also sends the one that looks for Deposits.
/// </summary>
internal sealed class WorkDirector
{
    private readonly Dictionary<EntityId, double> _since = [];
    private readonly List<Job> _jobs = [];
    private readonly List<UnitState> _idle = [];
    private readonly Dictionary<EntityId, int> _jobOf = [];
    private readonly HashSet<Vector3> _looked = [];
    private readonly Dictionary<EntityId, double> _toggled = [];
    private readonly Dictionary<EntityId, double> _readsUntil = [];
    private readonly List<EntityId> _visitors = [];
    private WorkPlan? _plan;
    private WorkPlan? _now;
    private EntityId _scout;
    private Vector3 _scoutGoal;
    private double _nextMoveAt;

    /// <summary>What the bases make and use a minute as the Workers stand now.</summary>
    public WorkPlan Now => _now ?? throw new InvalidOperationException("Nobody was given work yet.");

    /// <summary>What one more or one less Worker makes a minute, as far as they are all well placed.</summary>
    public double LastHand => _plan?.LastHand ?? 0d;

    /// <summary>The jobs in what stands.</summary>
    public IReadOnlyList<Job> Jobs => _jobs;

    /// <summary>Counts who does what, without an Order.</summary>
    public void Look(BusinessWorld world, IReadOnlyList<Pace> always)
    {
        _jobs.Clear();
        foreach (OwnBase home in world.Bases)
        {
            JobBook.AddJobs(world, home, planned: false, _jobs);
        }

        _now ??= new WorkPlan(world.Outlook);
        _now.Open(_jobs, always);
        _jobOf.Clear();
        _idle.Clear();
        for (int i = 0; i < _jobs.Count; i++)
        {
            Job job = _jobs[i];
            if (job.RunsItself && world.Match.GetBuilding(job.Building).AutomaticFactory?.IsPaused != true)
            {
                _now.Add(i, 1);
            }
        }

        foreach (OwnBase home in world.Bases)
        {
            foreach (UnitState worker in home.Workers)
            {
                int index = IndexOf(PlaceOf(worker));
                if (index >= 0)
                {
                    _jobOf[worker.Id] = index;
                    _now.Add(index, 1);
                }
                else if (IsFree(world, worker))
                {
                    _idle.Add(worker);
                }
            }
        }
    }

    public void Tick(BusinessWorld world, IReadOnlyList<Pace> always)
    {
        BringBack(world);
        SendBuilders(world);
        SendScout(world);
        Look(world, always);
        RunFactories(world);
        _plan ??= new WorkPlan(world.Outlook);
        _plan.Open(_jobs, always);
        _plan.Fill(HandsOf(world));
        foreach (UnitState worker in _idle)
        {
            Employ(world, worker);
        }

        if (world.Seconds >= _nextMoveAt)
        {
            _nextMoveAt = world.Seconds + 1d;
            foreach (OwnBase home in world.Bases)
            {
                MoveOne(world, home);
            }
        }
    }

    /// <summary>The Worker of <paramref name="home"/> best sent to <paramref name="point"/>: a free one, or else one that gathers; null when nobody can go.</summary>
    /// <param name="onlyUnladen">Leaves out those that carry something: were its Station gone when they come back, they could do nothing with it, and no other work either.</param>
    public UnitState? Nearest(BusinessWorld world, OwnBase home, Vector3 point, bool onlyUnladen = false)
    {
        UnitState? nearest = null;
        float best = float.PositiveInfinity;
        foreach (UnitState worker in home.Workers)
        {
            if (!worker.Inside.IsNone || IsOnErrand(world, worker) || (onlyUnladen && worker.Gathering!.HasCargo))
            {
                continue;
            }

            float meters = BotWorld.HorizontalDistance(worker.Position, point)
                + (PlaceOf(worker).IsNone ? 0f : world.Rules.BusyWorkerMeters) + (worker.Gathering!.HasCargo ? world.Rules.LadenWorkerMeters : 0f);
            if (meters < best)
            {
                (nearest, best) = (worker, meters);
            }
        }

        return nearest;
    }

    /// <summary>Sends a Worker to stand at <paramref name="place"/> for <paramref name="seconds"/> besides the way there, or only to look and turn back when that is 0; false when nobody can go.</summary>
    public bool SendReader(BusinessWorld world, Vector3 place, double seconds)
    {
        if (Nearest(world, world.Home, place, onlyUnladen: true) is not UnitState reader || !world.Does(MatchOrder.GroupMove(MatchOrderKind.Move, reader.Side, [reader.Id], place, -1f, 0.5f)))
        {
            return false;
        }

        _readsUntil[reader.Id] = world.Seconds + seconds + (BotWorld.HorizontalDistance(reader.Position, place) * world.Rules.ErrandWayPerMille / 1000d / world.Home.WorkerSpeed);
        if (seconds <= 0d)
        {
            _visitors.Add(reader.Id);
        }

        return true;
    }

    /// <summary>Calls back whoever has looked at what it was sent to see: one that stayed among a rival's buildings could be built in.</summary>
    private void BringBack(BusinessWorld world)
    {
        for (int i = _visitors.Count - 1; i >= 0; i--)
        {
            if (world.Match.TryGetUnit(_visitors[i], out UnitState visitor) && visitor.IsAlive && visitor.Mover.IsMoving)
            {
                continue;
            }

            if (visitor is { IsAlive: true } && world.Home.Hq is BuildingState hq)
            {
                world.Does(MatchOrder.GroupMove(MatchOrderKind.Move, visitor.Side, [visitor.Id], hq.Position, -1f, 0.5f));
            }

            _readsUntil.Remove(_visitors[i]);
            _visitors.RemoveAt(i);
        }
    }

    /// <summary>True while <paramref name="worker"/> does something it should finish: a stake, a site, a race, something to read or a look around.</summary>
    public bool IsOnErrand(BusinessWorld world, UnitState worker) =>
        worker.Id == _scout || !worker.Builder!.ConstructionSite.IsNone || world.Match.StakeErrandOf(worker.Id) != null || world.Match.RaceOf(worker.Id) != null || world.Match.DeliveryOf(worker.Id) != null || world.Match.IsAtGlade(worker.Id)
        || (_readsUntil.TryGetValue(worker.Id, out double until) && world.Seconds < until);

    private bool IsFree(BusinessWorld world, UnitState worker) => PlaceOf(worker).IsNone && !IsOnErrand(world, worker);

    /// <summary>The building <paramref name="worker"/> works in or for; none without one.</summary>
    private static EntityId PlaceOf(UnitState worker) =>
        !worker.Inside.IsNone ? worker.Inside
        : !worker.Crewing.IsNone ? worker.Crewing
        : !worker.Gathering!.StationAfterUnload.IsNone ? worker.Gathering.StationAfterUnload
        : worker.Gathering.Phase != GatheringPhase.Idle && !worker.Gathering.IsOneTimeDelivery ? worker.Gathering.Station
        : EntityId.None;

    private static int[] HandsOf(BusinessWorld world)
    {
        int[] hands = new int[SideIds.All.Count];
        foreach (OwnBase home in world.Bases)
        {
            hands[(int)home.Side] = home.Workers.Count;
        }

        return hands;
    }

    private int IndexOf(EntityId building) => building.IsNone ? -1 : _jobs.FindIndex(job => job.Building == building);

    private void SendBuilders(BusinessWorld world)
    {
        foreach (OwnBase home in world.Bases)
        {
            foreach (BuildingState site in home.Buildings)
            {
                if (site.IsUnderConstruction && site.Builders.Count == 0 && Nearest(world, home, site.Position) is UnitState builder)
                {
                    world.Submit(MatchOrder.ForUnits(MatchOrderKind.Build, home.Side, [builder.Id], site.Id));
                }
            }
        }
    }

    /// <summary>Stops a factory that runs by itself when it uses up more than it makes, and starts it again once that has changed.</summary>
    private void RunFactories(BusinessWorld world)
    {
        for (int i = 0; i < _jobs.Count; i++)
        {
            Job job = _jobs[i];
            if (world.Match.GetBuilding(job.Building).AutomaticFactory is not { } factory)
            {
                continue;
            }

            if (!job.RunsItself)
            {
                // It ran without a crew until lately.
                if (factory.IsPaused && _toggled.Remove(job.Building))
                {
                    world.Submit(MatchOrder.ForBuilding(MatchOrderKind.PauseAutomaticFactory, job.Side, job.Building, 0));
                }

                continue;
            }

            double gain = factory.IsPaused ? Now.GainOf(job, 1) : -Now.GainOf(job, -1);
            if (_toggled.TryGetValue(job.Building, out double at) && world.Seconds - at < world.Rules.SettleInSeconds)
            {
                continue;
            }

            if (factory.IsPaused ? gain > world.Rules.MoveGain : gain < -world.Rules.MoveGain)
            {
                world.Submit(MatchOrder.ForBuilding(MatchOrderKind.PauseAutomaticFactory, job.Side, job.Building, factory.IsPaused ? 0 : 1));
                _toggled[job.Building] = world.Seconds;
            }
        }
    }

    /// <summary>Gives <paramref name="worker"/> the job the plan is shortest of, or any where it is of use.</summary>
    private void Employ(BusinessWorld world, UnitState worker)
    {
        Span<bool> refused = stackalloc bool[_jobs.Count];
        for (int tries = 0; tries < 4; tries++)
        {
            int best = -1;
            double most = 0d;
            for (int i = 0; i < _jobs.Count; i++)
            {
                Job job = _jobs[i];
                if (job.RunsItself || job.Side != worker.Side || refused[i] || Now.Hands[i] >= job.Most)
                {
                    continue;
                }

                bool isShort = Now.Hands[i] < _plan!.Hands[i];
                double gain = Now.GainOf(job, 1);
                // The plan sees what a chain brings together; one step of it alone may bring nothing yet.
                double score = isShort ? SimMath.Max(1d, gain) + 10_000d : gain;
                if (score > most)
                {
                    (best, most) = (i, score);
                }
            }

            if (best < 0)
            {
                return;
            }

            if (Send(world, worker, best))
            {
                return;
            }

            refused[best] = true;
        }
    }

    private bool Send(BusinessWorld world, UnitState worker, int index)
    {
        Job job = _jobs[index];
        MatchOrderKind kind = world.Match.TryGetStationGood(job.Building, out _) ? MatchOrderKind.AssignWorker : MatchOrderKind.Crew;
        if (!world.Does(MatchOrder.ForUnits(kind, job.Side, [worker.Id], job.Building)))
        {
            return false;
        }

        Now.Add(index, 1);
        _jobOf[worker.Id] = index;
        _since[worker.Id] = world.Seconds;
        return true;
    }

    /// <summary>Moves one Worker of <paramref name="home"/> from where the plan has too many to where it wants more, when that brings enough.</summary>
    private void MoveOne(BusinessWorld world, OwnBase home)
    {
        UnitState? moved = null;
        int target = -1;
        double most = world.Rules.MoveGain;
        foreach (UnitState worker in home.Workers)
        {
            if (!_jobOf.TryGetValue(worker.Id, out int from) || Now.Hands[from] <= _plan!.Hands[from] || IsOnErrand(world, worker)
                || world.Seconds - _since.GetValueOrDefault(worker.Id, 0d) < world.Rules.SettleInSeconds)
            {
                continue;
            }

            double lost = Now.GainOf(_jobs[from], -1);
            if (lost > most && !worker.Inside.IsNone)
            {
                // Its work uses up more than it makes.
                (moved, target, most) = (worker, -1, lost);
            }

            for (int i = 0; i < _jobs.Count; i++)
            {
                if (_jobs[i].Side == home.Side && !_jobs[i].RunsItself && Now.Hands[i] < _plan.Hands[i])
                {
                    // Near enough: what the two do to each other's Goods is left out.
                    double gain = SimMath.Max(Now.GainOf(_jobs[i], 1), _plan.LastHand) + lost;
                    if (gain > most)
                    {
                        (moved, target, most) = (worker, i, gain);
                    }
                }
            }
        }

        if (moved == null)
        {
            return;
        }

        _since[moved.Id] = world.Seconds;
        if (!moved.Inside.IsNone)
        {
            // It comes out now and gets its new job as an idle Worker in the next decision.
            world.Submit(MatchOrder.ReleaseCrew(home.Side, moved.Inside, [moved.Id]));
            return;
        }

        Now.Add(_jobOf[moved.Id], -1);
        Send(world, moved, target);
    }

    /// <summary>Early on, one Worker walks round the base to where nobody has looked, as only Deposits the Bot has seen are of use to it.</summary>
    private void SendScout(BusinessWorld world)
    {
        const float There = 3f;
        OwnBase home = world.Home;
        UnitState? scout = home.Workers.Find(worker => worker.Id == _scout);
        if (world.Seconds > world.Rules.ScoutUntilSeconds || home.Workers.Count < world.Rules.ScoutFromWorkers || home.Hq == null)
        {
            if (scout != null && scout.Mover.IsMoving)
            {
                world.Submit(MatchOrder.GroupMove(MatchOrderKind.Move, home.Side, [scout.Id], scout.Position, -1f, 0.5f));
            }

            _scout = EntityId.None;
            return;
        }

        if (scout != null && scout.Mover.IsMoving && BotWorld.HorizontalDistance(scout.Position, _scoutGoal) > There)
        {
            return;
        }

        scout ??= Nearest(world, home, home.Hq.Position);
        if (scout == null || FindUnseen(world, home, scout.Position) is not Vector3 goal)
        {
            _scout = EntityId.None;
            return;
        }

        if (world.Does(MatchOrder.GroupMove(MatchOrderKind.Move, home.Side, [scout.Id], goal, -1f, 0.5f)))
        {
            _scout = scout.Id;
            _scoutGoal = goal;
            _looked.Add(goal);
        }
        else
        {
            _looked.Add(goal);
            _scout = EntityId.None;
        }
    }

    /// <summary>The nearest point to <paramref name="from"/> within the Bot's reach of its HQ that its Team has never seen; null when there is none.</summary>
    private Vector3? FindUnseen(BusinessWorld world, OwnBase home, Vector3 from)
    {
        const int Step = 6;
        FogOfWar fog = world.Match.Fog;
        if (!fog.Enabled)
        {
            return null;
        }

        IReadOnlyList<VisibilityState> cells = fog.TeamOf(home.Side).Cells;
        Vector3? best = null;
        float least = float.PositiveInfinity;
        for (int z = Step / 2; z < fog.Height; z += Step)
        {
            for (int x = Step / 2; x < fog.Width; x += Step)
            {
                if (cells[fog.CellIndex(x, z)] != VisibilityState.Unexplored)
                {
                    continue;
                }

                Vector3 point = world.Match.BuildGrid.CellCenter(x, z);
                if (_looked.Contains(point))
                {
                    continue;
                }

                float way = home.FromHq(point);
                float meters = BotWorld.HorizontalDistance(from, point) + (way * (world.Rules.ScoutHomePerMille / 1000f));
                if (way <= world.Rules.Reach && meters < least)
                {
                    (best, least) = (point, meters);
                }
            }
        }

        return best;
    }
}

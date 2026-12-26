using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tiers;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Tests.Colonies;

/// <summary>
/// A player of Long Combined in code: it follows a <see cref="ColonyPlan"/> from an Outpost to a Capital and gives nothing but Orders, once a second. It fights nobody. It writes down when it
/// reached each Tier and what it waited for until then.
/// </summary>
internal sealed partial class ColonyPlayer(SideId side, ColonyPlan plan) : IOrderSource
{
    private const float BellSeconds = 50f;
    private const int MostSites = 3;

    private readonly Dictionary<string, int> _waited = [];
    private readonly List<string> _refused = [];
    private Match _match = null!;
    private IOrderSink _sink = null!;

    /// <summary>The tick of each Tier it reached.</summary>
    public List<(int Tier, long Tick, string Waited)> Reached { get; } = [];

    /// <summary>What it was told no to, the last ones.</summary>
    public IEnumerable<string> Refused => _refused.TakeLast(20).Distinct();

    public string WaitsFor => Waiting();

    private int Tier => _match.TierStateOf(side)!.Tier;

    private int PlanTier => Math.Min(Tier, plan.Builds.Length - 1);

    private BuildingState Hq => _match.GetBuilding(_match.TierStateOf(side)!.Hq);

    public void Produce(Match match, MatchOrderPhase phase, IOrderSink sink)
    {
        if (phase != MatchOrderPhase.BetweenTicks || match.Tick % TickRate.TicksPerSecond != (int)side || match.TierStateOf(side) is not { Hq.IsNone: false })
        {
            return;
        }

        (_match, _sink) = (match, sink);
        NoteTier();
        MindWeather();
        SendPeople();
        if (match.Weather!.Phase != WeatherPhase.Storm && !match.IsBellOn(side))
        {
            Build();
            LayWays();
        }

        if (match.Tick / TickRate.TicksPerSecond % 5 == 0)
        {
            MindHomes();
            MindMachines();
            MindTier();
        }

        _waited[Waiting()] = _waited.GetValueOrDefault(Waiting()) + 1;
    }

    /// <summary>How the colony is, in a line.</summary>
    public string State()
    {
        string goods = string.Join(" ", _match.Stores!.Goods.Select(good => (good, Stock(good))).Where(each => each.Item2 > 0).Select(each => $"{each.good} {each.Item2}"));
        string sites = string.Join(" ", Own().Where(building => building.IsUnderConstruction).Select(site => site.Definition));
        string jobs = string.Join(" ", _jobs.Values.CountBy(job => job.Name).Select(job => $"{job.Key}:{job.Value}"));
        string stopped = string.Join("; ", Own().Select(building => (building, Why: _match.WhyStopped(building))).Where(each => each.Why != null)
            .Select(each => $"{each.building.Definition} {string.Join("<", each.Why!.Steps.Select(step => $"{step.Kind} {step.Good}"))}"));
        return $"{_match.Tick / TickRate.TicksPerSecond / 60f:0.0} min {side} Tier {Tier}, {People().Count()} people, mood {_match.MoodOf(side)?.Step}, waits for {Waiting()}. Goods {goods}. Sites {sites}. Jobs {jobs}. Carts "
            + $"{string.Join(" ", _match.Fleet!.Carts.Where(cart => cart.Side == side).CountBy(cart => cart.Activity).Select(each => $"{each.Key}:{each.Value}"))} for {_match.Fleet.Lines.Count(line => line.Side == side)} lines. Stopped: {stopped}"
            + $" ROADS {_match.Roads!.PlansOf(side).Count} plans, heaps {string.Join(",", Own().Where(b => b.Definition.Value == "waste_heap").Select(b => (b.IsUnderConstruction ? "site" : "") + string.Join("+", _match.Stores.At(b.Id)?.Heap?.HeldOf([.. _match.Stores.Goods]) ?? [])))} lines {string.Join(",", _match.Fleet.Lines.Where(l => l.Side == side).Select(l => $"{l.Good}:{l.From}>{l.To}"))} joined {string.Join(",", Standing("depot").Select(d => $"{d.Id}:{_joined.Contains(d.Id)}"))}"
            + $"\n  Carts at: {string.Join("; ", _match.Fleet.Carts.Where(c => c.Side == side && c.Activity == NexusClash.Simulation.Carts.CartActivity.NoRoad).Select(c => $"{c.Position.X:0},{c.Position.Z:0} at {c.At} goal {c.Goal} {(_match.Buildings.FirstOrDefault(b => b.Id == c.At)?.Definition)} load {c.Load} line {c.Line} place {c.Place}"))}"
            + Doing() + (Waiting().StartsWith("a place") ? Map() : "");
    }

    /// <summary>What those with a job in a building do who aren't in it, for whoever looks for the reason.</summary>
    private string Doing() => "\n  Late: " + string.Join("; ", People().Where(unit => _jobs.TryGetValue(unit.Id, out Post post) && !post.At.IsNone && unit.Inside != post.At && GatheredAt(_match.GetBuilding(post.At)) == null).Take(8)
        .Select(unit => $"{_jobs[unit.Id].Name} {(unit.IsWorking ? "works" : "")} {unit.Builder!.Phase} {unit.Gathering!.Phase} crew {unit.Crewing} busy {IsBusy(unit)} queue {unit.Queue.Count} ask {_match.Stores!.AskOf(unit.Id)?.To} haul {_match.Stores.DepotOfHauler(unit.Id)} in {unit.Inside} air {unit.Air != null} at {unit.Position.X:0},{unit.Position.Z:0} told {_told.GetValueOrDefault(unit.Id) / 30}"));

    private string Map()
    {
        System.Text.StringBuilder map = new("\n");
        int w = _match.BuildGrid.CellsX;
        for (int z = 0; z < _match.Roads!.Codes.Length / w; z++)
        {
            for (int x = 0; x < w; x++)
            {
                Vector3 at = _match.Roads.CenterOf((z * w) + x);
                if (Distance(at, Hq.Position) > 48f) { continue; }
                BuildingState? on = _match.Buildings.FirstOrDefault(b => Math.Abs(b.Position.X - at.X) <= b.Footprint.X / 2 && Math.Abs(b.Position.Z - at.Z) <= b.Footprint.Y / 2);
                map.Append(on != null ? on.Definition.Value is "depot" or "elaran_hq" or "hq" ? '#' : on.Definition.Value is "cart_yard" ? 'Y' : 'b' : _match.Roads.At((z * w) + x).Kind != NexusClash.Simulation.Roads.RoadKind.None ? '=' : _match.Deposits.Any(d => !d.IsDepleted && Distance(d.Position, at) < 1f) ? 'd' : '.');
            }
            map.Append('\n');
        }
        return map.ToString();
    }

    private void Submit(MatchOrder order)
    {
        OrderOutcome outcome = _sink.Submit(side, order);
        if (!outcome.Applied)
        {
            _refused.Add($"{order.Kind} {order.Definition} {outcome.Rejection}");
        }
    }

    /// <summary>What it waited for since the last Tier, in minutes, the longest first.</summary>
    public string Waited => string.Join(", ", _waited.OrderByDescending(each => each.Value).Where(each => each.Value >= 15).Select(each => $"{each.Value / 60f:0.0} {each.Key}"));

    private int? _noted;

    private void NoteTier()
    {
        if (_noted is not int noted)
        {
            _noted = Tier;
        }
        else if (noted < Tier)
        {
            Reached.Add((Tier, _match.Tick, Waited));
            _waited.Clear();
            _noted = Tier;
        }
    }

    /// <summary>Rings the bell late in the Omen, and has the power off for as long as a Storm would burn something out.</summary>
    private void MindWeather()
    {
        if (_match.SecondsToStorm is > 0f and <= BellSeconds && _match.PhaseFor(side) != WeatherPhase.Calm && !_match.IsBellOn(side))
        {
            Submit(MatchOrder.Bell(side, rings: true));
        }

        bool isOff = _match.IsSwitchedOff(side);
        if (_match.IsOverloading ? !isOff && _match.CanBurnOut(side) : isOff)
        {
            Submit(MatchOrder.SwitchPower(side, on: isOff));
        }
    }

    /// <summary>A stove for every second House, and what comforts on the shelf once there is some.</summary>
    private void MindHomes()
    {
        if (Tier == 0)
        {
            return;
        }

        List<BuildingState> homes = [.. Standing().Where(building => _match.HousingOf(building) > 0 && building.Id != Hq.Id && _match.Mode.People != null && _match.Definitions.HasHousing(_match.FactionOf(side)))];
        int upgraded = homes.Count(home => home.Works.Upgrade == UpgradeKind.Stove || home.Works.Planned == UpgradeKind.Stove);
        if (Stock("metal") >= 5 && Stock("stone") >= 15 && homes.Count(home => home.Works.Planned != UpgradeKind.None) < 2 && upgraded * 100 < homes.Count * 60
            && homes.Find(home => home.Works is { Upgrade: UpgradeKind.None, Planned: UpgradeKind.None }) is BuildingState next)
        {
            Submit(MatchOrder.UpgradeHome(side, next.Id, UpgradeKind.Stove));
        }

        foreach (DefinitionId comfort in _comforts.Where(comfort => !_shelf.Contains(comfort) && Stock(comfort) >= 12))
        {
            if (Standing("commons").FirstOrDefault() is BuildingState commons)
            {
                _shelf.Add(comfort);
                Submit(MatchOrder.SetShelf(side, commons.Id, comfort, isOn: true));
            }
        }
    }

    /// <summary>What goes on the shelf of the Commons as soon as there is some of it, and what lies there.</summary>
    private static readonly DefinitionId[] _comforts = [new("bread"), new("brandy"), new("fizz")];

    private readonly HashSet<DefinitionId> _shelf = [];

    /// <summary>Machines without a crew go on for as long as they get anything; it stops those whose Goods nobody needs more of, so that the others and the haulers get their turn.</summary>
    private void MindMachines()
    {
        foreach (BuildingState machine in Standing().Where(building => building.AutomaticFactory != null && _match.CrewOf(building) == null))
        {
            GoodAmount[] makes = [.. _match.ActiveRecipeOf(machine)?.Outputs.Where(output => !_match.Definitions.GetGood(output.Good).IsWaste) ?? []];
            if (makes.Length > 0 && (WantsWasteOf(machine) ? 0 : makes.Min(output => Stock(output.Good))) is int stock && (machine.AutomaticFactory!.IsPaused ? stock < 25 : stock >= 40))
            {
                Submit(MatchOrder.ForBuilding(MatchOrderKind.PauseAutomaticFactory, side, machine.Id, machine.AutomaticFactory.IsPaused ? 0 : 1));
            }
        }
    }

    /// <summary>True while the brickworks waits for the slag of a furnace: then the furnace goes on though there is Metal enough.</summary>
    private bool WantsWasteOf(BuildingState furnace) => Stock("bricks") < 25 && Standing("brickworks").Select(_match.ActiveRecipeOf).OfType<FactoryRecipeRecord>()
        .Any(bricks => _match.ActiveRecipeOf(furnace)?.Outputs.Any(output => _match.Definitions.GetGood(output.Good).IsWaste && bricks.Inputs[output.Good] > 0 && Stock(output.Good) < 8) == true);

    /// <summary>Puts the Bill on the HQ once all that is planned for the Tier stands, each line with what there is most of.</summary>
    private void MindTier()
    {
        if (_match.TierStateOf(side) is not { IsUpgrading: false } state || _match.NextTierOf(side) is not TierRecord next || Missing().Any() || People().Count() < _match.UnitCapOf(side) * plan.PeopleFirst)
        {
            return;
        }

        for (int line = 0; line < next.Bill.Count; line++)
        {
            GoodAmount best = next.Bill[line].Choices.MaxBy(choice => Stock(choice.Good) - choice.Amount)!;
            if (next.Bill[line].ChoiceOf(best.Good) != state.ChoiceOf(line))
            {
                Submit(MatchOrder.ChooseBillLine(side, state.Hq, line, best.Good));
            }
        }

        Submit(MatchOrder.StartUpgrade(side, state.Hq));
    }

    /// <summary>What stands between it and the next Tier now, the first thing.</summary>
    private string Waiting()
    {
        SideTier state = _match.TierStateOf(side)!;
        if (_match.NextTierOf(side) is not TierRecord next)
        {
            return "nothing";
        }

        if (state.IsClosed)
        {
            return "the HQ to open";
        }

        if (!state.IsUpgrading)
        {
            BuildingState? site = Own().FirstOrDefault(building => building.IsUnderConstruction);
            return site != null ? $"building {site.Definition}" : Missing().FirstOrDefault() is { Building: not null } build
                ? LackingFor(_match.Definitions.GetBuilding(new DefinitionId(build.Building))) is { Length: > 0 } lacks ? $"{string.Join(" and ", lacks)} for {build.Building}" : $"a place for {build.Building}" : "more people";
        }

        GoodsStore? bill = _match.Stores!.At(state.Hq)?.Bill;
        GoodAmounts held = bill == null ? [] : _match.Stores.HeldIn(bill);
        GoodAmount[] lacking = [.. next.Bill.Select((line, i) => line.Choices[state.ChoiceOf(i)]).Where(due => held[due.Good] < due.Amount)];
        if (lacking.Length > 0)
        {
            return $"the Bill: {string.Join(" and ", lacking.Select(due => due.Good))}";
        }

        return $"needs: {string.Join(" and ", next.Needs.Where(need => !_match.IsMet(side, need)).Select(need => need.Kind))}";
    }

    private int Stock(string good) => Stock(new DefinitionId(good));

    /// <summary>How much of a Good lies in the HQ. What waits in an outer Depot helps nobody there.</summary>
    private int Stock(DefinitionId good) => _match.Stores!.HeldIn(_match.Stores.At(Hq.Id)!.Depot!)[good];

    private IEnumerable<BuildingState> Own() => _match.Buildings.Where(building => building.Side == side && building.IsAlive);

    private IEnumerable<BuildingState> Standing() => Own().Where(building => !building.IsUnderConstruction);

    private IEnumerable<BuildingState> Standing(string definition) => Standing().Where(building => building.Definition == new DefinitionId(definition));

    private static float Distance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
}

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Warmth in a world where only warm buildings work (<see cref="WarmthRecord"/>). Once a second the fires use their fuel, and every building where somebody works finds out whether it is warm: in the
/// ground a source covers (<see cref="Cover"/>), or beside a warm building at work, and so on from building to building. The chain always starts at a source, so two buildings don't keep each other warm.
/// A Station that gathers what the fires burn is such a source itself: a Side without any fuel can always get some.
/// </summary>
public sealed partial class Match
{
    /// <summary>What the fires of this match burn. It follows from the definitions.</summary>
    private HashSet<DefinitionId>? _fuels;

    private readonly Dictionary<(DefinitionId Building, int Percent), ValueList<CoverRecord>> _lowCovers = [];

    /// <summary>The buildings that wait to warm those beside them, and the Stations somebody gathers for. Only of use within <see cref="TickWarmth"/>.</summary>
    private readonly Queue<BuildingState> _warming = new();
    private readonly HashSet<EntityId> _gatheredFor = [];

    /// <summary>True for a Side whose people and buildings mind the cold of this world.</summary>
    internal bool FeelsCold(SideId side) => Environment.Warmth != null && side != SideId.Neutral && FactionOf(side).NeedFor(NeedKind.Warmth) != null;

    /// <summary>True for a finished building that would freeze in the cold: one where somebody works, without a fire and without fuel at hand.</summary>
    internal bool CanFreeze(BuildingState building) => FeelsCold(building.Side) && building is { IsAlive: true, IsUnderConstruction: false }
        && Definitions.GetBuilding(building.Definition) is { Hearth: null } record && !DigsFuel(record)
        && (record.StationGood != null || building.AutomaticFactory != null || building.ProductionBuilding != null || CrewOf(building) != null);

    /// <summary>True when a <paramref name="building"/> of <paramref name="side"/> would freeze in the cold once it stands.</summary>
    internal bool WouldFreeze(SideId side, DefinitionId building) => FeelsCold(side) && Definitions.GetBuilding(building) is { Hearth: null } record && !DigsFuel(record)
        && (record.StationGood != null || record.IsAutomaticFactory || record.IsProductionBuilding || record.Crew != null);

    private bool DigsFuel(BuildingRecord record)
    {
        if (_fuels == null)
        {
            _fuels = [];
            foreach (BuildingRecord building in Definitions.Buildings)
            {
                if (building.Hearth is HearthRecord hearth)
                {
                    _fuels.Add(hearth.Good);
                }
            }
        }

        return record.StationGood is DefinitionId good && _fuels.Contains(good);
    }

    /// <summary>How fast <paramref name="building"/> works for the cold it is in, as a share of its own rate.</summary>
    private float WarmthFactorOf(BuildingState building) => Environment.Warmth is not WarmthRecord warmth ? 1f
        : building.Warmth.IsFrozen ? 0f
        : building.Warmth.IsCold ? warmth.ColdPercent / 100f
        : 1f;

    /// <summary>True for a finished building whose fire has gone out.</summary>
    internal bool IsFireOut(BuildingState building) => Environment.Warmth != null && building.IsStanding && Definitions.GetBuilding(building.Definition).Hearth != null && building.Warmth.FireTicks <= 0;

    /// <summary>How much of its ground a fire still warms in the Storm that is on, in percent, unless it burns double; 100 without one.</summary>
    private int HearthPercentNow() => IsStormOn ? StormNow.HearthPercent : 100;

    /// <summary>True while the Storm has the fire of <paramref name="building"/> warm less ground than it does else.</summary>
    internal bool IsFireLow(BuildingState building) => building.Warmth.StaysLow && Definitions.GetBuilding(building.Definition).Hearth != null && HearthPercentNow() < 100;

    /// <summary>The cover <paramref name="building"/> gives now: that of a low fire reaches less far.</summary>
    private ValueList<CoverRecord> CoversOf(BuildingState building, BuildingRecord record)
    {
        if (record.Hearth == null || Environment.Warmth is not WarmthRecord warmth || !IsFireLow(building))
        {
            return record.Covers;
        }

        int percent = HearthPercentNow();
        if (!_lowCovers.TryGetValue((record.Id, percent), out ValueList<CoverRecord>? low))
        {
            _lowCovers[(record.Id, percent)] = low = warmth.Low(record.Covers, percent);
        }

        return low;
    }

    /// <summary>Once a second: what the fires burn, and which buildings are warm.</summary>
    private void TickWarmth()
    {
        if (Environment.Warmth is not WarmthRecord warmth || _tick % TickRate.TicksPerSecond != 0)
        {
            return;
        }

        BurnFuel();
        _gatheredFor.Clear();
        foreach (UnitState unit in _units)
        {
            if (unit.Gathering is { } job)
            {
                _gatheredFor.Add(job.Station);
            }
        }

        _warming.Clear();
        foreach (BuildingState building in _buildings)
        {
            if (!FeelsCold(building.Side) || building.IsUnderConstruction || !building.IsAlive)
            {
                continue;
            }

            building.Warmth.IsCold = CanFreeze(building) && !IsCovered(warmth.Kind, building);
            if (!building.Warmth.IsCold && GivesOffHeat(building))
            {
                _warming.Enqueue(building);
            }
        }

        while (_warming.TryDequeue(out BuildingState? source))
        {
            foreach (BuildingState building in _buildings)
            {
                if (building.Warmth.IsCold && AreAllies(building.Side, source.Side) && GapBetween(building, source) <= warmth.TouchMetres)
                {
                    building.Warmth.IsCold = false;
                    if (GivesOffHeat(building))
                    {
                        _warming.Enqueue(building);
                    }
                }
            }
        }

        foreach (BuildingState building in _buildings)
        {
            if (CanFreeze(building))
            {
                building.Warmth.Pass(TickRate.TicksPerSecond, TicksIn(warmth.FreezeSeconds), TicksIn(warmth.ThawSeconds));
            }
        }
    }

    private void BurnFuel()
    {
        bool isCold = HearthPercentNow() < 100;
        foreach (BuildingState building in _buildings)
        {
            if (Definitions.GetBuilding(building.Definition).Hearth is not HearthRecord hearth || !building.IsStanding)
            {
                continue;
            }

            WarmthState fire = building.Warmth;
            fire.FireTicks -= TickRate.TicksPerSecond * (isCold && !fire.StaysLow ? 2 : 1);
            while (fire.FireTicks <= 0 && _stores?.TryUse(building.Id, hearth.Good, GoodsFlow.Burned) == true)
            {
                fire.FireTicks += TicksIn(hearth.Seconds);
            }

            fire.FireTicks = SimMath.Max(0, fire.FireTicks);
        }
    }

    /// <summary>True while work goes on in <paramref name="building"/> that gives off heat.</summary>
    private bool GivesOffHeat(BuildingState building) => !building.Warmth.IsFrozen && IsManned(building) && (building.AutomaticFactory is { } cycle ? cycle.IsProducing
        : building.ProductionBuilding is { } queue ? queue.HasActiveBuild
        : Definitions.GetBuilding(building.Definition).StationGood != null ? _gatheredFor.Contains(building.Id)
        : CrewOf(building) != null);

    /// <summary>How far the edges of two buildings are apart along the axis on which they are further apart, in metres.</summary>
    private static float GapBetween(BuildingState a, BuildingState b) => SimMath.Max(
        SimMath.Abs(a.Position.X - b.Position.X) - ((a.Footprint.X + b.Footprint.X) * 0.5f),
        SimMath.Abs(a.Position.Z - b.Position.Z) - ((a.Footprint.Y + b.Footprint.Y) * 0.5f));

    /// <summary>For how many people of <paramref name="side"/> it is warm: nobody in a cold building at work, or out in the Cold of a Storm.</summary>
    private NeedState CountWarm(SideId side)
    {
        int people = 0;
        int cold = 0;
        foreach (UnitState unit in EveryUnit())
        {
            if (unit.Side != side || !unit.IsAlive)
            {
                continue;
            }

            people++;
            cold += (_buildingsById.TryGetValue(unit.Inside, out BuildingState? building) ? building.Warmth.IsCold
                : HearthPercentNow() < 100 && !IsCovered(Environment.Warmth!.Kind, unit.Position, side)) ? 1 : 0;
        }

        return new NeedState(people - cold, people);
    }

    /// <summary>Has the fires of <paramref name="order"/> burn double in a Storm, or stay low then and warm less.</summary>
    private OrderRejection SetHearth(SideId side, MatchOrder order)
    {
        if (ValidateOwnBuilding(side, order.Target, out BuildingState? building) is not OrderRejection.None and OrderRejection refused)
        {
            return refused;
        }

        if (Environment.Warmth == null || Definitions.GetBuilding(building!.Definition).Hearth == null)
        {
            return OrderRejection.NoFireThere;
        }

        bool staysLow = order.Value == 0;
        if (building.Warmth.StaysLow == staysLow)
        {
            return OrderRejection.AlreadySet;
        }

        building.Warmth.StaysLow = staysLow;
        return OrderRejection.None;
    }

    /// <summary>Gives each Side that minds the cold its first Hearth, lit and full, beside its HQ, and some fuel.</summary>
    private void BuildOpeningHearths()
    {
        if (Environment.Warmth is not { OpeningHearth: DefinitionId id } warmth || !Definitions.HasBuilding(id) || Definitions.GetBuilding(id) is not { Hearth: HearthRecord hearth } record)
        {
            return;
        }

        foreach (SideId side in _sides)
        {
            if (!FeelsCold(side) || !_buildingsById.TryGetValue(StartingHqOf(side), out BuildingState? hq))
            {
                continue;
            }

            if (warmth.OpeningFuel > 0)
            {
                StageGoods(hq.Id, StoreRole.Depot, [new GoodAmount(hearth.Good, warmth.OpeningFuel)]);
            }

            if (PlaceBeside(side, record, hq, warmth.HearthFromMetres, warmth.HearthToMetres) is BuildPlacement place)
            {
                EntityId built = AddBuilding(side, id, place);
                StageGoods(built, StoreRole.InTray, [new GoodAmount(hearth.Good, hearth.Batch * Mode.Stores!.BatchesOf(_stores!.At(built)!.Size))]);
                GetBuilding(built).Warmth.FireTicks = TicksIn(hearth.Seconds);
            }
        }
    }

    /// <summary>The nearest free place for <paramref name="record"/> round <paramref name="hq"/>, towards the middle of the Map first and then to both sides of that.</summary>
    private BuildPlacement? PlaceBeside(SideId side, BuildingRecord record, BuildingState hq, int fromMetres, int toMetres)
    {
        double towards = SimMath.Atan2(-hq.Position.Z, -hq.Position.X);
        Vector2 size = BuildGrid.FootprintOf(record, BuildRotation.Deg0);
        float half = (SimMath.Max(hq.Footprint.X, hq.Footprint.Y) + SimMath.Max(size.X, size.Y)) * 0.5f;
        for (int ring = fromMetres; ring <= toMetres; ring++)
        {
            for (int step = 0; step < 16; step++)
            {
                double angle = towards + ((step % 2 == 0 ? 1 : -1) * ((step + 1) / 2) * SimMath.Pi / 8.0);
                BuildPlacement place = BuildGrid.Near(record, hq.Position + new Vector3((float)SimMath.Cos(angle), 0f, (float)SimMath.Sin(angle)) * (half + ring), BuildRotation.Deg0);
                PlacementCheck check = CheckPlacement(side, record.Id, place, PlacementPurpose.Site);
                if (check.Rejection is PlacementRejection.None or PlacementRejection.InsufficientResources or PlacementRejection.InFogOfWar
                    && CheckPhysicalRoom(record, place, check.Position) == PlacementRejection.None)
                {
                    return place;
                }
            }
        }

        return null;
    }

    /// <summary>How cold each building is, and its fire. Nothing at all in a world without cold.</summary>
    private void WalkWarmth(IStateWalker walker)
    {
        if (Environment.Warmth == null)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.Warmth.Walk(walker);
        }
    }
}

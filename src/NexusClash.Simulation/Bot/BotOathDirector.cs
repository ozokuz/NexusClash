using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>What an Oath wants of the Bot's waves.</summary>
internal enum BotStance
{
    /// <summary>Nothing: they go as always.</summary>
    Usual,

    /// <summary>The next wave goes as soon as it is strong enough, whatever else it would wait for.</summary>
    Press,

    /// <summary>No new wave goes.</summary>
    HoldBack,

    /// <summary>No new wave goes, and the one under way comes home.</summary>
    ComeHome,
}

/// <summary>
/// Oaths, for a Bot whose Faction or enemy swears them (<see cref="OathsRecord"/>). It swears the offered one it
/// is most likely to keep (<c>BotOathDirector.Chances.cs</c>), or waits while none is likely enough. While one is
/// sworn it tells the other directors what that takes, and otherwise what would break an enemy's, which everyone
/// sees; it never looks at what an enemy is offered.
/// </summary>
internal sealed partial class BotOathDirector
{
    /// <summary>The places tried for holding ground: how much further along the way, and how far to its side, in metres.</summary>
    private static ReadOnlySpan<float> GroundShares => [0f, 0.05f, 0.1f];
    private static ReadOnlySpan<float> GroundOffsets => [0f, 8f, -8f, 16f, -16f];

    private readonly List<UnitState> _enemyUnits = [];
    private readonly List<BuildingState> _enemyBuildings = [];
    private OathRecord? _sworn;
    private int _done;
    private OathTask? _enemyTask;
    private SideId _enemy;

    /// <summary>What the waves should do for an Oath.</summary>
    public BotStance Stance { get; private set; }

    /// <summary>Where the wave should stand to hold ground; null when it needn't.</summary>
    public Vector3? Ground { get; private set; }

    /// <summary>How many fighters must stand there.</summary>
    public int GroundCount => _sworn?.Count ?? 0;

    /// <summary>True while the Bot has sworn to Retrain fighters: fewer Workers gather meanwhile.</summary>
    public bool WantsFighters => _sworn?.Task == OathTask.RetrainFighters;

    public void Reset()
    {
        _sworn = null;
        _enemyTask = null;
        Stance = BotStance.Usual;
        Ground = null;
    }

    public void Tick(BotWorld w, BotCombatDirector combat)
    {
        Reset();
        w.GetVisibleEnemyUnits(_enemyUnits);
        w.GetVisibleEnemyBuildings(_enemyBuildings);
        if (w.Match.OathsOf(w.Side) is SideOaths own && w.Roster.Faction.Oaths is OathsRecord rule)
        {
            if (own.Sworn == null)
            {
                SwearTheLikeliest(w, combat, own, rule);
            }

            _sworn = rule.OathOf(own.Sworn);
            _done = own.Count;
        }

        foreach (SideId enemy in MatchFormats.EnemiesOf(w.Match.Settings.Format, w.Side))
        {
            if (_enemyTask == null && w.Match.OathsOf(enemy)?.Sworn is DefinitionId sworn)
            {
                _enemyTask = w.Match.FactionOf(enemy).Oaths?.OathOf(sworn)?.Task;
                _enemy = enemy;
            }
        }

        Stance = StanceForOwn() is BotStance needed and not BotStance.Usual ? needed : StanceAgainstEnemy();
        if (_sworn?.Task == OathTask.HoldGround)
        {
            Ground = FindGround(w);
        }
    }

    private BotStance StanceForOwn() => _sworn?.Task switch
    {
        OathTask.DestroyBuildings or OathTask.DefeatCombatUnits or OathTask.HoldGround => BotStance.Press,

        // An enemy is hurt; now nobody may die until the time is up.
        OathTask.LoseNobody when _done > 0 => BotStance.ComeHome,
        _ => BotStance.Usual,
    };

    private BotStance StanceAgainstEnemy() => _enemyTask switch
    {
        // It needs the Bot's Units or buildings for it: they stay together at home.
        OathTask.DestroyBuildings or OathTask.DefeatCombatUnits when _sworn == null => BotStance.HoldBack,
        OathTask.LoseNobody or OathTask.HoldGround => BotStance.Press,
        _ => BotStance.Usual,
    };

    /// <summary>
    /// The enemy the wave should go for first for an Oath, of those near it: any building to destroy one, what an enemy builds or
    /// trains with to stop that, or the weakest Unit of an enemy that may lose none. Null when any target does.
    /// </summary>
    public (EntityId Target, Vector3 Position)? PreferredTarget(BotWorld w, Func<Vector3, bool> isNear)
    {
        if (_enemyTask == OathTask.LoseNobody && _sworn?.Task != OathTask.DestroyBuildings)
        {
            UnitState? weakest = null;
            foreach (UnitState unit in _enemyUnits)
            {
                if (unit.Side == _enemy && unit.IsAlive && (weakest == null || unit.Hp < weakest.Hp) && isNear(unit.Position))
                {
                    weakest = unit;
                }
            }

            return weakest != null ? (weakest.Id, weakest.Position) : null;
        }

        BuildingState? best = null;
        foreach (BuildingState building in _enemyBuildings)
        {
            if (building.IsAlive && HelpsToDestroy(w, building) && (best == null || building.Hp < best.Hp) && isNear(building.Position))
            {
                best = building;
            }
        }

        return best != null ? (best.Id, best.Position) : null;
    }

    private bool HelpsToDestroy(BotWorld w, BuildingState building)
    {
        if (_sworn?.Task == OathTask.DestroyBuildings)
        {
            return true;
        }

        return building.Side == _enemy && _enemyTask switch
        {
            OathTask.FinishBuildings => building.IsUnderConstruction,
            OathTask.RetrainFighters => w.Match.Definitions.GetBuilding(building.Definition).Retrains.Count > 0,
            _ => false,
        };
    }

    /// <summary>The next building to place for an Oath to finish some; null when none is sworn or enough are under way.</summary>
    public DefinitionId? BuildingToAdd(BotWorld w) =>
        _sworn is { Task: OathTask.FinishBuildings } oath && _done + CountSites(w) < oath.Count ? CheapestBuilding(w)?.Id : null;

    /// <summary>The cheapest building the Side can place and pay now, of which it hasn't many yet; a Station, an HQ or a Hero building is none.</summary>
    private static BuildingRecord? CheapestBuilding(BotWorld w)
    {
        BuildingRecord? best = null;
        foreach (DefinitionId id in w.Roster.Faction.Buildings)
        {
            BuildingRecord building = w.Match.Definitions.GetBuilding(id);
            int most = building.MaxPerSide > 0 ? building.MaxPerSide : w.Tuning.OathBuildingsMax;
            if (!building.IsHq && building.StationGood == null && building.HeroHome == null && w.CanAfford(building.Cost)
                && (best == null || Total(building) < Total(best)) && w.CountBuildings(id) < most)
            {
                best = building;
            }
        }

        return best;
    }

    private static int CountSites(BotWorld w)
    {
        int sites = 0;
        foreach (BuildingState building in w.Buildings)
        {
            sites += building is { IsAlive: true, IsUnderConstruction: true } ? 1 : 0;
        }

        return sites;
    }

    private static int Total(BuildingRecord building)
    {
        int total = 0;
        foreach (GoodAmount amount in building.Cost)
        {
            total += amount.Amount;
        }

        return total;
    }

    /// <summary>A place past the middle between the Side's HQ and the enemy's, which its ground paths reach and no known defence building guards.</summary>
    private Vector3? FindGround(BotWorld w)
    {
        if (w.Hq is not BuildingState home || w.FindNearestEnemyHq() is not BuildingState enemy)
        {
            return null;
        }

        Vector3 way = enemy.Position - home.Position;
        way.Y = 0f;
        Vector3 side = SimMath.Normalize(new Vector3(-way.Z, 0f, way.X));
        foreach (float further in GroundShares)
        {
            foreach (float offset in GroundOffsets)
            {
                Vector3 point = home.Position + (way * (0.5f + w.Tuning.OathGroundShare + further)) + (side * offset);
                if (w.Match.TrySampleNavMesh(point, 4f, out Vector3 sampled) && !float.IsInfinity(w.FromHq(home, sampled)) && !IsGuarded(w, sampled))
                {
                    return sampled;
                }
            }
        }

        return null;
    }

    private bool IsGuarded(BotWorld w, Vector3 point) => _enemyBuildings.Exists(building =>
        w.IsDefensive(building) && BotWorld.HorizontalDistance(building.Position, point) <= w.Tuning.LocalThreatRadius);
}

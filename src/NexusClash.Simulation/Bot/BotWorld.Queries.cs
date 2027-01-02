using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Bot;

/// <summary>Read-only queries the Bot's directors share.</summary>
internal sealed partial class BotWorld
{
    /// <summary>Live Deposits a Station for <paramref name="good"/> gathers at from <paramref name="center"/>, or only those that no animals keep from it.</summary>
    public int CountDepositsInRange(Vector3 center, DefinitionId good, bool unguarded = false)
    {
        int count = 0;
        foreach (DepositState deposit in Match.DepositsRoundStation(center))
        {
            if (!deposit.IsLeftAlone && Match.IsGatherable(deposit) && Roster.GathersAt(good, deposit.Good) && Match.IsInStationReach(center, deposit) && (!unguarded || !IsGuarded(deposit)))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>True when Workers of a Station for <paramref name="good"/> at <paramref name="center"/> have something to go to: of a fill only a piece they can walk to counts.</summary>
    private bool HasWorkAt(Vector3 center, DefinitionId good)
    {
        if (Fill is not BotFillGround ground)
        {
            return CountDepositsInRange(center, good) > 0;
        }

        foreach (DepositState deposit in Match.DepositsRoundStation(center))
        {
            if (!deposit.IsLeftAlone && Match.IsGatherable(deposit) && Roster.GathersAt(good, deposit.Good) && Match.IsInStationReach(center, deposit) && (!deposit.IsInMapFill || ground.IsInReach(deposit.Id)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when Stations for <paramref name="good"/> send their Workers to a fill of this world.</summary>
    public bool GathersInFill(DefinitionId good) => Match.Environment.Fills.Any(fill => fill is { IsGathered: true, CoversMap: true } && Roster.GathersAt(good, fill.Good));

    public bool HasActiveOrBuildingStationServingDeposits(DefinitionId good)
    {
        foreach (BuildingState b in _buildings)
        {
            if (b.IsAlive && StationGoodOf(b) == good && HasWorkAt(b.Position, good))
            {
                return true;
            }
        }

        // If no matching Deposit remains anywhere on the map, don't block the rest of the tech tree.
        return FindNearestAvailableDeposit(good) == null && !MayFindInFill(good);
    }

    /// <summary>True while the Side knows of a piece of a fill for <paramref name="good"/>, however closed in, or of ground that nobody has looked at and that may hold some.</summary>
    private bool MayFindInFill(DefinitionId good) =>
        GathersInFill(good) && Fill is BotFillGround ground && (ground.Standing.Any(piece => Match.IsGatherable(piece) && Roster.GathersAt(good, piece.Good)) || UnseenGround.Nearest(this, Hq!.Position) != null);

    public BuildingState? FindBestOperationalStationWithDeposits(DefinitionId good)
    {
        foreach (BuildingState b in _buildings)
        {
            if (b.IsOperational && StationGoodOf(b) == good && HasWorkAt(b.Position, good))
            {
                return b;
            }
        }

        return null;
    }

    public BuildingState? FindOperationalStationByResource(DefinitionId good)
    {
        foreach (BuildingState b in _buildings)
        {
            if (b.IsOperational && StationGoodOf(b) == good)
            {
                return b;
            }
        }

        return null;
    }

    /// <summary>True when the Side has a finished building Workers bring <paramref name="good"/> to from Piles.</summary>
    public bool CanDeliver(DefinitionId good) =>
        _buildings.Exists(b => b.IsOperational && (Match.Definitions.GetBuilding(b.Definition).DeliveryGood == good || (Match.ComesHere(good) && Match.TakesDeliveryOf(b, good))));

    /// <summary>
    /// The matching Deposit the Side's Workers reach soonest from its HQ, by the ground path they
    /// walk, not the straight line. Deposits no path reaches are skipped.
    /// </summary>
    public DepositState? FindNearestAvailableDeposit(DefinitionId good)
    {
        List<DepositState> nearest = NearestAvailableDeposits(good, 1);
        return nearest.Count > 0 ? nearest[0] : null;
    }

    /// <summary>Up to <paramref name="max"/> matching Deposits in the order the Side's Workers reach them from its HQ, those that animals keep from it last. Of a fill only the pieces it knows are among them.</summary>
    public List<DepositState> NearestAvailableDeposits(DefinitionId good, int max)
    {
        List<(float Meters, DepositState Deposit)> found = new();
        if (Hq == null)
        {
            return new List<DepositState>();
        }

        foreach (DepositState d in Match.Deposits)
        {
            if (d.IsInMapFill || d.IsLeftAlone || !Match.IsGatherable(d) || !Roster.GathersAt(good, d.Good))
            {
                continue;
            }

            float meters = ApproachFromHq(Hq, d.Position, d.Footprint);
            if (!float.IsInfinity(meters))
            {
                found.Add((meters, d));
            }
        }

        int pieces = 0;
        foreach ((float meters, DepositState piece) in Fill?.InReach ?? [])
        {
            if (pieces == max)
            {
                break;
            }

            if (!piece.IsLeftAlone && Match.IsGatherable(piece) && Roster.GathersAt(good, piece.Good))
            {
                found.Add((meters, piece));
                pieces++;
            }
        }

        // Stable: equally near Deposits keep the order the match lists them in.
        List<DepositState> nearest = new(SimMath.Min(max, found.Count));
        foreach ((float _, DepositState deposit) in found.OrderBy(entry => IsGuarded(entry.Deposit)).ThenBy(entry => entry.Meters))
        {
            if (nearest.Count >= max)
            {
                break;
            }

            nearest.Add(deposit);
        }

        return nearest;
    }

    /// <summary>True for a Deposit where animals it has seen attack whoever works.</summary>
    public bool IsGuarded(DepositState deposit)
    {
        foreach (AnimalGroup group in Guards)
        {
            if (Match.GuardRadiusOf(group) is float radius && HorizontalSqrDistance(deposit.Position, group.Home) <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// False once every way to a fighter needs more of some Good than the Side has or can still get: from
    /// Deposits left to it, or made from Goods it has or can get.
    /// </summary>
    public bool CanEverMakeFighters()
    {
        foreach (GoodAmounts cost in Roster.FighterCosts)
        {
            if (CanEverGet(cost, 1, depth: 0))
            {
                return true;
            }
        }

        return false;
    }

    private bool CanEverGet(GoodAmounts goods, int times, int depth)
    {
        foreach (GoodAmount amount in goods)
        {
            if (!CanEverGet(amount.Good, amount.Amount * times, depth))
            {
                return false;
            }
        }

        return true;
    }

    /// <param name="depth">How many recipes deep the question is: past all there are, they only go round in a circle.</param>
    private bool CanEverGet(DefinitionId good, int amount, int depth)
    {
        int missing = amount - Stockpile[good];
        if (missing <= 0 || (Roster.StationIndexOf(good) >= 0 && (FindNearestAvailableDeposit(good) != null || MayFindInFill(good))))
        {
            return true;
        }

        foreach (FactoryRecipeRecord recipe in Match.Definitions.Recipes)
        {
            if (depth < Match.Definitions.Recipes.Count && recipe.Outputs[good] > 0 && Roster.Faction.Buildings.Contains(recipe.Factory)
                && CanRunSomewhere(recipe, depth))
            {
                int cycles = (missing + recipe.Outputs[good] - 1) / recipe.Outputs[good];
                if (CanEverGet(recipe.Inputs, cycles, depth + 1))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>True when the Side has a Hero building, or the Construction site of one: it may have no second.</summary>
    public bool HasHeroBuilding() => _buildings.Exists(b => b.IsAlive && Match.Definitions.GetBuilding(b.Definition).HeroHome != null);

    /// <summary>True when the Side may build <paramref name="building"/> as far as it has come.</summary>
    public bool MayPlace(DefinitionId building) => Match.MayMake(Side, building, isBuilding: true).IsAllowed;

    public int CountBuildings(DefinitionId type) => _buildings.Count(b => b.IsAlive && b.Definition == type);

    /// <summary>
    /// The number of the Side's Units whose definition <paramref name="counts"/>, live ones and those
    /// its Production buildings build or have waiting.
    /// </summary>
    public int CountUnitsAndQueued(Func<UnitRecord, bool> counts)
    {
        int count = CountLiveUnits(counts);
        foreach (BuildingState b in _buildings)
        {
            if (!b.IsAlive || b.ProductionBuilding is not ProductionBuildingState factory)
            {
                continue;
            }

            if (factory.HasActiveBuild && counts(Match.Definitions.GetUnit(factory.ActiveUnit)))
            {
                count++;
            }

            foreach (DefinitionId waiting in factory.Waiting)
            {
                if (counts(Match.Definitions.GetUnit(waiting)))
                {
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>The Side's live Units that count, those inside buildings included; one that Retrains counts as what it becomes, one with another job for a while as what it was.</summary>
    public int CountLiveUnits(Func<UnitRecord, bool> counts) =>
        _units.Count(unit => unit.IsAlive && counts(JobOf(unit)))
        + Match.UnitsInside.Count(unit => unit.Side == Side && unit.IsAlive && counts(JobOf(unit)));

    private UnitRecord JobOf(UnitState unit) => Match.Definitions.GetUnit(unit.Muster?.From ?? unit.Retraining?.To ?? unit.HeroDefinition);

    /// <summary>The number of live HQs and HQ Construction sites the Side has, for the HQ limit.</summary>
    public int CountHqsAndSites() => _buildings.Count(b => b.IsAlive && IsHq(b));

    /// <summary>
    /// True for a live Unit with nothing to Rearm: its Magazine is full, or it has a melee weapon or none. One with a Pack goes and fights as it is when
    /// its Side has no shots for it: an army that waits for them would never leave.
    /// </summary>
    public bool IsFullyLoaded(EntityId id) => Unit(id) is { IsAlive: true } unit
        && (unit.Weapon == null || unit.Weapon.IsMagazineFull || (unit.Pack != null && MagazineGoodOf(unit) is DefinitionId good && Stockpile[good] <= 0));

    /// <summary>True for a Unit the Bot fights with (<see cref="BotRoster.IsFighter"/>), unless it is on its way into a building, holds a place somewhere else or fights only for a while.</summary>
    public bool IsFighter(UnitState unit) =>
        unit is { Muster: null, Hero: null } && !Abroad.Contains(unit.Id) && BotRoster.IsFighter(Match.Definitions.GetUnit(unit.Definition)) && !BotEconomyDirector.IsGoingInside(this, unit);

    /// <summary>True for a Unit that steals whenever it can (<see cref="BotRoster.IsThief"/>), and not for a fighter that may be sent on a raid.</summary>
    public bool IsThief(UnitState unit) => BotRoster.IsThief(Match.Definitions.GetUnit(unit.Definition));

    /// <summary>The Good <paramref name="unit"/>'s weapon fires; null when it has no Magazine.</summary>
    public DefinitionId? MagazineGoodOf(UnitState unit) => Match.Definitions.GetUnit(unit.Definition).Weapon?.Magazine?.Good;

    /// <summary>True when the Side has a finished building <paramref name="unit"/> can be sent to Rearm at. One with a Pack looks after that itself.</summary>
    public bool CanRearm(UnitState unit) => unit.Pack == null && MagazineGoodOf(unit) is DefinitionId good
        && _buildings.Exists(b => b.IsOperational && Match.Definitions.GetBuilding(b.Definition).RearmGood == good);

    public static bool IsRearming(WeaponState? combat) => combat != null && combat.Order is CombatOrder.Rearming or CombatOrder.WaitingForAmmo;

    /// <summary>True when the Unit's Attack Order is on <paramref name="target"/>, still alive.</summary>
    public static bool IsAttacking(WeaponState combat, EntityId target) =>
        combat.Order == CombatOrder.Attacking && combat.Target.IsLive && combat.Target.Id == target;

    /// <summary>
    /// The HQ of the enemy Side the attack groups march on: of the enemy Sides not yet Defeated, the
    /// HQ nearest by the ground path from the Side's own HQ; HQs no ground path reaches are skipped.
    /// Allies are never picked. The Bot knows each enemy's starting HQ; an HQ an enemy built counts
    /// once the Bot has seen it, or once that enemy has no known HQ left. Those that are <see cref="Shunned"/> come last.
    /// </summary>
    public BuildingState? FindNearestEnemyHq() => (Shunned.Count > 0 ? FindNearestEnemyHq(Shunned) : null) ?? FindNearestEnemyHq([]);

    private BuildingState? FindNearestEnemyHq(IReadOnlyCollection<SideId> without)
    {
        BuildingState? ownHq = Hq is { IsAlive: true } ? Hq : null;
        BuildingState? nearest = null;
        BuildingState? closedIn = null;
        float bestMeters = float.PositiveInfinity;
        float leastMeters = float.PositiveInfinity;
        foreach (SideId enemy in MatchFormats.EnemiesOf(Match.Settings.Format, Side))
        {
            if (Match.IsDefeated(enemy) || (without.Contains(enemy) && enemy != Foremost))
            {
                continue;
            }

            List<BuildingState> enemyHqs = FinishedHqsOf(enemy);
            bool anyKnown = false;
            foreach (BuildingState hq in enemyHqs)
            {
                anyKnown |= Match.KnowsHq(Side, hq);
            }

            foreach (BuildingState hq in enemyHqs)
            {
                if (anyKnown && !Match.KnowsHq(Side, hq))
                {
                    continue;
                }

                Vector2 footprint = new(hq.Footprint.X, hq.Footprint.Y);
                float meters = ownHq != null
                    ? ApproachFromHq(ownHq, hq.Position, footprint)
                    : HorizontalDistance(hq.Position, Vector3.Zero);
                if (meters < bestMeters || (enemy == Foremost && nearest?.Side != enemy && !float.IsPositiveInfinity(meters)))
                {
                    bestMeters = meters;
                    nearest = hq;
                }

                if (Match.HasFills && float.IsPositiveInfinity(meters) && HorizontalDistance(hq.Position, ownHq?.Position ?? Vector3.Zero) is float straight && straight < leastMeters)
                {
                    (closedIn, leastMeters) = (hq, straight);
                }
            }

            if (enemy == Foremost && nearest?.Side == enemy)
            {
                break;
            }
        }

        // A fill may close the way there for now: the Bot marches once its Workers have cut one (WayCutter).
        return nearest ?? closedIn;
    }

    /// <summary>The enemy HQs it knows, of those not yet Defeated.</summary>
    public List<BuildingState> KnownEnemyHqs() =>
        [.. MatchFormats.EnemiesOf(Match.Settings.Format, Side).Where(enemy => !Match.IsDefeated(enemy)).SelectMany(FinishedHqsOf).Where(hq => Match.KnowsHq(Side, hq))];

    private List<BuildingState> FinishedHqsOf(SideId side)
    {
        List<BuildingState> hqs = new();
        foreach (BuildingState building in Match.Buildings)
        {
            if (building.Side == side && building.IsAlive && !building.IsUnderConstruction && IsHq(building))
            {
                hqs.Add(building);
            }
        }

        return hqs;
    }

    public Vector3 GetHqRallyPoint(BuildingState ownHq)
    {
        Vector3 hqPos = ownHq.Position;
        Vector3 toCenter = -hqPos;
        toCenter.Y = 0f;
        Vector3 dir = SimMath.LengthSquared(toCenter) > 0.01f ? SimMath.Normalize(toCenter) : new Vector3(0f, 0f, -1f);
        Vector3 desired = hqPos + dir * Tuning.RallyDistanceFromHq;
        return Match.TrySampleNavMesh(desired, 6f, out Vector3 sampled) ? sampled : desired;
    }

    /// <summary>Drops from <paramref name="list"/> the Units that died, went inside a building or took another job.</summary>
    public void KeepLiveFighters(List<EntityId> list) => list.RemoveAll(id => Unit(id) is not { IsAlive: true } unit || !IsFighter(unit));

    /// <summary>The enemy Units the Side sees and could hit now, in entity-id order; a neutral one only while it attacks the Side's Team.</summary>
    public void GetVisibleEnemyUnits(List<UnitState> results)
    {
        results.Clear();
        foreach (UnitState unit in Match.Units)
        {
            if (IsVisibleEnemy(unit))
            {
                results.Add(unit);
            }
        }
    }

    /// <summary>True for an enemy Unit, as <see cref="GetVisibleEnemyUnits"/> lists them.</summary>
    public bool IsVisibleEnemy(UnitState unit) => unit.CanBeHit && Match.IsHostile(unit, Side) && IsVisible(unit.Id);

    /// <summary>The live enemy buildings the Side sees now, in entity-id order; a neutral one only while it attacks the Side's Team.</summary>
    public void GetVisibleEnemyBuildings(List<BuildingState> results)
    {
        results.Clear();
        foreach (BuildingState building in Match.Buildings)
        {
            if (building.IsAlive && Match.IsHostile(building, Side) && IsVisible(building.Id))
            {
                results.Add(building);
            }
        }
    }
}

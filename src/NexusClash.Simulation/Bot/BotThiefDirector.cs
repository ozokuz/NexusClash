using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Leads the Bot's Units that steal (<see cref="StealingRecord"/>): each goes for a Station or factory it knows of and sees nobody
/// guard, looks for some at the Deposits round an enemy's HQ when it knows none, and tries an HQ last. It is pulled back when enemies
/// that fight come near, and leaves buildings where nothing is left to take. One that carries Goods is on its way home and is left alone.
/// </summary>
internal sealed class BotThiefDirector
{
    /// <summary>What each thief goes for: an enemy building, or a Deposit to look round.</summary>
    private readonly Dictionary<EntityId, EntityId> _aims = new();

    /// <summary>Until when a building or Deposit is left alone.</summary>
    private readonly Dictionary<EntityId, float> _waryUntil = new();

    /// <summary>How long each thief has waited at its building beyond the time it takes to steal.</summary>
    private readonly Dictionary<EntityId, float> _waited = new();
    private readonly List<UnitState> _enemies = [];
    private readonly List<Vector3> _dangers = [];
    private float _now;

    public void Reset()
    {
        _aims.Clear();
        _waryUntil.Clear();
        _waited.Clear();
        _now = 0f;
    }

    public void Tick(BotWorld w, float deltaTime)
    {
        _now += deltaTime;
        List<UnitState> thieves = [];
        foreach (UnitState unit in w.Units)
        {
            if (unit.IsAlive && unit.Stealing != null && !BotEconomyDirector.IsGoingInside(w, unit))
            {
                thieves.Add(unit);
            }
        }

        if (thieves.Count == 0)
        {
            _aims.Clear();
            return;
        }

        ForgetTheGone(thieves);
        FindDangers(w);
        NoteSeenDeposits(w);
        foreach (UnitState thief in thieves)
        {
            Lead(w, thief, deltaTime);
        }
    }

    private void Lead(BotWorld w, UnitState thief, float deltaTime)
    {
        StealingState theft = thief.Stealing!;
        if (thief.Stolen != null)
        {
            _waited.Remove(thief.Id);
            if (!theft.IsUnderWay)
            {
                w.ForUnit(MatchOrderKind.DeliverCargo, thief.Id, w.RequiredHq.Id);
            }

            return;
        }

        if (IsInDanger(w, thief.Position))
        {
            GiveUpAim(w, thief);
            GoHome(w, thief);
            return;
        }

        if (WaitsForNothing(w, thief, deltaTime))
        {
            GiveUpAim(w, thief);
        }

        if (!_aims.TryGetValue(thief.Id, out EntityId aim) || !IsWorthGoingTo(w, aim))
        {
            aim = PickBuilding(w) ?? PickDeposit(w) ?? PickHq(w) ?? EntityId.None;
            if (aim.IsNone)
            {
                _aims.Remove(thief.Id);
                GoHome(w, thief);
                return;
            }

            _aims[thief.Id] = aim;
        }

        GoFor(w, thief, theft, aim);
    }

    /// <summary>Has <paramref name="thief"/> steal from the building <paramref name="aim"/> once it is in sight, and walk to it or to the Deposit until then.</summary>
    private void GoFor(BotWorld w, UnitState thief, StealingState theft, EntityId aim)
    {
        if (w.Building(aim) is BuildingState building && w.IsVisible(aim))
        {
            if ((!theft.IsUnderWay || theft.Building != aim) && !w.ForUnit(MatchOrderKind.Steal, thief.Id, building.Id).Applied)
            {
                GiveUpAim(w, thief);
            }

            return;
        }

        if (PlaceOf(w, aim) is Vector3 place)
        {
            WalkTo(w, thief, place, tolerance: 2f);
        }
    }

    private static void GoHome(BotWorld w, UnitState thief) => WalkTo(w, thief, w.GetHqRallyPoint(w.RequiredHq), w.Tuning.RallyArrivalTolerance);

    /// <summary>Orders a walk to <paramref name="place"/>, unless the thief is there already or on its way.</summary>
    private static void WalkTo(BotWorld w, UnitState thief, Vector3 place, float tolerance)
    {
        bool isWalkingThere = thief.Mover.IsMoving && !thief.Stealing!.IsUnderWay
            && BotWorld.HorizontalDistance(thief.Mover.Destination, place) <= w.Tuning.RallyArrivalTolerance;
        bool isThere = !thief.Stealing!.IsUnderWay && BotWorld.HorizontalDistance(thief.Position, place) <= tolerance;
        if (!isWalkingThere && !isThere)
        {
            w.Move(thief.Id, place, 1.5f);
        }
    }

    /// <summary>Leaves what <paramref name="thief"/> was after alone for a while, whoever would go there.</summary>
    private void GiveUpAim(BotWorld w, UnitState thief)
    {
        if (_aims.Remove(thief.Id, out EntityId aim))
        {
            _waryUntil[aim] = _now + w.Tuning.ThiefWarySeconds;
        }

        _waited.Remove(thief.Id);
    }

    /// <summary>True once <paramref name="thief"/> has stood ready beside its building for longer than it has patience: there is nothing to take, or no room for it.</summary>
    private bool WaitsForNothing(BotWorld w, UnitState thief, float deltaTime)
    {
        StealingRecord record = w.Match.Definitions.GetUnit(thief.Definition).Stealing!;
        bool waits = thief.Stealing!.Phase == StealingPhase.WaitingForTurn
            || (thief.Stealing.Phase == StealingPhase.Robbing && thief.Stealing.Seconds >= record.Seconds);
        if (!waits)
        {
            _waited.Remove(thief.Id);
            return false;
        }

        float waited = _waited.GetValueOrDefault(thief.Id) + deltaTime;
        _waited[thief.Id] = waited;
        return waited > w.Tuning.ThiefPatienceSeconds;
    }

    /// <summary>
    /// The Station or factory to rob next, of those the Side knows: one whose Goods would pay for fighters it is short of, and then
    /// the nearest by the ground. Null when it knows none that is unguarded and has room.
    /// </summary>
    private EntityId? PickBuilding(BotWorld w)
    {
        EntityId? best = null;
        bool bestIsWanted = false;
        float bestMeters = float.PositiveInfinity;
        foreach (BuildingState building in w.Match.Buildings)
        {
            if (w.IsHq(building) || !w.Match.Fog.HasDiscovered(w.Side, building.Id) || !IsWorthGoingTo(w, building.Id) || !HasRoom(w, building))
            {
                continue;
            }

            bool isWanted = IsWanted(w, building);
            float meters = w.ApproachFromHq(w.RequiredHq, building.Position, building.Footprint);
            if (!float.IsInfinity(meters) && (best == null || (isWanted && !bestIsWanted) || (isWanted == bestIsWanted && meters < bestMeters)))
            {
                (best, bestIsWanted, bestMeters) = (building.Id, isWanted, meters);
            }
        }

        return best;
    }

    /// <summary>The Deposit nearest to an enemy's starting HQ that no thief has looked at lately or is on its way to.</summary>
    private EntityId? PickDeposit(BotWorld w)
    {
        EntityId? best = null;
        float nearest = w.Tuning.ThiefScoutRadius;
        foreach (SideId enemy in MatchFormats.EnemiesOf(w.Match.Settings.Format, w.Side))
        {
            if (w.Match.IsDefeated(enemy) || w.Building(w.Match.StartingHqOf(enemy)) is not BuildingState hq)
            {
                continue;
            }

            foreach (DepositState deposit in w.Match.Deposits)
            {
                float meters = BotWorld.HorizontalDistance(deposit.Position, hq.Position);
                if (meters < nearest && IsWorthGoingTo(w, deposit.Id) && !_aims.ContainsValue(deposit.Id))
                {
                    (best, nearest) = (deposit.Id, meters);
                }
            }
        }

        return best;
    }

    private EntityId? PickHq(BotWorld w) =>
        w.FindNearestEnemyHq() is BuildingState hq && IsWorthGoingTo(w, hq.Id) && HasRoom(w, hq) ? hq.Id : null;

    /// <summary>True for an enemy building that can be robbed, or a Deposit, which nobody is seen to guard and which is not left alone.</summary>
    private bool IsWorthGoingTo(BotWorld w, EntityId aim)
    {
        if (_waryUntil.TryGetValue(aim, out float until) && _now < until)
        {
            return false;
        }

        if (w.Building(aim) is BuildingState building)
        {
            return building.IsAlive && !building.IsUnderConstruction && w.Match.Definitions.CanBeRobbed(building.Definition)
                && !MatchFormats.AreAllies(w.Match.Settings.Format, building.Side, w.Side) && !IsInDanger(w, building.Position);
        }

        return PlaceOf(w, aim) is Vector3 place && !IsInDanger(w, place);
    }

    private static Vector3? PlaceOf(BotWorld w, EntityId aim) =>
        w.Building(aim)?.Position ?? (w.Match.TryGetDeposit(aim, out DepositState deposit) ? deposit.Position : null);

    private bool HasRoom(BotWorld w, BuildingState building)
    {
        int most = 0;
        int going = 0;
        foreach (UnitState unit in w.Units)
        {
            most = SimMath.Max(most, w.Match.Definitions.GetUnit(unit.Definition).Stealing?.ThievesPerBuilding ?? 0);
            going += _aims.TryGetValue(unit.Id, out EntityId aim) && aim == building.Id ? 1 : 0;
        }

        return going < most;
    }

    /// <summary>
    /// True when what <paramref name="building"/> deals in, as it is delivered, is a Good the Side is short of for its fighters.
    /// Which of several recipes an enemy factory runs isn't shown, so the Bot expects the first.
    /// </summary>
    private static bool IsWanted(BotWorld w, BuildingState building)
    {
        DefinitionId? dealtIn = w.Match.Definitions.GetBuilding(building.Definition).StationGood
            ?? w.Match.Definitions.RecipesOf(building.Definition).FirstOrDefault()?.MainGood;
        if (dealtIn is not DefinitionId good)
        {
            return false;
        }

        FactionRecord faction = w.Roster.Faction;
        DefinitionId delivered = faction.UnusedGoodsBecome is DefinitionId instead && !w.Match.Definitions.GoodsUsedBy(faction).Contains(good) ? instead : good;
        return BotEconomyDirector.IsShortForFighters(w.Roster, delivered, w.Stockpile);
    }

    /// <summary>Notes where enemies are that would kill a thief: those in sight that fight, thieves apart, and the defence buildings the Side knows.</summary>
    private void FindDangers(BotWorld w)
    {
        _dangers.Clear();
        w.GetVisibleEnemyUnits(_enemies);
        foreach (UnitState enemy in _enemies)
        {
            if (enemy.PicksTargets && enemy.Stealing == null)
            {
                _dangers.Add(enemy.Position);
            }
        }

        foreach (BuildingState building in w.Match.Buildings)
        {
            if (building.IsOperational && w.IsDefensive(building) && !MatchFormats.AreAllies(w.Match.Settings.Format, building.Side, w.Side)
                && w.Match.Fog.HasDiscovered(w.Side, building.Id))
            {
                _dangers.Add(building.Position);
            }
        }
    }

    private bool IsInDanger(BotWorld w, Vector3 position) =>
        _dangers.Exists(danger => BotWorld.HorizontalDistance(danger, position) <= w.Tuning.ThiefDangerRadius);

    /// <summary>A Deposit in sight needs no look for a while.</summary>
    private void NoteSeenDeposits(BotWorld w)
    {
        foreach (DepositState deposit in w.Match.Deposits)
        {
            if (w.Match.Fog.IsVisible(w.Side, deposit.Position))
            {
                _waryUntil[deposit.Id] = _now + w.Tuning.ThiefWarySeconds;
            }
        }
    }

    private void ForgetTheGone(List<UnitState> thieves)
    {
        foreach (EntityId id in new List<EntityId>(_aims.Keys))
        {
            if (!thieves.Exists(thief => thief.Id == id))
            {
                _aims.Remove(id);
                _waited.Remove(id);
            }
        }
    }
}

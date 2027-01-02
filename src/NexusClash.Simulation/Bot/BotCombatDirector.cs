using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Manages the Bot's Reserve, attack wave launches, fallback timer, HQ recall, and target selection.</summary>
internal sealed partial class BotCombatDirector
{
    private readonly List<EntityId> _reserveUnits = new();
    private readonly List<EntityId> _attackGroup = new();
    private readonly List<UnitState> _visibleEnemyUnitsBuffer = new();
    private readonly List<BuildingState> _visibleEnemyBuildingsBuffer = new();
    private readonly List<EntityId> _readyAttackersBuffer = new();
    private readonly List<EntityId> _groupMoveBuffer = new();

    private readonly BotHeroDirector _hero;
    private readonly BotOathDirector _oaths;
    private readonly BotHoardDirector _hoard;
    private bool _hasEverHadFullReserve;
    private float _hqThreatClearTimer;
    private float _lastHqDamagedTime = -100f;

    public BotCombatDirector(BotHeroDirector hero, BotOathDirector oaths, BotHoardDirector hoard)
    {
        _hero = hero;
        _oaths = oaths;
        _hoard = hoard;
    }

    public IReadOnlyList<EntityId> ReserveUnits => _reserveUnits;
    public IReadOnlyList<EntityId> AttackGroup => _attackGroup;
    public float FirstAttackLaunchSeconds { get; private set; } = -1f;
    public int LaunchCount { get; private set; }
    public bool FallbackTimerRunning { get; private set; }
    public float FallbackTimerElapsed { get; private set; }
    public bool IsHqRecallActive { get; private set; }
    public bool IsAwaitingRegroup { get; private set; }

    /// <summary>True once the Side has a Hero, a free fighter that always comes back, and can make no other: it then holds nobody back, or the match might never end.</summary>
    public bool IsLastPush { get; private set; }

    /// <summary>True once its plan's time to go all in has come: no Reserve, waves twice as strong, no attack called back, and no Hero that goes home to heal.</summary>
    public bool IsAllIn { get; private set; }

    /// <summary>The enemy the last decision found threatening the HQ; none when there was none.</summary>
    public EntityId HqThreat { get; private set; }

    /// <summary>What the attack group goes for, where that is and where the group's middle is; none and null without a group or a target.</summary>
    public EntityId WaveTarget { get; private set; }
    public Vector3? WaveDestination { get; private set; }
    public Vector3? WaveCenter { get; private set; }

    public void AdvanceTimers(float deltaTime)
    {
        if (deltaTime > 0f && FallbackTimerRunning)
        {
            FallbackTimerElapsed += deltaTime;
        }
    }

    /// <summary>Takes the Units that no longer fight out of the Reserve and the attack group.</summary>
    public void PruneDead(BotWorld w)
    {
        w.KeepLiveFighters(_reserveUnits);
        w.KeepLiveFighters(_attackGroup);

        // Those without a weapon have nobody left to help there.
        if (!_attackGroup.Exists(id => w.Unit(id)?.Weapon != null))
        {
            _attackGroup.Clear();
        }
    }

    public bool IsInAttackGroup(EntityId unit) => _attackGroup.Contains(unit);

    /// <summary>True for a fighter that nobody else may send anywhere now: it is in a wave, all are to go, or it has to charge first.</summary>
    public bool IsTaken(UnitState unit) => _attackGroup.Contains(unit.Id) || SendsEverybody || NeedsCharge(unit);

    public bool HasFullReserve(BotWorld w) => CountFullyLoadedReserve(w) >= RequiredReserveCount(w.Tuning);

    public void OnHqDamaged(BotWorld w, BuildingState hq, float matchElapsedSeconds)
    {
        if (IsAllIn)
        {
            return;
        }

        IsHqRecallActive = true;
        _hqThreatClearTimer = 0f;
        _lastHqDamagedTime = matchElapsedSeconds;
        TriggerHqRecall(w, hq);
    }

    public void TickCombatAndDefense(BotWorld w, float deltaTime, float matchElapsedSeconds)
    {
        // The economy may have sent a fighter off to Retrain in this very decision.
        PruneDead(w);
        BotTuningRecord tuning = w.Tuning;
        BuildingState ownHq = w.Hq!;
        IsLastPush = w.Match.HeroOf(w.Side).IsAlive && !w.CanEverMakeFighters();
        IsAllIn = matchElapsedSeconds >= (w.Roster.Plan.AllInAfterSeconds ?? w.SlowAllInAfterSeconds);
        IsHqRecallActive &= !IsAllIn;
        int requiredReserve = RequiredReserveCount(tuning);
        TickCommitment(w);
        if (IsLastPush || IsAllIn || SendsEverybody)
        {
            requiredReserve = 0;
            _reserveUnits.Clear();
        }

        AssignReserveSlots(w, requiredReserve);
        CrewThreatenedTowers(w, deltaTime);

        bool hasFullReserve = CountFullyLoadedReserve(w) >= requiredReserve;
        if (!_hasEverHadFullReserve && hasFullReserve)
        {
            _hasEverHadFullReserve = true;
            FallbackTimerRunning = true;
            FallbackTimerElapsed = 0f;
        }

        EntityId hqThreat = FindHighestPriorityHqThreat(w, ownHq, tuning.HqDefenseRadius);
        HqThreat = hqThreat;
        NoteWave(null);
        if (IsHqRecallActive)
        {
            if (!hqThreat.IsNone)
            {
                _hqThreatClearTimer = 0f;
            }
            else if (deltaTime > 0f)
            {
                _hqThreatClearTimer += deltaTime;
            }

            float grace = tuning.ThreatClearGraceSeconds;
            bool enoughTimeSinceDamage = (matchElapsedSeconds - _lastHqDamagedTime) >= grace;
            if (hqThreat.IsNone && _hqThreatClearTimer >= grace && enoughTimeSinceDamage)
            {
                IsHqRecallActive = false;
                IsAwaitingRegroup = true;
                _hqThreatClearTimer = 0f;
            }
        }

        Vector3 hqRallyPoint = w.GetHqRallyPoint(ownHq);
        KeepRearmedHome(w, hqRallyPoint);
        HuntThieves(w, hqThreat, hqRallyPoint);
        AimOneStrikers(w, hqThreat);
        DriveHomeCombatUnits(w, hqThreat, hqRallyPoint, tuning.RallyArrivalTolerance);
        DriveHomeHelpers(w, hqThreat, hqRallyPoint, tuning.RallyArrivalTolerance);

        bool holdsBack = !IsAllIn && !IsLastPush && _oaths.Stance is BotStance.HoldBack or BotStance.ComeHome;
        if (holdsBack && _oaths.Stance == BotStance.ComeHome && _attackGroup.Count > 0)
        {
            w.Move(_attackGroup, hqRallyPoint, 1.5f);
            _attackGroup.Clear();
        }

        if (!IsHqRecallActive && hqThreat.IsNone && hasFullReserve && !holdsBack)
        {
            TryLaunchAttackGroup(w, hqRallyPoint, matchElapsedSeconds, deltaTime);
        }

        if (_attackGroup.Count > 0 && !TurnsBack(w, hqRallyPoint) && !GoesHomeBeforeStorm(w, hqRallyPoint))
        {
            DriveAttackGroup(w);
        }

        SendToCharge(w, ownHq, hqRallyPoint);
        WakeFlat(w);
    }

    private void TriggerHqRecall(BotWorld w, BuildingState ownHq)
    {
        PruneDead(w);
        EntityId hqThreat = FindHighestPriorityHqThreat(w, ownHq, w.Tuning.HqDefenseRadius);
        Vector3 rallyPoint = w.GetHqRallyPoint(ownHq);
        _groupMoveBuffer.Clear();

        foreach (EntityId attacker in _attackGroup)
        {
            if (w.IsLive(attacker) && !TryIssueRecallAttackOrder(w, attacker, hqThreat))
            {
                _groupMoveBuffer.Add(attacker);
            }
        }

        _attackGroup.Clear();

        foreach (EntityId defender in _reserveUnits)
        {
            if (w.IsLive(defender) && !TryIssueRecallAttackOrder(w, defender, hqThreat))
            {
                _groupMoveBuffer.Add(defender);
            }
        }

        if (_groupMoveBuffer.Count > 0)
        {
            w.Move(_groupMoveBuffer, rallyPoint, 1.5f);
        }
    }

    private static bool TryIssueRecallAttackOrder(BotWorld w, EntityId unit, EntityId threat)
    {
        if (threat.IsNone || w.Unit(unit) is not { IsAlive: true, Weapon: WeaponState combat } fighter || !combat.CanStrike || StrikesOnce(w, fighter))
        {
            return false;
        }

        return w.ForUnit(MatchOrderKind.Attack, unit, threat).Applied;
    }

    private void AssignReserveSlots(BotWorld w, int requiredReserve)
    {
        if (requiredReserve <= 0)
        {
            return;
        }

        List<UnitState> candidates = new();
        foreach (UnitState r in w.Units)
        {
            if (r.IsAlive && r.Weapon != null && w.IsFighter(r) && !_reserveUnits.Contains(r.Id) && !_attackGroup.Contains(r.Id))
            {
                candidates.Add(r);
            }
        }

        // A stable sort: equal candidates keep entity-id order.
        List<UnitState> sorted = new(candidates.Count);
        foreach (UnitState candidate in candidates.OrderByDescending(r => IsHomeGuard(w, r) ? 1 : 0).ThenByDescending(r => w.IsFullyLoaded(r.Id) ? 1 : 0).ThenByDescending(r => r.Weapon?.Ammo ?? 0))
        {
            sorted.Add(candidate);
        }

        int candidateIndex = 0;
        while (_reserveUnits.Count < requiredReserve && candidateIndex < sorted.Count)
        {
            _reserveUnits.Add(sorted[candidateIndex++].Id);
        }

        for (int i = 0; i < _reserveUnits.Count && candidateIndex < sorted.Count; i++)
        {
            if (w.IsFullyLoaded(_reserveUnits[i]))
            {
                continue;
            }

            UnitState replacement = sorted[candidateIndex];
            if (!w.IsFullyLoaded(replacement.Id))
            {
                break;
            }

            _reserveUnits[i] = replacement.Id;
            candidateIndex++;
        }
    }

    private void DriveHomeCombatUnits(BotWorld w, EntityId hqThreat, Vector3 hqRallyPoint, float rallyArrivalTolerance)
    {
        GoodAmounts stockpile = w.Stockpile;
        _groupMoveBuffer.Clear();

        foreach (UnitState unit in w.Units)
        {
            if (!unit.IsAlive || !w.IsFighter(unit) || _hero.IsTravelling(unit.Id) || unit.Weapon is not WeaponState combat)
            {
                continue;
            }

            if (_attackGroup.Contains(unit.Id) || _hunts.ContainsKey(unit.Id) || _strikes.ContainsKey(unit.Id) || BotWorld.IsRearming(combat) || w.Match.RobotErrandOf(unit.Id) != null)
            {
                continue;
            }

            if (!hqThreat.IsNone && combat.CanStrike && !StrikesOnce(w, unit))
            {
                if (!BotWorld.IsAttacking(combat, hqThreat))
                {
                    w.ForUnit(MatchOrderKind.Attack, unit.Id, hqThreat);
                }

                continue;
            }

            if (!w.IsFullyLoaded(unit.Id) && w.CanRearm(unit))
            {
                if (!combat.IsLoaded || (w.MagazineGoodOf(unit) is DefinitionId good && stockpile[good] > 0))
                {
                    w.ForUnit(MatchOrderKind.Rearm, unit.Id, EntityId.None);
                }

                continue;
            }

            if ((combat.Order == CombatOrder.Idle || IsLeftOfWave(w, combat, hqRallyPoint))
                && BotWorld.HorizontalSqrDistance(unit.Position, hqRallyPoint) > rallyArrivalTolerance * rallyArrivalTolerance)
            {
                _groupMoveBuffer.Add(unit.Id);
            }
        }

        if (_groupMoveBuffer.Count > 0)
        {
            w.Move(_groupMoveBuffer, hqRallyPoint, 1.5f);
        }
    }

    private bool TryLaunchAttackGroup(BotWorld w, Vector3 hqRallyPoint, float matchElapsedSeconds, float deltaTime)
    {
        BotTuningRecord tuning = w.Tuning;
        float regroupRadiusSqr = tuning.RegroupRadius * tuning.RegroupRadius;
        bool presses = _oaths.Stance == BotStance.Press || w.Foremost != null;
        if (IsAwaitingRegroup && !presses)
        {
            foreach (EntityId id in _reserveUnits)
            {
                if (w.Unit(id) is { IsAlive: true } res && BotWorld.HorizontalSqrDistance(res.Position, hqRallyPoint) > regroupRadiusSqr)
                {
                    return false;
                }
            }
        }

        _readyAttackersBuffer.Clear();
        foreach (UnitState r in w.Units)
        {
            if (!r.IsAlive || !w.IsFighter(r) || r.Weapon is not WeaponState combat)
            {
                continue;
            }

            if (_reserveUnits.Contains(r.Id) || _attackGroup.Contains(r.Id) || StaysHome(w, r) || BotWorld.IsRearming(combat) || !IsLoadedForWave(w, r) || !IsChargedForWave(w, r, w.RequiredHq))
            {
                continue;
            }

            if (IsAwaitingRegroup && !presses && BotWorld.HorizontalSqrDistance(r.Position, hqRallyPoint) > regroupRadiusSqr)
            {
                continue;
            }

            _readyAttackersBuffer.Add(r.Id);
        }

        // All in, small waves have failed for long enough: the next ones are twice as strong.
        int strength = IsAllIn && !presses ? 2 : 1;
        int normalThreshold = IsLastPush ? 1 : SendsEverybody ? tuning.FallbackLaunchCount : SimMath.Max(1, WaveSize(w) * strength);
        int fallbackThreshold = SimMath.Max(1, FallbackWaveSize(w) * strength);
        float fallbackWait = SimMath.Max(1f, tuning.FallbackWaitSeconds);

        // A small fighter counts for the half place it takes, so a wave of them is as strong as one of whole Units.
        int readyHalfPlaces = 0;
        foreach (EntityId id in _readyAttackersBuffer)
        {
            readyHalfPlaces += w.Match.Definitions.GetUnit(w.Unit(id)!.Definition).HalfPlaces;
        }

        // In a hurry, those that are out already count too, and the new ones join them.
        if (presses && readyHalfPlaces > 0)
        {
            readyHalfPlaces += _attackGroup.Count * UnitRecord.WholePlace;
        }

        bool normalReady = readyHalfPlaces >= normalThreshold * UnitRecord.WholePlace;
        bool fallbackReady = FallbackTimerRunning
            && FallbackTimerElapsed >= fallbackWait
            && readyHalfPlaces >= fallbackThreshold * UnitRecord.WholePlace;

        if ((!normalReady && !fallbackReady) || (!IsLastPush && !presses && _hero.IsHealing(w)) || WouldMeetStorm(w) || WouldTurnBack(w) || WaitsToGoAsOne(w, normalReady || fallbackReady))
        {
            return false;
        }

        if (!presses && !IsLastPush && !IsAllIn && _hoard.HoldsWave(w, deltaTime))
        {
            return false;
        }

        _attackGroup.AddRange(_readyAttackersBuffer);
        AddHelpers(w);
        IsAwaitingRegroup = false;
        LaunchCount++;
        if (FirstAttackLaunchSeconds < 0f)
        {
            FirstAttackLaunchSeconds = matchElapsedSeconds;
        }

        FallbackTimerRunning = true;
        FallbackTimerElapsed = 0f;
        return true;
    }

    private EntityId FindHighestPriorityHqThreat(BotWorld w, BuildingState ownHq, float hqDefenseRadius)
    {
        Vector3 hqPos = ownHq.Position;
        float maxDistSqr = hqDefenseRadius * hqDefenseRadius;

        w.GetVisibleEnemyUnits(_visibleEnemyUnitsBuffer);
        w.GetVisibleEnemyBuildings(_visibleEnemyBuildingsBuffer);

        EntityId bestCombatThreat = EntityId.None;
        float bestCombatDistSqr = float.MaxValue;
        EntityId bestOtherThreat = EntityId.None;
        float bestOtherDistSqr = float.MaxValue;

        foreach (UnitState enemy in _visibleEnemyUnitsBuffer)
        {
            float distSqr = BotWorld.HorizontalSqrDistance(enemy.Position, hqPos);
            if (distSqr > maxDistSqr)
            {
                continue;
            }

            if (enemy.PicksTargets)
            {
                if (distSqr < bestCombatDistSqr)
                {
                    bestCombatDistSqr = distSqr;
                    bestCombatThreat = enemy.Id;
                }
            }
            else if (distSqr < bestOtherDistSqr)
            {
                bestOtherDistSqr = distSqr;
                bestOtherThreat = enemy.Id;
            }
        }

        foreach (BuildingState enemyBuilding in _visibleEnemyBuildingsBuffer)
        {
            if (!w.IsDefensive(enemyBuilding))
            {
                continue;
            }

            float distSqr = BotWorld.HorizontalSqrDistance(enemyBuilding.Position, hqPos);
            if (distSqr <= maxDistSqr && distSqr < bestCombatDistSqr)
            {
                bestCombatDistSqr = distSqr;
                bestCombatThreat = enemyBuilding.Id;
            }
        }

        return bestCombatThreat.IsNone ? bestOtherThreat : bestCombatThreat;
    }

    private static int RequiredReserveCount(BotTuningRecord tuning) => SimMath.Max(0, tuning.ReserveCount);

    private int CountFullyLoadedReserve(BotWorld w)
    {
        int count = 0;
        foreach (EntityId id in _reserveUnits)
        {
            if (w.IsFullyLoaded(id))
            {
                count++;
            }
        }

        return count;
    }
}

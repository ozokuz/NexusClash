using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The match's buildings and Construction sites: placement (a side-effect-free check and an order),
/// construction, damage, recovery and Deconstruct. Each live footprint is an obstacle in the
/// pathfinder under the building's entity id. Removed buildings leave the list at the next
/// <see cref="ApplyBuildingRemovals"/>, which also applies the tick's navmesh changes (depleted
/// Deposits included) once.
/// </summary>
public sealed partial class Match
{
    private readonly List<BuildingState> _buildings = new();
    private readonly Dictionary<EntityId, BuildingState> _buildingsById = new();
    private readonly EntityId[] _startingHqs = new EntityId[SideIds.All.Count];

    /// <summary>Every building and Construction site in entity-id order; destroyed ones stay until <see cref="ApplyBuildingRemovals"/>.</summary>
    public IReadOnlyList<BuildingState> Buildings => _buildings;

    public bool TryGetBuilding(EntityId id, out BuildingState building)
    {
        return _buildingsById.TryGetValue(id, out building!);
    }

    public BuildingState GetBuilding(EntityId id)
    {
        return _buildingsById.TryGetValue(id, out BuildingState? building)
            ? building
            : throw new KeyNotFoundException($"The match has no building {id}.");
    }

    /// <summary>The HQ <paramref name="side"/> started with; <see cref="EntityId.None"/> when it has none, as what is neutral never has.</summary>
    public EntityId StartingHqOf(SideId side) => side == SideId.Neutral ? EntityId.None : _startingHqs[(int)side];

    /// <summary>
    /// Adds a building of <paramref name="definition"/> outright at <paramref name="placement"/>,
    /// finished or as a fresh Construction site: a Side's first HQ becomes its starting HQ. The match
    /// places the Map's HQs itself; the game adds HQs of a match without a Map, and tests stage
    /// buildings with it.
    /// </summary>
    public EntityId AddBuilding(SideId side, DefinitionId definition, BuildPlacement placement, bool underConstruction = false)
    {
        BuildingState building = CreateBuilding(side, Definitions.GetBuilding(definition), placement, underConstruction);
        Pathfinder.ApplyChanges();
        return building.Id;
    }

    /// <summary>
    /// <see cref="AddBuilding(SideId, DefinitionId, BuildPlacement, bool)"/> at the placement turned
    /// by <paramref name="rotation"/> whose footprint centre is nearest <paramref name="near"/>.
    /// </summary>
    public EntityId AddBuilding(
        SideId side, DefinitionId definition, Vector3 near, BuildRotation rotation = BuildRotation.Deg0, bool underConstruction = false) =>
        AddBuilding(side, definition, BuildGrid.Near(Definitions.GetBuilding(definition), near, rotation), underConstruction);

    /// <summary>
    /// Starts a Construction site of <paramref name="definition"/> for <paramref name="side"/> at
    /// <paramref name="placement"/> when <see cref="CheckPlacement(SideId, DefinitionId, BuildPlacement)"/>
    /// accepts it, charging its cost to the Side's Goods there, and sends the Team's Idle Units on the
    /// footprint or its ring off to the places the check found (#54). Orders reach it through <see cref="Submit"/>.
    /// </summary>
    private PlacementRejection PlaceSite(SideId side, DefinitionId definition, BuildPlacement placement, out EntityId created)
    {
        created = EntityId.None;
        PlacementCheck check = CheckPlacement(side, definition, placement);
        if (!check.IsValid)
        {
            return check.Rejection;
        }

        BuildingRecord record = Definitions.GetBuilding(definition);
        PlacementRejection room = CheckPhysicalRoom(record, placement, check.Position);
        if (room != PlacementRejection.None)
        {
            return room;
        }

        if (!Goods.TryCharge(side, GoodsContext.At(check.Position), record.Cost))
        {
            return PlacementRejection.InsufficientResources;
        }

        // CheckPlacement found that it can.
        Pay(side, Economy.Credits.Of(record.Credits));

        BuildingState site = CreateBuilding(side, record, placement, underConstruction: true);
        BuildOverStakes(side, site.NavFootprint);
        Pathfinder.ApplyChanges();
        SendUnitsOffSite();
        created = site.Id;
        return PlacementRejection.None;
    }

    /// <summary>Assigns Unit <paramref name="unit"/> to build <paramref name="site"/>; false when it isn't a live Construction site.</summary>
    private bool AssignBuilder(EntityId site, EntityId unit)
    {
        return _buildingsById.TryGetValue(site, out BuildingState? building) && building.AddBuilder(unit);
    }

    /// <summary>Finishes Construction site <paramref name="site"/> at once (staging and tests); false when it isn't one.</summary>
    public bool FinishConstruction(EntityId site)
    {
        return _buildingsById.TryGetValue(site, out BuildingState? building) && building.FinishConstruction();
    }

    /// <summary>Takes Unit <paramref name="unit"/> off <paramref name="site"/>; the progress stays (ADR 0003).</summary>
    private bool ReleaseBuilder(EntityId site, EntityId unit)
    {
        return _buildingsById.TryGetValue(site, out BuildingState? building) && building.RemoveBuilder(unit);
    }

    /// <summary>
    /// Deals <paramref name="amount"/> damage to building <paramref name="id"/> at once and, for an attack, opens its
    /// under-attack window. True when the hit destroyed it: its footprint leaves the navmesh at the
    /// next <see cref="ApplyBuildingRemovals"/>.
    /// </summary>
    /// <param name="by">The Side that gets the credit for destroying it; none when nobody attacked.</param>
    /// <param name="source">What destroys it, which defeats those inside too.</param>
    private bool DamageBuilding(EntityId id, int amount, bool isAttack = true, SideId? by = null, EntityId source = default)
    {
        if (!_buildingsById.TryGetValue(id, out BuildingState? building))
        {
            return false;
        }

        if (!building.TakeDamage(amount, isAttack ? Definitions.Rules.RemovalUnderAttackSeconds : 0f))
        {
            EvacuateIfBadlyDamaged(building);
            return false;
        }

        NoteExplosion(building);
        NoteDestroyed(by, building);
        KillUnitsInside(building, by, source);
        ReleaseFootprint(building);
        return true;
    }

    /// <summary>
    /// Starts taking building <paramref name="id"/> apart over a share of its construction time (a
    /// Construction site: of its progress). A site with no progress is removed at once with its full
    /// cost back. The game checks the Deconstruct is allowed first. True when the building was removed now.
    /// </summary>
    private bool BeginDeconstruct(EntityId id)
    {
        if (!_buildingsById.TryGetValue(id, out BuildingState? building) || building.IsDeconstructing || !building.IsAlive)
        {
            return false;
        }

        building.StopCrank();
        Evacuate(building);
        WithdrawOffer(building.Id);
        MatchRulesRecord rules = Definitions.Rules;
        if (building.IsUnderConstruction && building.ConstructionElapsed <= 0f)
        {
            Refund(building, 1f);
            Remove(building);
            return true;
        }

        float full = SimMath.Max(0f, Definitions.GetBuilding(building.Definition).ConstructionSeconds);
        float duration = (building.IsUnderConstruction ? building.ConstructionElapsed : full) * rules.DeconstructDurationFraction;
        if (LandRules is LandRecord land && !building.IsUnderConstruction)
        {
            duration = land.TakeDownSeconds;
        }

        building.StartDeconstruct(duration);
        if (duration > 0f)
        {
            return false;
        }

        CompleteDeconstruct(building);
        return true;
    }

    /// <summary>Stops a running Deconstruct at no cost, as the CancelDeconstruct order does; false when none was running.</summary>
    private bool CancelDeconstruct(EntityId id)
    {
        return _buildingsById.TryGetValue(id, out BuildingState? building) && building.CancelDeconstruct();
    }

    /// <summary>
    /// Runs one tick of <paramref name="side"/>'s buildings in entity-id order: Deconstruct, then
    /// construction, then wear from its Crank and recovery, then factory production and arrivals, then its Turret, for each building still standing. <paramref name="matchEnded"/> stops progress and
    /// recovery (until the match result moves in, #19).
    /// </summary>
    private void TickBuildingsOf(SideId side, bool matchEnded)
    {
        ISimulationProfiler? profiler = _profiler;
        // Ticking may add buildings (a factory part never does today); walk a copy of the ids.
        foreach (EntityId id in BuildingIdsOf(side))
        {
            BuildingState building = _buildingsById[id];
            if (!building.IsAlive)
            {
                continue;
            }

            if (profiler == null)
            {
                TickBuilding(id, matchEnded);
                if (building.IsAlive && building.Turret != null)
                {
                    TickTurret(building, building.Turret, matchEnded);
                }

                continue;
            }

            profiler.BeginSection(SimulationProfileSection.BuildingsAndProduction);
            try
            {
                TickBuilding(id, matchEnded);
            }
            finally
            {
                profiler.EndSection(SimulationProfileSection.BuildingsAndProduction);
            }

            if (building.IsAlive && building.Turret != null)
            {
                profiler.BeginSection(SimulationProfileSection.CombatAndShots);
                try
                {
                    TickTurret(building, building.Turret, matchEnded);
                }
                finally
                {
                    profiler.EndSection(SimulationProfileSection.CombatAndShots);
                }
            }
        }
    }

    /// <summary>
    /// Runs one tick of building <paramref name="id"/> alone: Deconstruct, then construction, then
    /// recovery, then its factory production, the training inside it, its arrivals and its Hero, then what Heroes' abilities do to it. <see cref="TickBuildingsOf"/> runs it for each building of a Side; tests isolate one building with it.
    /// </summary>
    private void TickBuilding(EntityId id, bool matchEnded)
    {
        if (!_buildingsById.TryGetValue(id, out BuildingState? building) || !building.IsAlive)
        {
            return;
        }

        float tickSeconds = TickRate.TickSeconds;
        MatchRulesRecord rules = Definitions.Rules;
        if (building.AdvanceDeconstruct(tickSeconds, matchEnded))
        {
            CompleteDeconstruct(building);
        }

        if (!building.IsAlive || matchEnded)
        {
            return;
        }

        if (building.IsUnderConstruction && !building.IsDeconstructing && !building.Conditions.IsBraced && !AnyUnitOnFootprint(building))
        {
            if (building.AdvanceConstruction(tickSeconds * PaceOfBuilders(building), CountActiveBuilders(building), rules))
            {
                ReleaseBuildersOf(building.Id);
                NoteFinished(building.Side);
                _tickEvents.Add(new ConstructionFinished(_tick, building.Side, building.Position, building.Id));
            }
        }

        WearDown(building);
        if (!building.IsAlive)
        {
            return;
        }

        if (!building.RunsCranked)
        {
            building.AdvanceRecovery(tickSeconds, rules);
        }

        if (building.Side != SideId.Neutral)
        {
            ReopenWhenRecovered(building);
            TickBigger(building);
            TickProduction(building);
            TickRetraining(building);
            TickArrivals(building);
            TickHeroHome(building);
        }

        if (building.Conditions.Tick(tickSeconds))
        {
            Remove(building);
        }
    }

    /// <summary>
    /// Drops destroyed and removed buildings from <see cref="Buildings"/> and applies the navmesh
    /// changes their footprints made, once, in entity-id order; each destroyed one leaves with an
    /// <see cref="EntityDestroyed"/> event. The movement phase ends with it; the game also calls it
    /// right after a building goes outside a tick.
    /// </summary>
    private void ApplyBuildingRemovals()
    {
        int kept = 0;
        for (int i = 0; i < _buildings.Count; i++)
        {
            BuildingState building = _buildings[i];
            if (building.IsAlive)
            {
                _buildings[kept++] = building;
                continue;
            }

            _buildingsById.Remove(building.Id);
            if (building.IsDestroyed)
            {
                LeaveWreckOf(building);
                _tickEvents.Add(new EntityDestroyed(_tick, building.Side, building.Position, building.Id));
            }
        }

        _buildings.RemoveRange(kept, _buildings.Count - kept);
        // The tick's one navmesh batch: removed buildings and depleted Deposits leave it together, and Deposits that came back enter it.
        Pathfinder.ApplyChanges();
    }

    /// <summary>The number of finished, live HQs <paramref name="side"/> has: a Side with none is Defeated.</summary>
    internal int CountFinishedHqs(SideId side)
    {
        int count = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsAlive && !building.IsUnderConstruction && IsHq(building))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Rebuilds the navmesh after a restore from the Map's terrain, then every live building's and
    /// undepleted Deposit's footprint and every Hero's wall under its id, and puts the navigation version back, so Units
    /// repath exactly as they did when the keyframe was taken. Footprints that were waiting to leave
    /// the navmesh wait again.
    /// </summary>
    private void RestoreNavigation(int navigationVersion, List<EntityId> pendingRemovals)
    {
        List<KeyValuePair<EntityId, NavFootprint>> obstacles = new();
        List<KeyValuePair<EntityId, NavFootprint>> removing = new();
        foreach (DepositState deposit in _deposits)
        {
            KeyValuePair<EntityId, NavFootprint> entry = new(deposit.Id, FootprintOf(deposit));
            if (!deposit.IsDepleted)
            {
                obstacles.Add(entry);
            }
            else if (pendingRemovals.Contains(deposit.Id))
            {
                removing.Add(entry);
            }
        }

        foreach (BuildingState building in _buildings)
        {
            KeyValuePair<EntityId, NavFootprint> entry = new(building.Id, building.NavFootprint);
            if (building.IsAlive)
            {
                obstacles.Add(entry);
            }
            else if (pendingRemovals.Contains(building.Id))
            {
                removing.Add(entry);
            }
        }

        foreach (UnitState unit in _units)
        {
            if (unit.Hero is { IsWall: true } hero)
            {
                obstacles.Add(new(unit.Id, hero.Wall));
            }
        }

        if (_exchange is Economy.Exchange exchange)
        {
            obstacles.Add(new(exchange.Id, exchange.NavFootprint));
        }

        Pathfinder.Restore(obstacles, removing, navigationVersion);
    }

    private bool IsHq(BuildingState building) => Definitions.GetBuilding(building.Definition).IsHq;

    private List<EntityId> BuildingIdsOf(SideId side)
    {
        List<EntityId> ids = new();
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side)
            {
                ids.Add(building.Id);
            }
        }

        return ids;
    }

    /// <summary>How many Workers stand at Construction site <paramref name="site"/> building it now.</summary>
    internal int CountActiveBuilders(EntityId site) =>
        _buildingsById.TryGetValue(site, out BuildingState? state) ? CountActiveBuilders(state) : 0;

    private int CountActiveBuilders(BuildingState site)
    {
        int active = 0;
        foreach (EntityId unit in site.Builders)
        {
            if (IsActivelyBuilding(unit, site.Id))
            {
                active++;
            }
        }

        return active;
    }

    private BuildingState CreateBuilding(SideId side, BuildingRecord record, BuildPlacement placement, bool underConstruction)
    {
        if (side == SideId.Neutral && (record.IsHq || record.HeroHome != null))
        {
            throw new ArgumentException("An HQ or a Hero building needs a Side.", nameof(side));
        }

        BuildingState building = new(AllocateId(), side, record, placement, GroundCenterOf(record, placement), underConstruction);
        _buildings.Add(building);
        _buildingsById.Add(building.Id, building);
        ChooseFirstRecipe(building);
        if (record.IsHq && _startingHqs[(int)side].IsNone)
        {
            _startingHqs[(int)side] = building.Id;
            // Null while the constructor places the Map's HQs; it then discovers them itself.
            Fog?.DiscoverKnownEnemyHqs();
        }

        Pathfinder.SetFootprint(building.Id, building.NavFootprint);
        return building;
    }

    private void CompleteDeconstruct(BuildingState building)
    {
        Refund(building, Definitions.Rules.DeconstructRefundFraction);
        Remove(building);
    }

    private void Remove(BuildingState building)
    {
        building.MarkRemoved();
        ReleaseFootprint(building);
    }

    private void ReleaseFootprint(BuildingState building)
    {
        NoteHqLost(building);
        WithdrawOffer(building.Id);
        if (IsHq(building) && !building.IsUnderConstruction)
        {
            CancelHqDeconstructsWithoutAnotherHq(building.Side);
        }

        Pathfinder.RemoveFootprint(building.Id);
        EndProduction(building);
    }

    /// <summary>
    /// An HQ may be Deconstructed only while its Side has another finished HQ: once that one is lost,
    /// every running HQ Deconstruct of <paramref name="side"/> is cancelled at no cost.
    /// </summary>
    private void CancelHqDeconstructsWithoutAnotherHq(SideId side)
    {
        foreach (BuildingState other in _buildings)
        {
            if (other.Side == side && other.IsAlive && other.IsDeconstructing && IsHq(other) && !HasAnotherStandingHq(other))
            {
                other.CancelDeconstruct();
            }
        }
    }

    /// <summary>Puts <paramref name="fraction"/> of the building's cost, and of what making it Bigger did, each Good rounded down, back into its Side's Goods there, and of a site as much of its Credits.</summary>
    private void Refund(BuildingState building, float fraction)
    {
        GoodsContext at = new(building.Id, building.Position);
        RefundShare(building.Side, at, Definitions.GetBuilding(building.Definition).Cost, fraction);
        RefundShare(building.Side, at, PaidToEnlarge(building), fraction);
        if (building.IsUnderConstruction)
        {
            // Once it is finished its Hero is there for good, and that was the price.
            BooksOf(building.Side)?.Receive(Lowered(Economy.Credits.Of(Definitions.GetBuilding(building.Definition).Credits), fraction));
        }
    }

    /// <summary>Gives <paramref name="fraction"/> of <paramref name="cost"/>, each Good rounded down, to <paramref name="side"/>.</summary>
    private void RefundShare(SideId side, GoodsContext at, GoodAmounts cost, float fraction)
    {
        foreach (GoodAmount amount in cost)
        {
            Goods.Deposit(side, at, amount.Good, RoundDown(amount.Amount * fraction));
        }
    }

    private static int RoundDown(float value) => (int)SimMath.Floor(value);

    private void SpawnHqs(GeneratedMap map)
    {
        IReadOnlyList<SideId> sides = MatchFormats.Sides(Settings.Format);
        for (int i = 0; i < sides.Count && i < map.HqCount; i++)
        {
            Vector3 position = i switch
            {
                0 => map.PlayerHq,
                1 => map.OrangeHq,
                _ => map.ExtraHqs[i - 2],
            };
            BuildingRecord hq = Definitions.GetBuilding(Factions[i].Hq);
            CreateBuilding(sides[i], hq, BuildGrid.Near(hq, position), underConstruction: false);
        }
    }

    /// <summary>
    /// The buildings whose footprints were taken out of the navmesh but wait for the next
    /// <see cref="ApplyBuildingRemovals"/> (or other rebuild), in id order: until then paths still go round them.
    /// </summary>
    private List<EntityId> WalkPendingRemovals(IStateWalker walker)
    {
        List<EntityId> pending = new();
        if (!walker.IsReading)
        {
            foreach (EntityId id in Pathfinder.PendingRemovals)
            {
                // Positive ids are the match's buildings and Deposits, the only obstacles that leave the navmesh.
                if (id.Value > 0)
                {
                    pending.Add(id);
                }
            }
        }

        int count = pending.Count;
        walker.Walk(ref count);
        for (int i = 0; i < count; i++)
        {
            int id = walker.IsReading ? 0 : pending[i].Value;
            walker.Walk(ref id);
            if (walker.IsReading)
            {
                pending.Add(new EntityId(id));
            }
        }

        return pending;
    }

    private void WalkBuildings(IStateWalker walker)
    {
        for (int i = 0; i < _startingHqs.Length; i++)
        {
            int hq = _startingHqs[i].Value;
            walker.Walk(ref hq);
            _startingHqs[i] = new EntityId(hq);
        }

        int count = _buildings.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _buildings.Clear();
            _buildingsById.Clear();
            for (int i = 0; i < count; i++)
            {
                BuildingState building = new();
                building.Walk(walker);
                _buildings.Add(building);
                _buildingsById.Add(building.Id, building);
            }

            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.Walk(walker);
        }
    }
}

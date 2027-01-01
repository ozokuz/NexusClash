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

/// <summary>The Side phase of buildings: what each of them does in a tick, one after the other in entity-id order.</summary>
public sealed partial class Match
{
    /// <summary>
    /// Runs one tick of <paramref name="side"/>'s buildings in entity-id order: Deconstruct, then
    /// construction, then wear from its Crank and recovery, then factory production and arrivals, then its Turret, for each building still standing. <paramref name="matchEnded"/> stops progress and
    /// recovery (until the match result moves in, #19).
    /// </summary>
    private void TickBuildingsOf(SideId side, bool matchEnded)
    {
        ISimulationProfiler? profiler = _profiler;
        using CountScope counts = CountNewcomersOnce();
        // Ticking may add buildings (a factory part never does today); walk a copy of the ids.
        foreach (EntityId id in BuildingIdsOf(side))
        {
            BuildingState building = _buildingsById[id];
            if (!building.IsAlive)
            {
                continue;
            }

            NewcomerMark mark = MarkOf(building);
            if (profiler == null)
            {
                TickBuilding(id, matchEnded);
                if (building.IsAlive && building.Turret != null)
                {
                    TickTurret(building, building.Turret, matchEnded);
                }

                ForgetNewcomers(building, mark);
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

            ForgetNewcomers(building, mark);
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
        NewcomerMark mark = MarkOf(building);
        if (building.AdvanceDeconstruct(tickSeconds, matchEnded))
        {
            CompleteDeconstruct(building);
        }

        if (!building.IsAlive || matchEnded)
        {
            return;
        }

        if (building.WaitsForGround)
        {
            ClaimGround(building);
            LookAtWay(building);
        }

        if (building.IsUnderConstruction && !building.WaitsForGround && !building.IsDeconstructing && !building.Conditions.IsBraced && !(building.IsSolid && AnyUnitOnFootprint(building)) && HasGoodsToBuild(building)
            && !IsHeld(building.Id))
        {
            if (building.AdvanceConstruction(tickSeconds * PaceOfBuilders(building), BuildersFor(building), rules))
            {
                FinishStores(building);
                ReleaseBuildersOf(building.Id);
                NoteFinished(building.Side);
                NoteBuilt(building);
                _tickEvents.Add(new ConstructionFinished(_tick, building.Side, building.Position, building.Id));
            }
        }

        TakeRoot(building);
        WearDown(building);
        if (!building.IsAlive)
        {
            return;
        }

        if (!building.RunsCranked)
        {
            TickMending(building);
        }

        if (building.Side != SideId.Neutral)
        {
            ReopenWhenRecovered(building);
            TickClosed(building);
        }

        if (!building.IsDamaged)
        {
            building.Conditions.Mend();
        }

        if (building.Side != SideId.Neutral)
        {
            TickProduction(building);
            TickRetraining(building);
            // A home that was finished in this very tick already brings people into its own beds.
            ForgetNewcomers(building, mark);
            TickArrivals(building);
            TickHeroHome(building);
        }

        if (building.Conditions.Tick(tickSeconds))
        {
            Remove(building);
        }
        else if (HasKnowHow)
        {
            TickKnowHow(building);
        }
    }
}

using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Roads;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Timed ground that burns (<see cref="BurnRecord"/>, ADR 0058), such as a channel that fills with lava. When it closes, what stands and lies there is lost for good; when it opens, its Deposits are as new and richer.
/// Beside it nothing needs fuel.
/// </summary>
public sealed partial class Match
{
    /// <summary>How far each cell of the Map is from ground that burns (<see cref="ChamferDistance"/>). It follows from the Map, so it isn't walked.</summary>
    private int[]? _toHeat;

    private BurnRecord? GroundBurn => HasTimedGround ? Environment.TimedGround!.Burn : null;

    /// <summary>True for a place on ground that burns when it closes next, which everybody knows from the order of the Storms.</summary>
    internal bool IsGroundDoomed(Vector3 position, float halfX, float halfZ) => GroundBurn != null && GroundAhead is var ahead && ahead.NextClosed is not 0 and int next && Map!.Terrain.IsAreaClosed(position, halfX, halfZ, next);

    /// <summary>True for a building that the heat of such ground keeps warm: whatever it burns costs nothing there.</summary>
    internal bool IsOnHotGround(BuildingState building)
    {
        if (GroundBurn is not { HeatReach: > 0f } burn || Map is not GeneratedMap map || !map.Terrain.TryWorldToCell(building.Position, out int x, out int z))
        {
            return false;
        }

        MapTerrain terrain = map.Terrain;
        _toHeat ??= ChamferDistance.From(terrain.CellsX, terrain.CellsZ, cell => terrain.MarkAt(cell) != 0, borderIsSource: false);
        float reach = burn.HeatReach + (SimMath.Max(building.Footprint.X, building.Footprint.Y) * 0.5f);
        return _toHeat[terrain.Index(x, z)] * MapTerrain.CellSize / GroundDistanceField.StraightCost <= reach;
    }

    /// <summary><paramref name="inputs"/> of a batch in <paramref name="building"/> without the fuel that the heat of the ground saves. A Generator burns all it takes.</summary>
    private GoodAmounts WithoutHeat(BuildingState building, FactoryRecipeRecord recipe, GoodAmounts inputs)
    {
        if (GroundBurn == null || (recipe.Fuel == null && !IsGenerator(building)) || !IsOnHotGround(building))
        {
            return inputs;
        }

        return IsGenerator(building) ? [] : inputs.Less(recipe.Fuel!.Value, inputs[recipe.Fuel.Value]);
    }

    /// <summary>The ground with the marks in <paramref name="closes"/> closes: buildings, roads, Carts and piles there are gone. An HQ never stands on such ground.</summary>
    private void BurnWhatStandsOn(int closes)
    {
        if (closes == 0 || GroundBurn == null)
        {
            return;
        }

        MapTerrain terrain = Map!.Terrain;
        foreach (BuildingState building in _buildings.FindAll(each => each.IsAlive && !IsHq(each) && terrain.IsAreaClosed(each.Position, each.Footprint.X * 0.5f, each.Footprint.Y * 0.5f, closes)))
        {
            DealDamage(building.Id, building.Hp, EntityId.None);
        }

        if (_roads is RoadNetwork roads)
        {
            foreach (CartState cart in (CartState[])[.. _fleet?.Carts ?? []])
            {
                if (cart.At.IsNone && terrain.IsClosedAt(cart.Position, closes))
                {
                    SwallowCart(_fleet!, cart);
                }
            }

            List<int> cells = [];
            System.ReadOnlySpan<byte> codes = roads.Codes;
            for (int cell = 0; cell < codes.Length; cell++)
            {
                if (codes[cell] != 0 && terrain.IsClosedAt(roads.CenterOf(cell), closes))
                {
                    cells.Add(cell);
                }
            }

            TearUp(roads, cells);
        }

        foreach (GroundPile pile in _piles)
        {
            if (terrain.IsClosedAt(pile.Position, closes))
            {
                // It is gone with this tick, and counted as any other whose time is up.
                pile.Tick(pile.SecondsLeft);
            }
        }
    }

    /// <summary>The ground with the marks in <paramref name="opens"/> has cooled: each Deposit there is as new, and nobody can be in its place yet.</summary>
    private void RenewGround(int opens)
    {
        if (opens == 0 || GroundBurn is not { RenewPercent: > 0 } burn)
        {
            return;
        }

        foreach (DepositState deposit in _deposits)
        {
            if (deposit.PlaceGood is not DefinitionId good || !Map!.Terrain.IsClosedAt(deposit.Position, opens))
            {
                continue;
            }

            bool wasGone = deposit.IsDepleted;
            deposit.Renew(DepositYieldOf(good) * burn.RenewPercent / 100);
            if (wasGone)
            {
                EnterNavmesh(deposit);
            }
        }
    }
}

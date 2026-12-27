using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.World;

/// <summary>
/// Instantiates the views of a match's Deposits, which the simulation placed from the
/// <see cref="GeneratedMap"/>'s Clusters. How each Deposit is turned and sized is drawn from the Map
/// seed and its entity id, so that the Host, every LAN Guest and every Replay draw it alike.
/// </summary>
public static class DepositSpawner
{
    private const int AppearanceSeedSalt = 0x5EED;

    /// <summary>One view per Deposit of <paramref name="match"/>, bound to it by entity id.</summary>
    public static List<Deposit> SpawnViews(SimulationMatch match, GeneratedMap map, MatchConfig config, Node3D container)
    {
        List<Deposit> spawned = new();
        foreach (DepositState state in match.Deposits)
        {
            spawned.Add(SpawnView(match, state, config, container, map));
        }

        return spawned;
    }

    /// <summary>How the Deposit <paramref name="id"/> of a match on <paramref name="map"/> is turned, in degrees, and sized.</summary>
    internal static (float YawDegrees, float Scale) AppearanceOf(GeneratedMap? map, EntityId id)
    {
        if (map == null)
        {
            return (0f, 1f);
        }

        MapRandom random = new(MapRandom.DeriveAttemptSeed(MapRandom.DeriveAttemptSeed(map.Seed, map.Attempt) ^ AppearanceSeedSalt, id.Value));
        return ((float)random.Range(0.0, 360.0), (float)random.Range(0.88, 1.14));
    }

    /// <summary>A view of <paramref name="state"/>, bound to it, that looks as the <paramref name="map"/> has it.</summary>
    public static Deposit SpawnView(SimulationMatch match, DepositState state, MatchConfig config, Node3D container, GeneratedMap? map)
    {
        (float yRotationDegrees, float scaleMultiplier) = AppearanceOf(map, state.Id);
        GoodDefinition definition = config.GetGoodDefinition(state.Good) ?? Deposit.GetGoodDefinition(state.Good);
        Deposit deposit = CreateDeposit(state.Good, definition, state.Position.ToGodot(), yRotationDegrees, scaleMultiplier, container, state.Id.Value, state.MaxYield, config.EnvironmentDepositScene(state.Good));
        deposit.Bind(match, state.Id);
        return deposit;
    }

    internal static Deposit CreateDeposit(
        DefinitionId good,
        GoodDefinition definition,
        Vector3 position,
        float yRotationDegrees,
        float scaleMultiplier,
        Node3D container,
        int index,
        int? yield = null,
        PackedScene? scene = null)
    {
        var deposit = Deposit.Instantiate(good, definition, yield ?? definition.DepositYield, scene);
        deposit.Name = $"Deposit_{good.Value.ToPascalCase()}_{index}";
        deposit.Position = position;
        deposit.SetAppearance(yRotationDegrees, scaleMultiplier);
        container.AddChild(deposit);
        return deposit;
    }
}

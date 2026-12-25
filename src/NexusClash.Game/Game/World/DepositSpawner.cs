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
/// <see cref="GeneratedMap"/>'s Clusters. The rotation and size jitter of each Deposit are drawn
/// from the Map seed, in entity-id order.
/// </summary>
public static class DepositSpawner
{
    private const int AppearanceSeedSalt = 0x5EED;

    /// <summary>One view per Deposit of <paramref name="match"/>, bound to it by entity id.</summary>
    public static List<Deposit> SpawnViews(SimulationMatch match, GeneratedMap map, MatchConfig config, Node3D container)
    {
        List<Deposit> spawned = new();
        MapRandom appearance = new(MapRandom.DeriveAttemptSeed(map.Seed, map.Attempt) ^ AppearanceSeedSalt);
        foreach (DepositState state in match.Deposits)
        {
            float yRotation = (float)appearance.Range(0.0, 360.0);
            float scale = (float)appearance.Range(0.88, 1.14);
            spawned.Add(SpawnView(match, state, config, container, yRotation, scale));
        }

        return spawned;
    }

    /// <summary>A view of <paramref name="state"/>, bound to it, with the given appearance.</summary>
    public static Deposit SpawnView(SimulationMatch match, DepositState state, MatchConfig config, Node3D container, float yRotationDegrees = 0f, float scaleMultiplier = 1f)
    {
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

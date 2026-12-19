using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Goods;

namespace NexusClash.World;

/// <summary>
/// Instantiates the Deposits of a <see cref="GeneratedMap"/>'s Clusters. Positions come from the
/// generator; the rotation and size jitter of each Deposit are drawn from the Map seed too.
/// </summary>
public static class DepositSpawner
{
    private const int AppearanceSeedSalt = 0x5EED;

    public static List<Deposit> SpawnClusters(GeneratedMap map, MatchConfig config, Node3D container)
    {
        List<Deposit> spawned = new();
        MapRandom appearance = new(MapRandom.DeriveAttemptSeed(map.Seed, map.Attempt) ^ AppearanceSeedSalt);
        int nextDepositIndex = 1;
        foreach (GeneratedCluster cluster in map.Clusters)
        {
            GoodDefinition definition = config.GetGoodDefinition(cluster.Type.ToGoodType()) ?? Deposit.GetGoodDefinition(cluster.Type);
            int yield = config.GetDepositYield(cluster.Type);
            foreach (Vector3 position in cluster.Deposits.Select(deposit => deposit.ToGodot()))
            {
                float yRotation = (float)appearance.Range(0.0, 360.0);
                float scale = (float)appearance.Range(0.88, 1.14);
                spawned.Add(CreateDeposit(cluster.Type, definition, position, yRotation, scale, container, nextDepositIndex++, yield));
            }
        }

        return spawned;
    }

    internal static Deposit CreateDeposit(
        RawResourceType type,
        GoodDefinition definition,
        Vector3 position,
        float yRotationDegrees,
        float scaleMultiplier,
        Node3D container,
        int index,
        int? yield = null)
    {
        var deposit = Deposit.Instantiate(type, definition, yield ?? definition.DepositYield);
        deposit.Name = $"Deposit_{type}_{index}";
        deposit.Position = position;
        deposit.SetAppearance(yRotationDegrees, scaleMultiplier);
        container.AddChild(deposit);
        return deposit;
    }
}

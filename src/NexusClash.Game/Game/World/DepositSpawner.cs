using System.Collections.Generic;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Goods;
using NexusClash.World.Environments;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.World;

/// <summary>
/// Makes the views of a match's Deposits, which the simulation placed from the
/// <see cref="GeneratedMap"/>'s Clusters. How each Deposit is turned and sized is drawn from the Map
/// seed and its entity id, so that the Host, every LAN Guest and every Replay draw it alike.
/// </summary>
public static class DepositSpawner
{
    private const int AppearanceSeedSalt = 0x5EED;

    /// <summary>One view per Deposit of <paramref name="match"/>, bound to it by entity id.</summary>
    public static List<Deposit> SpawnViews(SimulationMatch match, GeneratedMap map, MatchConfig config)
    {
        List<Deposit> spawned = new();
        foreach (DepositState state in match.Deposits)
        {
            spawned.Add(SpawnView(match, state, config, map));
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
    public static Deposit SpawnView(SimulationMatch match, DepositState state, MatchConfig config, GeneratedMap? map)
    {
        Deposit deposit = Create(config, map, state.Id, state.Good, state.Fill?.Id, state.Position, state.MaxYield);
        deposit.Bind(match, state.Id);
        return deposit;
    }

    /// <summary>A view of the Host's Deposit <paramref name="shown"/> on a LAN Guest.</summary>
    internal static Deposit SpawnRemoteView(DepositView shown, MatchConfig config, GeneratedMap? map)
    {
        Deposit deposit = Create(config, map, shown.Id, shown.Good, shown.Fill, shown.Position, shown.MaxYield);
        deposit.BecomeRemoteView(shown);
        return deposit;
    }

    private static Deposit Create(MatchConfig config, GeneratedMap? map, EntityId id, DefinitionId good, DefinitionId? fill, System.Numerics.Vector3 position, int maxYield)
    {
        (GoodDefinition definition, DepositLook look) = config.DepositLookOf(good, fill);
        FillDefinition? part = fill is { } piece ? config.FindFill(piece) : null;
        FillDefinition? cover = part is { CoversMap: true } ? part : null;
        var deposit = Deposit.Create(good, definition, look, maxYield, isPartOfFill: cover != null, isPartOfMass: cover?.MassLook != null);
        (float yaw, float scale) = AppearanceOf(map, id);
        deposit.SetAppearance(part is { StandsAsMade: true } ? 0f : yaw, scale);
        deposit.GlobalPosition = position.ToGodot();
        return deposit;
    }
}

using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// What a building gets from its neighbours (<see cref="NeighboursRecord"/>): <paramref name="Share"/> of 1 more work speed when
/// it <paramref name="SpeedsWork"/>, and that much less damage taken when it doesn't, down to <see cref="NeighboursRecord.LeastDamageTaken"/>.
/// </summary>
/// <param name="Count">How many neighbours it has, also those past the most that count.</param>
/// <param name="Fitting">How many of them fit it.</param>
/// <param name="Extra">How many more that fit it counts as touching for a while (<see cref="ExtraNeighbours"/>); the other two leave them out.</param>
public readonly record struct NeighbourBonus(bool SpeedsWork, float Share, int Count, int Fitting, int Extra = 0)
{
    /// <summary>The bonus of a <paramref name="building"/> that touches <paramref name="count"/> finished buildings of its Side, <paramref name="fitting"/> of which fit it, and counts as touching <paramref name="extra"/> more that fit.</summary>
    public static NeighbourBonus Of(NeighboursRecord rule, BuildingRecord building, int count, int fitting, int extra = 0)
    {
        System.ArgumentNullException.ThrowIfNull(rule);
        bool speedsWork = HasWorkToSpeedUp(building);
        float share = rule.BonusOf(count, fitting, extra);
        return new NeighbourBonus(speedsWork, speedsWork ? share : SimMath.Min(share, 1f - rule.LeastDamageTaken), count, fitting, extra);
    }

    /// <summary>What its work speed is multiplied by.</summary>
    public float WorkFactor => SpeedsWork ? 1f + Share : 1f;

    /// <summary>What the damage it takes is multiplied by.</summary>
    public float DamageTakenFactor => SpeedsWork ? 1f : 1f - Share;

    /// <summary>True for a building that makes Goods or Units, Retrains Units or shoots. Bringing Units is no work: arrivals never get faster.</summary>
    internal static bool HasWorkToSpeedUp(BuildingRecord building) =>
        building.IsAutomaticFactory || building.IsProductionBuilding || building.Retrains.Count > 0 || building.WeaponDamage > 0;
}

using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>What the Combhold are weak to, by the shipped numbers: damage to an area, on a base packed for its Neighbours.</summary>
public sealed class CombholdWeaknessTests
{
    [Fact]
    public void AStarfallHurtsAPackedBaseFarMoreThanOneWithGapsThoughEachBuildingIsBetterProtected()
    {
        (int packed, int worstPacked) = DamageOfAStarfall(metresApart: 3f, at: new Vector3(3f, 0f, 3f));
        (int open, int worstOpen) = DamageOfAStarfall(metresApart: 9f, at: new Vector3(1.5f, 0f, 1.5f));

        Assert.True(worstPacked < worstOpen, $"{worstPacked} to one packed building, {worstOpen} to one that stands alone.");
        Assert.True(packed > open * 2, $"{packed} to the packed base, {open} to the one with gaps.");
    }

    /// <summary>What Archmage Ysolde Tarn's Starfall does to four Hex Hives in a square, together and to the one it hurts most.</summary>
    private static (int Together, int Most) DamageOfAStarfall(float metresApart, Vector3 at)
    {
        Match match = TestHeroes.Match(ShippedElarans.Id, ShippedCombhold.Id);
        EntityId hero = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Ysolde, new Vector3(1.5f, 0f, -7f));
        EntityId[] hives = [.. Enumerable.Range(0, 4).Select(i =>
            match.AddBuilding(SideId.Orange, ShippedCombhold.HexHive, new Vector3(1.5f + (i % 2 * metresApart), 0f, 1.5f + (i / 2 * metresApart))))];
        TestHeroes.MustCast(match, hero, AbilitySlot.SecondCombat, at);
        TestHeroes.RunSeconds(match, 4.5f);

        int[] lost = [.. hives.Select(hive => match.GetBuilding(hive)).Select(hive => hive.MaxHp - hive.Hp)];
        return (lost.Sum(), lost.Max());
    }
}

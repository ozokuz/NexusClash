using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Glades.Perils;

/// <summary>The Mushroom Choir: a song that puts to sleep whoever hears it.</summary>
public sealed class MushroomChoirTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    /// <summary>Those outside a Camp sleep. Once it is taught a new song, only strangers do.</summary>
    [Fact]
    public void EverybodySleepsUntilOneSideTeachesItAnotherSong()
    {
        Match match = TestPerils.Opened("mushroom_choir");
        UnitState own = Beside(match, Cyan, -1f);
        UnitState other = Beside(match, Orange, 1f);
        Assert.True(TestMatches.RunUntil(match, () => own.Conditions.IsStunned && other.Conditions.IsStunned, 61f));

        TestPerils.Begin(match, "teach", 1, new("instruments"), 3);
        TestPerils.WaitForAnswer(match, "teach", 180f);
        Assert.True(TestMatches.RunUntil(match, () => !own.Conditions.IsStunned && !other.Conditions.IsStunned, 25f));
        Assert.True(TestMatches.RunUntil(match, () => other.Conditions.IsStunned, 65f));
        Assert.False(own.Conditions.IsStunned);
    }

    private static UnitState Beside(Match match, SideId side, float z) => match.GetUnit(match.SpawnUnit(side, TestColonies.WorkerOf(match), TestGlades.Middle + new Vector3(4f, 0f, z)));
}

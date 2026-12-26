using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Colonies of <see cref="TestColonies"/> with somebody hurt in them.</summary>
internal static class TestInfirmaries
{
    public static readonly DefinitionId Infirmary = new("infirmary");
    public static readonly DefinitionId ServiceBay = new("service_bay");
    public static readonly DefinitionId Medicine = new("medicine");

    /// <summary>Leaves <paramref name="unit"/> 10 HP and hurt, as a hit in a fight does.</summary>
    public static void Wound(Match match, EntityId unit)
    {
        UnitState hit = match.GetUnit(unit);
        hit.TakeDamage(hit.Hp - 10);
        match.Hurt(hit, HurtCause.Fight);
        Assert.NotNull(match.GetUnit(unit).Hurt);
    }

    /// <summary>An Infirmary near the HQ with a nurse in it.</summary>
    public static EntityId AddInfirmary(Match match, Vector3 at)
    {
        EntityId infirmary = match.AddBuilding(SideId.Cyan, Infirmary, at);
        EntityId nurse = TestColonies.WorkerBeside(match, infirmary, new Vector3(3f, 0f, 0f));
        Assert.True(TestOrders.For(match, MatchOrderKind.Crew, [nurse], infirmary).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.AreInside(match, infirmary, [nurse]), 15f));
        return infirmary;
    }

    public static UnitState Anywhere(Match match, EntityId unit) => match.Units.Concat(match.UnitsInside).Single(each => each.Id == unit);

    public static bool LiesIn(Match match, EntityId building, EntityId unit) => Anywhere(match, unit) is { Hurt: not null } patient && patient.Inside == building;

    /// <summary>How long it takes <paramref name="unit"/> to be well, in seconds.</summary>
    public static float SecondsToGetWell(Match match, EntityId unit, float maxSeconds = 200f)
    {
        long from = match.Tick;
        Assert.True(TestMatches.RunUntil(match, () => Anywhere(match, unit).Hurt == null, maxSeconds), "It never got well.");
        return TickRate.SecondsOf((int)(match.Tick - from));
    }
}

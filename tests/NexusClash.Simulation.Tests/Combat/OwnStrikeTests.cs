using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Combat;

/// <summary>A weapon that kills its user: the Unit dies as its strike lands, whatever that did.</summary>
public sealed class OwnStrikeTests
{
    [Fact]
    public void ItDiesWhenItsStrikeLandsOnAUnit()
    {
        Match match = TestKeepers.OnFlatGround();
        EntityId stinger = Stinger(match, Vector3.Zero);
        EntityId target = match.SpawnUnit(SideId.Orange, TestDamage.Wrecker, new Vector3(5f, 0f, 0f));
        match.SetAmmo(target, 0);
        int full = match.GetUnit(target).Hp;

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [stinger], target).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetUnit(target).Hp < full, 5f));

        Assert.Equal(full - TestKeepers.StingDamage, match.GetUnit(target).Hp);
        Assert.False(match.TryGetUnit(stinger, out _));
    }

    [Theory]
    [InlineData(false, TestKeepers.StingDamage)]
    [InlineData(true, 0)]
    public void ItDiesOnABuildingAlsoWhenThatStandsBraced(bool braced, int damage)
    {
        Match match = TestKeepers.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Orange, TestMatches.Station, new Vector3(5f, 0f, 0f));
        match.GetBuilding(station).Conditions.Brace(braced ? 60f : 0f);
        EntityId stinger = Stinger(match, Vector3.Zero);
        int full = match.GetBuilding(station).Hp;

        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [stinger], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(stinger, out _), 5f));

        Assert.Equal(full - damage, match.GetBuilding(station).Hp);
    }

    [Fact]
    public void ItLivesWhenItsTargetDiesFirst()
    {
        Match match = TestKeepers.OnFlatGround();
        EntityId target = match.SpawnUnit(SideId.Orange, TestMatches.Worker, Vector3.Zero);
        EntityId[] stingers = [.. new[] { -1f, 1f, 0f }.Select(z => Stinger(match, new Vector3(-1f, 0f, z * 0.8f)))];

        // 80 HP: two strikes of 50 kill it, in the same tick as the third would land.
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, stingers, target).Succeeded);
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);

        Assert.False(match.TryGetUnit(target, out _));
        Assert.Equal(stingers[2], Assert.Single(match.Units).Id);
    }

    [Fact]
    public void ItCountsAsLostButAsNobodysKill()
    {
        Match nobodyFalls = Swore(OathTask.LoseNobody);
        Strike(nobodyFalls, SideId.Cyan, SideId.Orange);
        Assert.Null(TestSwearers.OathsOf(nobodyFalls).Sworn);

        Match firstBlood = Swore(OathTask.DefeatCombatUnits);
        Strike(firstBlood, SideId.Orange, SideId.Cyan);
        Assert.NotNull(TestSwearers.OathsOf(firstBlood).Sworn);
        Assert.Equal(0, TestSwearers.OathsOf(firstBlood).Count);
    }

    private static Match Swore(OathTask task)
    {
        MatchDefinitions definitions = TestSwearers.AddTo(TestMatches.Definitions(), TestSwearers.OathOf(task));
        definitions = definitions.With(units:
        [
            .. definitions.Units.Select(unit => unit.Id == TestSwearers.Brawler ? unit with { Weapon = unit.Weapon! with { KillsUser = true } } : unit),
        ]);
        MatchStartSettings settings = new(MatchFormat.OneVsOne, 7) { FogOfWar = false, MapSize = new Vector2(40f, 40f), Factions = [TestSwearers.Swearers, TestFactions.Clankers] };
        Match match = new(settings, definitions, TestMaps.FlatPathfinder(40, 40));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-16f, 0f, 0f));
        match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(16f, 0f, 0f));
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, TestSwearers.OathOf(task).Id);
        return match;
    }

    /// <summary>A Brawler of <paramref name="side"/> strikes a building of <paramref name="other"/> and dies of it.</summary>
    private static void Strike(Match match, SideId side, SideId other)
    {
        EntityId station = match.AddBuilding(other, TestMatches.Station, new Vector3(5f, 0f, 0f));
        EntityId brawler = match.SpawnUnit(side, TestSwearers.Brawler, Vector3.Zero);
        Assert.True(TestOrders.For(match, MatchOrderKind.Attack, [brawler], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetUnit(brawler, out _), 5f));
        TestMatches.RunTicks(match, 1);
    }

    private static EntityId Stinger(Match match, Vector3 at) => match.SpawnUnit(SideId.Cyan, TestKeepers.Stinger, at);
}

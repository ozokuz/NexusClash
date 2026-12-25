using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Oaths;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Oaths;

/// <summary>Each Oath kept, broken and at the last tick of its time; one tick each way is the difference.</summary>
public sealed class OathTests
{
    private const SideId Cyan = SideId.Cyan;
    private const SideId Orange = SideId.Orange;

    public static TheoryData<OathTask> Tasks => [.. System.Enum.GetValues<OathTask>()];

    /// <summary>A match in which Cyan swore a <paramref name="task"/> to be done in so many <paramref name="ticks"/> and set about it at once.</summary>
    private static Match UnderWay(OathTask task, int ticks)
    {
        OathRecord oath = TestSwearers.OathOf(task) with { Seconds = ticks * TickRate.TickSeconds };
        oath = task == OathTask.HoldGround ? oath with { HoldSeconds = 1.5f } : oath;
        Match match = TestSwearers.OnFlatGround(oaths: oath);
        EntityId ring = match.AddBuilding(Cyan, TestSwearers.Ring, new Vector3(-8f, 0f, 0f));
        List<EntityId> workers = TestSwearers.Spawn(match, Cyan, TestMatches.Worker, new Vector3(-12f, 0f, 4f), 4);
        List<EntityId> brawlers = TestSwearers.Spawn(match, Cyan, TestSwearers.Brawler, new Vector3(-1f, 0f, -2f), 4);
        EntityId station = match.AddBuilding(Orange, TestMatches.Station, new Vector3(4f, 0f, -6f));
        List<EntityId> pipers = TestSwearers.Spawn(match, Orange, TestSwearers.Piper, new Vector3(0f, 0f, 10f), 3);
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, oath.Id);
        switch (task)
        {
            case OathTask.DestroyBuildings:
            case OathTask.LoseNobody:
                match.Submit(Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, Cyan, brawlers, station));
                break;
            case OathTask.DefeatCombatUnits:
                match.Submit(Cyan, MatchOrder.GroupMove(MatchOrderKind.AttackMove, Cyan, brawlers, match.GetUnit(pipers[1]).Position, -1f, 0.5f));
                break;
            case OathTask.HoldGround:
                match.Submit(Cyan, MatchOrder.GroupMove(MatchOrderKind.Move, Cyan, brawlers, new Vector3(4f, 0f, 4f), -1f, 0.5f));
                break;
            case OathTask.RetrainFighters:
                match.Submit(Cyan, MatchOrder.Retrain(Cyan, workers, ring, TestSwearers.Brawler));
                break;
            case OathTask.FinishBuildings:
                Site(match, new Vector3(-12f, 0f, 10f), workers[..2]);
                Site(match, new Vector3(-6f, 0f, 10f), workers[2..]);
                break;
        }

        return match;
    }

    private static void Site(Match match, Vector3 at, IEnumerable<EntityId> builders)
    {
        OrderOutcome placed = TestMatches.Place(match, Cyan, TestSwearers.Ring, at);
        Assert.True(placed.Succeeded, placed.Rejection.ToString());
        OrderOutcome sent = TestOrders.For(match, MatchOrderKind.Build, [.. builders], placed.Created);
        Assert.True(sent.Accepted == 2, sent.Rejection.ToString());
    }

    /// <summary>Runs until the sworn Oath ends and returns whether it was kept, and in which tick of its time.</summary>
    private static (bool Kept, int Tick) Finish(Match match, int ticks)
    {
        SideOaths oaths = TestSwearers.OathsOf(match);
        int used = ticks - oaths.TicksLeft;
        while (oaths.Sworn != null)
        {
            TestMatches.RunTicks(match, 1);
            used++;
        }

        return (oaths.LastKept, used);
    }

    [Theory]
    [MemberData(nameof(Tasks))]
    public void AnOathKeptInTheLastTickOfItsTimeCountsAndOneTickLessBreaksIt(OathTask task)
    {
        const int ample = 40 * TickRate.TicksPerSecond;
        (bool kept, int needed) = Finish(UnderWay(task, ample), ample);
        Assert.True(kept);
        if (task == OathTask.LoseNobody)
        {
            // This one is only kept when its time is up.
            Assert.Equal(ample, needed);
            return;
        }

        Assert.InRange(needed, 2, ample - 1);
        Match inTime = UnderWay(task, needed);
        Assert.Equal((true, needed), Finish(inTime, needed));
        Assert.Equal(TestSwearers.OathOf(task).Reward, TestSwearers.HonourOf(inTime));
        Assert.Equal(0, TestSwearers.OathsOf(inTime).WeakTicks);

        Match late = UnderWay(task, needed - 1);
        Assert.Equal((false, needed - 1), Finish(late, needed - 1));
        Assert.Equal(0, TestSwearers.HonourOf(late));
        Assert.Equal(TestSwearers.BrokenSeconds * TickRate.TicksPerSecond, TestSwearers.OathsOf(late).WeakTicks);
    }

    [Theory]
    [MemberData(nameof(Tasks))]
    public void AnOathNobodyActsOnBreaksWhenItsTimeIsUp(OathTask task)
    {
        const int ticks = 2 * TickRate.TicksPerSecond;
        OathRecord oath = TestSwearers.OathOf(task) with { Seconds = 2f, HoldSeconds = 1f };
        Match match = TestSwearers.OnFlatGround(oaths: oath);
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, oath.Id);

        Assert.Equal((false, ticks), Finish(match, ticks));
        Assert.Equal(0, TestSwearers.HonourOf(match));
    }

    /// <summary>Cyan swore to lose nobody in 2 s and has a Worker beside an enemy one.</summary>
    private static Match SworeToLoseNobody(out EntityId worker, out EntityId enemy)
    {
        OathRecord oath = TestSwearers.OathOf(OathTask.LoseNobody) with { Seconds = 2f };
        Match match = TestSwearers.OnFlatGround(oaths: oath);
        worker = match.SpawnUnit(Cyan, TestMatches.Worker, Vector3.Zero);
        enemy = match.SpawnUnit(Orange, TestMatches.Worker, new Vector3(1f, 0f, 0f));
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, oath.Id);
        return match;
    }

    [Fact]
    public void LosingAUnitBreaksNobodyFallsAtOnce()
    {
        Match match = SworeToLoseNobody(out EntityId worker, out _);

        TestDamage.Destroy(match, worker);

        Assert.Equal((null, false), (TestSwearers.OathsOf(match).Sworn, TestSwearers.OathsOf(match).LastKept));
        Assert.True(TestSwearers.OathsOf(match).WeakTicks > 0);
    }

    [Theory]
    [InlineData(59, true)]
    [InlineData(60, false)]
    public void HurtingAnEnemyInTheLastTickStillKeepsNobodyFalls(int ticksBefore, bool keeps)
    {
        Match match = SworeToLoseNobody(out _, out EntityId enemy);
        TestMatches.RunTicks(match, ticksBefore - 1);

        TestDamage.QueueDestroy(match, enemy, by: Cyan);
        TestMatches.RunTicks(match, 1);

        Assert.Equal((null, keeps), (TestSwearers.OathsOf(match).Sworn, TestSwearers.OathsOf(match).LastKept));
    }

    [Theory]
    [InlineData(58, false)]
    [InlineData(59, true)]
    public void LosingAUnitInTheLastTickStillBreaksNobodyFalls(int ticksBefore, bool isLast)
    {
        Match match = SworeToLoseNobody(out EntityId worker, out EntityId enemy);
        TestDamage.QueueDestroy(match, enemy, by: Cyan);
        TestMatches.RunTicks(match, ticksBefore - 1);
        Assert.Equal(isLast ? 1 : 2, TestSwearers.OathsOf(match).TicksLeft);

        TestDamage.QueueDestroy(match, worker);
        TestMatches.RunTicks(match, 1);

        Assert.Equal((null, false), (TestSwearers.OathsOf(match).Sworn, TestSwearers.OathsOf(match).LastKept));
    }

    [Fact]
    public void ABreakInHoldingTheGroundStartsItOverButDoesNotBreakTheOath()
    {
        OathRecord oath = TestSwearers.OathOf(OathTask.HoldGround) with { Count = 2, Seconds = 20f, HoldSeconds = 2f };
        Match match = TestSwearers.OnFlatGround(oaths: oath);
        List<EntityId> brawlers = TestSwearers.Spawn(match, Cyan, TestSwearers.Brawler, new Vector3(3f, 0f, 0f), 2);
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, oath.Id);
        TestMatches.RunTicks(match, 30);
        Assert.Equal(31, TestSwearers.OathsOf(match).HeldTicks);

        TestOrders.WalkTo(match, brawlers[0], new Vector3(-3f, 0f, 0f));
        Assert.Equal((0, 1), (TestSwearers.OathsOf(match).HeldTicks, TestSwearers.OathsOf(match).Count));
        Assert.Equal(oath.Id, TestSwearers.OathsOf(match).Sworn);

        // Any others will do: they needn't be the same Units.
        TestSwearers.Spawn(match, Cyan, TestSwearers.Piper, new Vector3(3f, 0f, 4f));
        TestMatches.RunTicks(match, 60);
        Assert.True(TestSwearers.OathsOf(match).LastKept);
    }

    [Fact]
    public void WorkersCountNeitherAsFightersNorAsDefeatedOnes()
    {
        Match ground = TestSwearers.OnFlatGround(oaths: TestSwearers.OathOf(OathTask.HoldGround));
        TestSwearers.Spawn(ground, Cyan, TestMatches.Worker, new Vector3(3f, 0f, 0f), 4);
        TestSwearers.RaiseStone(ground);
        TestSwearers.Swear(ground, new("test_ground"));
        Assert.Equal(0, TestSwearers.OathsOf(ground).Count);

        Match blood = TestSwearers.OnFlatGround(oaths: TestSwearers.OathOf(OathTask.DefeatCombatUnits));
        EntityId worker = blood.SpawnUnit(Orange, TestMatches.Worker, Vector3.Zero);
        EntityId robot = blood.SpawnUnit(Orange, TestMatches.CombatRobot, new Vector3(4f, 0f, 0f));
        TestSwearers.RaiseStone(blood);
        TestSwearers.Swear(blood, new("test_blood"));
        TestDamage.Destroy(blood, worker, by: Cyan);
        Assert.Equal(0, TestSwearers.OathsOf(blood).Count);
        TestDamage.Destroy(blood, robot, by: Cyan);
        Assert.Equal(1, TestSwearers.OathsOf(blood).Count);
    }

    [Fact]
    public void AnAllysDeedsAndOnesOwnLossesDontCount()
    {
        // In 2v2 Cyan and Orange are one Team; Lime and Magenta the other.
        Match match = TestSwearers.OnFlatGround(MatchFormat.TwoVsTwo, oaths: TestSwearers.OathOf(OathTask.DestroyBuildings));
        EntityId first = match.AddBuilding(SideId.Lime, TestMatches.Station, new Vector3(6f, 0f, 8f));
        EntityId own = match.AddBuilding(Cyan, TestMatches.Station, new Vector3(-6f, 0f, -8f));
        EntityId second = match.AddBuilding(SideId.Lime, TestMatches.Station, new Vector3(6f, 0f, -8f));
        TestSwearers.RaiseStone(match);
        TestSwearers.Swear(match, new("test_tear"));

        TestDamage.Destroy(match, first, by: Orange);
        TestDamage.Destroy(match, own);
        Assert.NotNull(TestSwearers.OathsOf(match).Sworn);

        TestDamage.Destroy(match, second, by: Cyan);
        Assert.True(TestSwearers.OathsOf(match).LastKept);
    }

    [Fact]
    public void ABrokenOathWeakensEveryUnitOfTheSideForAWhile()
    {
        Match match = SworeToLoseNobody(out EntityId worker, out _);
        EntityId brawler = match.SpawnUnit(Cyan, TestSwearers.Brawler, new Vector3(-6f, 0f, -10f));
        TestDamage.Destroy(match, worker);
        EntityId recruit = match.SpawnUnit(Cyan, TestSwearers.Brawler, new Vector3(-6f, 0f, 10f));
        EntityId station = match.AddBuilding(Orange, TestMatches.Station, new Vector3(-6f, 0f, -12.5f));
        EntityId other = match.AddBuilding(Orange, TestMatches.Station, new Vector3(-6f, 0f, 12.5f));

        Assert.Equal((16, 16), (FirstHitOn(match, brawler, station), FirstHitOn(match, recruit, other)));
        TestMatches.RunTicks(match, (int)TestSwearers.OathsOf(match).WeakTicks);
        Assert.Equal((20, 20), (FirstHitOn(match, brawler, station), FirstHitOn(match, recruit, other)));
    }

    /// <summary>The damage of the next hit of <paramref name="unit"/> on <paramref name="building"/>.</summary>
    private static int FirstHitOn(Match match, EntityId unit, EntityId building)
    {
        match.Submit(Cyan, MatchOrder.ForUnits(MatchOrderKind.Attack, Cyan, [unit], building));
        for (int i = 0; i < 40; i++)
        {
            if (ScenarioKeyframes.Step(match).Events.OfType<EntityDamaged>().FirstOrDefault(hit => hit.Target == building) is EntityDamaged hit)
            {
                return hit.Amount;
            }
        }

        Assert.Fail("Nothing was hit.");
        return 0;
    }
}

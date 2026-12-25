using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Matches;

/// <summary>Deposits that grow back or give without end, in a Match mode that lets them: Wood lives, Crystal is Steady here and Ore is rock.</summary>
public sealed class DepositGrowthTests
{
    private const int Yield = 100;

    private static readonly Vector3 _spot = new(4f, 0f, 4f);

    // From a quarter to full in 15 s, up to a quarter in 10 s; an emptied one is back after 5 s with a tenth.
    private static readonly DepositGrowthRecord _growth = new()
    {
        HealthyShare = 0.25f,
        RefillSeconds = 15f,
        SlowRefillSeconds = 10f,
        ReturnSeconds = 5f,
        ReturnShare = 0.1f,
        SteadySeconds = 50f,
    };

    [Fact]
    public void ALivingDepositGrowsFromWhatIsLeftAndSlowlyWhenLittleIs()
    {
        Match match = NewMatch();
        EntityId healthy = match.AddDeposit(ShippedGoods.Wood, _spot, Yield);
        EntityId cutDown = match.AddDeposit(ShippedGoods.Wood, -_spot, Yield);
        EntityId rock = match.AddDeposit(ShippedGoods.Ore, _spot with { X = -4f }, Yield);
        match.ExtractFromDeposit(healthy, 60);
        match.ExtractFromDeposit(cutDown, 95);
        match.ExtractFromDeposit(rock, 60);

        Run(match, 4f);

        // 75 in 15 s is 5 a second; 25 in 10 s is 2.5.
        Assert.InRange(match.GetDeposit(healthy).RemainingYield, 59, 60);
        Assert.InRange(match.GetDeposit(cutDown).RemainingYield, 14, 15);
        Assert.Equal(40, match.GetDeposit(rock).RemainingYield);

        Run(match, 20f);
        Assert.Equal(Yield, match.GetDeposit(healthy).RemainingYield);
    }

    [Fact]
    public void AnEmptiedLivingDepositStaysGoneForLongAndComesBackSmallInTheWayOfPathsAndBuildings()
    {
        Match match = NewMatch();
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _spot, Yield);
        Vector3 west = _spot with { X = _spot.X - 5f };
        Vector3 east = _spot with { X = _spot.X + 5f };
        match.ExtractFromDeposit(deposit, Yield);
        Run(match, 4.5f);

        Assert.True(match.GetDeposit(deposit).IsDepleted);
        Assert.True(match.Pathfinder.IsStraightWalkable(west, east));
        Assert.Equal(PlacementRejection.None, match.CheckPlacement(SideId.Cyan, TestMatches.Station, _spot).Rejection);

        Run(match, 0.7f);

        Assert.InRange(match.GetDeposit(deposit).RemainingYield, 10, 11);
        Assert.False(match.Pathfinder.IsStraightWalkable(west, east));
        Assert.NotEmpty(match.FindPath(west, east));
        Assert.Equal(PlacementRejection.BlockedByDeposit, match.CheckPlacement(SideId.Cyan, TestMatches.Station, _spot).Rejection);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(2.5f)]
    public void ABuildingOnOrRightBesideItsPlaceKeepsADepositAwayUntilItIsGone(float beside)
    {
        Match match = NewMatch();
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _spot, Yield);
        match.ExtractFromDeposit(deposit, Yield);
        Run(match, 1f);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.OreStation, _spot + new Vector3(beside, 0f, 0f));

        Run(match, 10f);
        Assert.True(match.GetDeposit(deposit).IsDepleted);
        Assert.DoesNotContain(deposit, match.Pathfinder.Footprints.Keys);

        TestDamage.Destroy(match, station);
        Run(match, 0.2f);
        Assert.False(match.GetDeposit(deposit).IsDepleted);
        Assert.DoesNotContain(station, match.Pathfinder.Footprints.Keys);
        Assert.Contains(deposit, match.Pathfinder.Footprints.Keys);
    }

    [Fact]
    public void ADepositWaitsForAUnitInItsPlaceToWalkAway()
    {
        Match match = NewMatch();
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _spot, Yield);
        match.ExtractFromDeposit(deposit, Yield);
        Run(match, 1f);
        EntityId robot = match.SpawnUnit(SideId.Orange, TestMatches.CombatRobot, _spot);

        Run(match, 8f);
        Assert.True(match.GetDeposit(deposit).IsDepleted);

        Assert.True(TestOrders.Move(match, SideId.Orange, [robot], -_spot).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => !match.GetDeposit(deposit).IsDepleted, 5f));
        Assert.True(TestMatches.RunUntil(match, () => Vector3.Distance(match.GetUnit(robot).Position, -_spot) < 1f, 10f));
    }

    [Fact]
    public void ASteadyDepositNeverRunsOutButGivesNoFasterToMoreWorkers()
    {
        Match match = NewMatch();
        EntityId deposit = match.AddDeposit(ShippedGoods.Crystal, _spot, Yield);
        int taken = 0;
        for (int i = 0; i < 10 * TickRate.TicksPerSecond; i++)
        {
            taken += match.ExtractFromDeposit(deposit, 5);
            match.Step();
        }

        // 100 in 50 s, whoever asks for more.
        Assert.InRange(taken, 19, 20);
        Assert.Equal(Yield, match.GetDeposit(deposit).RemainingYield);

        // After a quiet while there is no stock to find.
        Run(match, 10f);
        Assert.Equal(1, match.ExtractFromDeposit(deposit, 5));
    }

    [Fact]
    public void WorkersAtASteadyDepositWaitForItAndBringItHome()
    {
        Match match = NewMatch(good: ShippedGoods.Wood);
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, _spot + new Vector3(-6f, 0f, 0f));
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _spot, Yield);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        EntityId[] workers = [.. Enumerable.Range(0, 3).Select(i => match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _spot + new Vector3(-3f, 0f, i)))];
        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, workers, station).Succeeded);

        Run(match, 40f);

        int got = TestMatches.GoodsOf(match, SideId.Cyan)[ShippedGoods.Wood] + workers.Sum(worker => match.GetUnit(worker).Gathering!.CargoAmount);
        Assert.InRange(got, 65, 80);
        Assert.Equal(Yield, match.GetDeposit(deposit).RemainingYield);
    }

    [Fact]
    public void AKeyframeTakenDuringRegrowthCarriesItOn()
    {
        Match match = NewMatch();
        EntityId gone = match.AddDeposit(ShippedGoods.Wood, _spot, Yield);
        EntityId growing = match.AddDeposit(ShippedGoods.Wood, -_spot, Yield);
        match.AddDeposit(ShippedGoods.Crystal, _spot with { X = -4f }, Yield);
        match.ExtractFromDeposit(gone, Yield);
        match.ExtractFromDeposit(growing, 90);
        Run(match, 2.3f);

        Match twin = new(match.Settings, match.Definitions, TestMaps.FlatPathfinder(32, 32));
        twin.RestoreKeyframe(match.CaptureKeyframe());
        Run(match, 4f);
        Run(twin, 4f);

        Assert.False(twin.GetDeposit(gone).IsDepleted);
        Assert.Equal(match.ComputeStateHash(), twin.ComputeStateHash());
        Assert.Equal(match.Pathfinder.FindPath(Vector3.Zero, 2f * _spot).Corners, twin.Pathfinder.FindPath(Vector3.Zero, 2f * _spot).Corners);
    }

    [Fact]
    public void ATeamRemembersADepositAsItLastSawItUntilItLooksAgain()
    {
        Match match = NewMatch(fogOfWar: true);
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _spot, Yield);
        EntityId scout = match.SpawnUnit(SideId.Cyan, TestMatches.Runner, _spot + new Vector3(-3f, 0f, 0f));
        Run(match, 0.2f);
        match.ExtractFromDeposit(deposit, Yield);
        Run(match, 0.2f);
        Assert.True(Seen(match, deposit) is { IsVisible: true, WillReturn: true });

        TestOrders.Move(match, SideId.Cyan, [scout], new Vector3(-14f, 0f, -14f));
        Run(match, 7f);
        Assert.False(match.GetDeposit(deposit).IsDepleted);
        Assert.True(Seen(match, deposit) is { IsVisible: false, WillReturn: true });

        TestOrders.Move(match, SideId.Cyan, [scout], _spot + new Vector3(-3f, 0f, 0f));
        Run(match, 4f);
        Assert.True(Seen(match, deposit) is { IsVisible: true, IsGrowing: true });
    }

    [Fact]
    public void ALifelessDepositRunsOutEvenIfItsGoodLives()
    {
        MatchDefinitions from = Definitions(ShippedGoods.Crystal);
        EnvironmentRecord stone = TestMatches.Forest with
        {
            RawResources = [new() { Good = ShippedGoods.Wood, Deposits = new(1, 1), ClusterRadius = 1f, IsLifeless = true }],
        };
        Match match = TestMatches.OnFlatGround(definitions: from.With(environments: [stone]));
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, _spot, Yield);
        match.ExtractFromDeposit(deposit, 50);

        Run(match, 5f);

        Assert.Equal(50, match.GetDeposit(deposit).RemainingYield);
    }

    /// <summary>What Cyan's Guest is sent of <paramref name="deposit"/>.</summary>
    private static DepositView Seen(Match match, EntityId deposit)
    {
        PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(SideId.Cyan)));
        Assert.True(MatchViewCodec.Read(new PacketReader(writer.ToArray())).TryGetDeposit(deposit, out DepositView view));
        return view;
    }

    private static void Run(Match match, float seconds) => TestMatches.RunTicks(match, TestRecipes.Ticks(seconds));

    private static Match NewMatch(DefinitionId? good = null, bool fogOfWar = false) =>
        TestMatches.OnFlatGround(fogOfWar: fogOfWar, definitions: Definitions(good ?? ShippedGoods.Crystal));

    private static MatchDefinitions Definitions(DefinitionId steady)
    {
        MatchDefinitions from = TestMatches.Definitions();
        return from.With(
            goods: [.. from.Goods.Select(good => good with
            {
                DepositKind = good.Id == steady ? DepositKind.Steady : good.Id == ShippedGoods.Wood ? DepositKind.Renewable : DepositKind.Finite,
            })],
            modes: [TestMatches.ShortCombat with { DepositGrowth = _growth }]);
    }
}

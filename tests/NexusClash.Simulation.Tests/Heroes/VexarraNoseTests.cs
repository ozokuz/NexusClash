using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Heroes;

/// <summary>What Vexarra smells with Dragon's Nose, and what each viewer sees of her abilities, on the Host and over LAN.</summary>
public sealed class VexarraNoseTests
{
    private static readonly DeliveryScent _nose = ShippedDefinitions.Effect<DeliveryScent>(ShippedHeroes.Vexarra);
    private static readonly Viewer _cyan = Viewer.Of(SideId.Cyan);
    private static readonly Viewer _orange = Viewer.Of(SideId.Orange);
    private static readonly Vector3 _woodAt = new(20f, 0f, 6f);
    private static readonly Vector3 _oreAt = new(6f, 0f, 24f);

    private static MatchView SeenBy(Match match, Viewer viewer)
    {
        MatchView view = Observer.Observe(match, viewer);
        MatchView sent = MatchSnapshot.Decode(MatchSnapshot.Encode(view, [])).View;
        Assert.Equal(view with { Fog = null }, sent);
        return sent;
    }

    private static ScentView[] SmelledBy(Match match, Viewer viewer, EntityId vexarra) =>
        SeenBy(match, viewer).TryGetUnit(vexarra, out UnitView unit) ? [.. unit.Detail?.Hero?.Scents ?? []] : [];

    /// <summary>Orange, in the fog, gathers Wood with one Worker and Ore with two.</summary>
    private static Match WithDeliveries(out EntityId wood, out EntityId ore, out EntityId[] miners)
    {
        Match match = TestHeroes.Match(ShippedCinderhoard.Id, ShippedCinderhoard.Id, fogOfWar: true);
        wood = match.AddBuilding(SideId.Orange, ShippedCinderhoard.WoodStation, _woodAt);
        ore = match.AddBuilding(SideId.Orange, ShippedCinderhoard.OreStation, _oreAt);
        match.AddDeposit(ShippedGoods.Wood, _woodAt + new Vector3(4f, 0f, 0f), 500);
        match.AddDeposit(ShippedGoods.Ore, _oreAt + new Vector3(4f, 0f, 0f), 500);
        EntityId logger = match.SpawnUnit(SideId.Orange, ShippedCinderhoard.Worker, _woodAt + new Vector3(1f, 0f, 2.5f));
        miners = [.. new[] { 0f, 1f }.Select(x => match.SpawnUnit(SideId.Orange, ShippedCinderhoard.Worker, _oreAt + new Vector3(x, 0f, 2.5f)))];
        Assert.True(TestOrders.Submit(match, MatchOrderKind.AssignWorker, SideId.Orange, [logger], wood).Succeeded);
        Assert.True(TestOrders.Submit(match, MatchOrderKind.AssignWorker, SideId.Orange, miners, ore).Succeeded);
        return match;
    }

    [Fact]
    public void SheSmellsWhereAHiddenEnemyWasBroughtTheMostAndOfWhat()
    {
        Match match = WithDeliveries(out _, out EntityId ore, out EntityId[] miners);
        EntityId vexarra = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Vexarra, new Vector3(-20f, 0f, 0f));
        TestHeroes.RunSeconds(match, 0.2f);
        Assert.Empty(SmelledBy(match, _cyan, vexarra));

        TestHeroes.RunSeconds(match, _nose.EverySeconds * 2f);
        ScentView scent = Assert.Single(SmelledBy(match, _cyan, vexarra));
        Assert.Equal((SideId.Orange, ShippedGoods.Ore, match.GetBuilding(ore).Position), (scent.Side, scent.Good, scent.Position));
        Assert.False(SeenBy(match, _cyan).TryGetBuilding(ore, out _));
        Assert.Equal(scent, Assert.Single(SmelledBy(match, Viewer.Spectator, vexarra)));
        Assert.Empty(SmelledBy(match, _orange, vexarra));

        // Once the miners stop, the Wood of the last minute outweighs the Ore of the minute before.
        TestOrders.Move(match, SideId.Orange, miners, new Vector3(0f, 0f, 28f));
        TestHeroes.RunSeconds(match, _nose.WindowSeconds + _nose.EverySeconds);
        Assert.Equal(ShippedGoods.Wood, Assert.Single(SmelledBy(match, _cyan, vexarra)).Good);
    }

    [Fact]
    public void ADestroyedBuildingLeavesNoSmellTheNextTime()
    {
        Match match = WithDeliveries(out EntityId wood, out EntityId ore, out _);
        EntityId vexarra = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Vexarra, new Vector3(-20f, 0f, 0f));
        TestHeroes.RunSeconds(match, (_nose.EverySeconds * 2f) + 0.5f);
        Assert.Equal(ShippedGoods.Ore, Assert.Single(SmelledBy(match, _cyan, vexarra)).Good);

        TestDamage.Destroy(match, ore);
        TestHeroes.RunSeconds(match, _nose.EverySeconds);
        Assert.Equal(match.GetBuilding(wood).Position, Assert.Single(SmelledBy(match, _cyan, vexarra)).Position);
    }

    [Fact]
    public void EveryoneWhoSeesPartOfTheBurningGroundSeesHowItLies()
    {
        Match match = TestHeroes.Match(ShippedCinderhoard.Id, fogOfWar: true);
        EntityId vexarra = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Vexarra, Vector3.Zero);
        TestHeroes.RunSeconds(match, 0.2f);
        TestHeroes.MustCast(match, vexarra, AbilitySlot.FirstCombat, new Vector3(5f, 0f, 0f));
        float length = ShippedDefinitions.Effect<BurningLine>(ShippedHeroes.Vexarra).Length;
        Assert.Empty(SeenBy(match, _orange).Areas);

        // It sees the far end, not the middle.
        float sight = ShippedDefinitions.Unit(TestHeroes.OrangeWorker).SightRange;
        match.SpawnUnit(SideId.Orange, TestHeroes.OrangeWorker, new Vector3(length + sight - 1f, 0f, 0f));
        TestHeroes.RunSeconds(match, 0.2f);
        foreach (Viewer viewer in new[] { _cyan, _orange, Viewer.Spectator })
        {
            AbilityAreaView fire = Assert.Single(SeenBy(match, viewer).Areas);
            Assert.Equal(length * 0.5f, fire.Position.X, 0.01f);
            Assert.Equal(0f, fire.Position.Z, 0.01f);
            Assert.Equal(length, fire.Length, 0.01f);
            Assert.Equal(System.MathF.PI * 0.5f, fire.Yaw, 0.01f);
        }
    }

    [Fact]
    public void AnAirliftHidesHerFromEveryoneAndTellsOnlyHerSideWhereSheIs()
    {
        Match match = TestHeroes.Match(ShippedCinderhoard.Id);
        EntityId vexarra = match.SpawnUnit(SideId.Cyan, ShippedHeroes.Vexarra, Vector3.Zero);
        EntityId deposit = match.AddDeposit(ShippedGoods.Ore, new Vector3(20f, 0f, -20f), 100);
        TestHeroes.MustCast(match, vexarra, AbilitySlot.Support, target: deposit);

        foreach (Viewer viewer in new[] { _cyan, _orange, Viewer.Spectator })
        {
            Assert.False(SeenBy(match, viewer).TryGetUnit(vexarra, out _));
        }

        float away = ShippedDefinitions.Effect<FetchFromDeposit>(ShippedHeroes.Vexarra).AwaySeconds;
        Assert.InRange(SeenBy(match, _cyan).SideOf(SideId.Cyan)!.Hero!.AwaySeconds, away - 0.2f, away);
        Assert.Null(SeenBy(match, _orange).SideOf(SideId.Cyan)!.Hero);
    }
}

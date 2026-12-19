using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Combat;

/// <summary>
/// Verifies explicit Worker melee attack rules, Fog of War visibility gating,
/// cargo preservation, and HQ destruction via Worker melee.
/// </summary>
[TestSuite]
public sealed class WorkerMeleeCombatTests
{
    private static Building CreateOperationalBuilding(
        Node parent,
        string name,
        SideId side,
        BuildingType type,
        Vector3 pos,
        MatchConfig config,
        MatchController match)
    {
        Building b = ArenaBuilder.CreateBuildingNode(name, pos, side, type, config, parent, startUnderConstruction: false);
        match.RegisterBuilding(b);
        return b;
    }

    private static Deposit CreateDeposit(
        Node parent,
        string name,
        RawResourceType resourceType,
        Vector3 pos,
        int yield,
        MatchController match)
    {
        Deposit d = new()
        {
            Name = name,
            Position = new Vector3(pos.X, 0f, pos.Z)
        };
        parent.AddChild(d);
        d.Configure(resourceType, yield, new Vector2(1.5f, 1.5f));
        match.RegisterDeposit(d);
        return d;
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task WorkerMeleeAttackRulesAndFogOfWarWork()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "WorkerMeleeTestScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = arena.MatchController;
            MatchConfig config = arena.Config;
            match.InitializeMatch();
            FogOfWarSystem fog = arena.FogOfWar;
            SideState playerSide = match.GetSide(SideId.Cyan);
            SideState orangeSide = match.GetSide(SideId.Orange);

            // Verify MatchConfig tuning defaults for Worker melee
            AssertThat(config.WorkerMeleeDamage).IsEqual(5);
            AssertThat(Mathf.IsEqualApprox(config.WorkerMeleeInterval, 1f)).IsTrue();
            AssertThat(Mathf.IsEqualApprox(config.WorkerMeleeRange, 1.25f)).IsTrue();

            Vector3 basePos = new(-20f, 0f, -20f);
            Robot playerWorker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, basePos);
            AssertThat(playerWorker.Worker).IsNotNull();

            // 1. Workers do NOT auto-acquire targets even when enemies are right next to them
            Robot orangeWorker = match.SpawnRobot(SideId.Orange, RobotType.Worker, basePos + new Vector3(1.0f, 0f, 0f));
            Robot orangeCombat = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, basePos + new Vector3(0f, 0f, 1.0f));
            Building orangeStation = CreateOperationalBuilding(arena.BuildingsRoot, "OrangeWoodStation", SideId.Orange, BuildingType.WoodStation, basePos + new Vector3(0f, 0f, 5f), config, match);
            fog.RefreshVisibility();

            playerWorker.Worker!.TickWorker(1.5f, match);
            AssertThat(playerWorker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(orangeWorker.CurrentHp).IsEqual(orangeWorker.MaxHp);
            AssertThat(orangeCombat.CurrentHp).IsEqual(orangeCombat.MaxHp);
            AssertThat(orangeStation.CurrentHp).IsEqual(orangeStation.MaxHp);

            // 2. Workers keep their current job (gathering) when attacked unless explicitly ordered
            Building playerWoodStation = CreateOperationalBuilding(arena.BuildingsRoot, "PlayerWoodStation", SideId.Cyan, BuildingType.WoodStation, basePos + new Vector3(-5f, 0f, -5f), config, match);
            Deposit woodDeposit = CreateDeposit(arena.DepositsRoot, "TestWoodDeposit", RawResourceType.Wood, basePos + new Vector3(-2f, 0f, -5f), 50, match);
            uint navIter = NavigationServer3D.MapGetIterationId(arena.NavigationRegion.GetNavigationMap());
            match.RebakeNavigationSync();
            await NavTestHelper.WaitForNavMapSync(runner, arena.NavigationRegion.GetNavigationMap(), navIter);

            AssertThat(RobotCommandService.IssueAssignWorkerOrder(playerWorker, playerWoodStation).AllAccepted).IsTrue();
            playerWorker.GlobalPosition = woodDeposit.GlobalPosition + new Vector3(woodDeposit.FootprintSize.X * 0.5f + 0.6f, 0f, 0f);
            playerWorker.Worker.TickWorker(0.1f, match);
            AssertThat(playerWorker.Worker.State).IsEqual(WorkerState.Gathering);

            // Extract some cargo to verify cargo preservation
            playerWorker.Worker.TickWorker(2.5f, match);
            AssertThat(playerWorker.Worker.HasCargo).IsTrue();
            AssertThat(playerWorker.Worker.CargoType).IsEqual(RawResourceType.Wood);
            int savedCargo = playerWorker.Worker.CargoAmount;

            // Damage the Worker -> must NOT interrupt gathering
            playerWorker.TakeDamage(15);
            playerWorker.Worker.TickWorker(0.2f, match);
            AssertThat(playerWorker.Worker.State).IsEqual(WorkerState.Gathering);
            AssertThat(playerWorker.Worker.AssignedStation).IsEqual(playerWoodStation);

            // 3. Ineligible targets (friendly, unreachable, hidden) are rejected and preserve current order & cargo
            AttackOrderResult friendlyResult = RobotCommandService.IssueAttackOrder(playerWorker, playerWoodStation, match);
            AssertThat(friendlyResult.AnyAccepted).IsFalse();
            AssertThat(playerWorker.Worker.State).IsEqual(WorkerState.Gathering);
            AssertThat(playerWorker.Worker.AssignedStation).IsEqual(playerWoodStation);

            Robot unreachableEnemy = match.SpawnRobot(SideId.Orange, RobotType.Worker, new Vector3(200f, 0f, 200f));
            AttackOrderResult unreachableResult = RobotCommandService.IssueAttackOrder(playerWorker, unreachableEnemy, match);
            AssertThat(unreachableResult.AnyAccepted).IsFalse();
            AssertThat(playerWorker.Worker.State).IsEqual(WorkerState.Gathering);
            unreachableEnemy.TakeDamage(unreachableEnemy.CurrentHp);

            // Hidden enemy via FogOfWar
            Robot hiddenEnemy = match.SpawnRobot(SideId.Orange, RobotType.Worker, new Vector3(25f, 0f, 25f));
            fog.RefreshVisibility();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, hiddenEnemy)).IsFalse();
            AttackOrderResult hiddenResult = RobotCommandService.IssueAttackOrder(playerWorker, hiddenEnemy, match);
            AssertThat(hiddenResult.AnyAccepted).IsFalse();
            AssertThat(playerWorker.Worker.State).IsEqual(WorkerState.Gathering);
            AssertThat(playerWorker.Worker.AssignedStation).IsEqual(playerWoodStation);

            // 4. Accepted attack replaces previous order, preserves cargo, navigates to 1.25m of edge, deals 5 dmg / 1s, 0 Ammo cost
            int ammoBefore = playerSide.Stockpile.Ammo;
            playerWorker.GlobalPosition = basePos + new Vector3(-4f, 0f, 0f);
            orangeWorker.GlobalPosition = basePos + new Vector3(1.5f, 0f, 0f);
            fog.RefreshVisibility();
            AssertThat(fog.IsEntityVisibleTo(SideId.Cyan, orangeWorker)).IsTrue();

            AttackOrderResult workerAttackRobot = RobotCommandService.IssueAttackOrder(playerWorker, orangeWorker, match);
            AssertThat(workerAttackRobot.AllAccepted).IsTrue();
            AssertThat(playerWorker.Worker.State).IsEqual(WorkerState.Attacking);
            AssertThat(playerWorker.Activity).IsEqual(RobotActivity.Attacking);
            AssertThat(playerWorker.Worker.AssignedStation).IsNull();
            AssertThat(playerWorker.Worker.CargoAmount).IsEqual(savedCargo);
            AssertThat(playerWorker.Worker.CargoType).IsEqual(RawResourceType.Wood);
            AssertThat(playerWorker.ActivityLabel).Contains("Attacking");

            // Out of melee reach (> 1.25m from edge) -> does not deal damage yet
            int orangeWorkerHpBefore = orangeWorker.CurrentHp;
            playerWorker.Worker.TickWorker(0.1f, match);
            AssertThat(orangeWorker.CurrentHp).IsEqual(orangeWorkerHpBefore);

            // Move within 1.25m of target edge -> deals 5 damage immediately, respects 1s interval, consumes 0 Ammo
            Vector3 meleeSpot = orangeWorker.GetClosestEdgePoint(playerWorker.GlobalPosition) + new Vector3(-1.1f, 0f, 0f);
            playerWorker.GlobalPosition = meleeSpot;
            playerWorker.Worker.TickWorker(0.1f, match);
            AssertThat(orangeWorker.CurrentHp).IsEqual(orangeWorkerHpBefore - 5);
            AssertThat(playerSide.Stockpile.Ammo).IsEqual(ammoBefore);
            AssertThat(playerWorker.CurrentAmmo).IsEqual(0);

            // Cooldown respected (1.0s)
            playerWorker.Worker.TickWorker(0.5f, match);
            AssertThat(orangeWorker.CurrentHp).IsEqual(orangeWorkerHpBefore - 5);
            playerWorker.Worker.TickWorker(0.6f, match);
            AssertThat(orangeWorker.CurrentHp).IsEqual(orangeWorkerHpBefore - 10);

            // When target dies, Worker ends Idle and still preserves cargo
            orangeWorker.TakeDamage(orangeWorker.CurrentHp);
            playerWorker.Worker.TickWorker(0.1f, match);
            AssertThat(playerWorker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(playerWorker.Worker.AttackTarget).IsNull();
            AssertThat(playerWorker.Worker.CargoAmount).IsEqual(savedCargo);

            // 5. Worker melee supports completed enemy Building, Construction site, and HQ
            // 5a. Completed Building
            Vector3 stationEdge = orangeStation.GetClosestEdgePoint(basePos) + new Vector3(0f, 0f, -1.0f);
            playerWorker.GlobalPosition = stationEdge;
            fog.RefreshVisibility();
            AssertThat(RobotCommandService.IssueAttackOrder(playerWorker, orangeStation, match).AllAccepted).IsTrue();
            int stationHpBefore = orangeStation.CurrentHp;
            playerWorker.Worker.TickWorker(1.1f, match);
            AssertThat(orangeStation.CurrentHp).IsEqual(stationHpBefore - 5);

            // 5b. Enemy Construction site
            orangeSide.Stockpile.Reset(new GoodAmounts(wood: 100, ore: 100));
            Building orangeSite = VerifierPlacement.PlaceNear(match, SideId.Orange, BuildingType.OreStation, basePos + new Vector3(4f, 0f, -4f), "Orange Site for Worker Melee", maxRadius: 4f);
            AssertThat(orangeSite.IsUnderConstruction).IsTrue();
            Vector3 siteEdge = orangeSite.GetClosestEdgePoint(basePos) + new Vector3(-1.0f, 0f, 0f);
            playerWorker.GlobalPosition = siteEdge;
            fog.RefreshVisibility();
            AssertThat(RobotCommandService.IssueAttackOrder(playerWorker, orangeSite, match).AllAccepted).IsTrue();
            int siteHpBefore = orangeSite.CurrentHp;
            playerWorker.Worker.TickWorker(1.1f, match);
            AssertThat(orangeSite.CurrentHp).IsEqual(siteHpBefore - 5);

            // 5c. Target leaves Current sight -> Worker ends Idle
            AssertThat(RobotCommandService.IssueAttackOrder(playerWorker, orangeCombat, match).AllAccepted).IsTrue();
            orangeCombat.GlobalPosition = new Vector3(30f, 0f, 30f);
            fog.RefreshVisibility();
            playerWorker.Worker.TickWorker(0.1f, match);
            AssertThat(playerWorker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(playerWorker.Worker.AttackTarget).IsNull();

            // 5d. Enemy HQ (and lethal Worker melee strike resolves HQ destruction -> Victory)
            Vector3 hqEdge = match.OrangeHq!.GetClosestEdgePoint(new Vector3(28f, 0f, 28f)) + new Vector3(-1.0f, 0f, 0f);
            playerWorker.GlobalPosition = hqEdge;
            fog.RefreshVisibility();
            AssertThat(RobotCommandService.IssueAttackOrder(playerWorker, match.OrangeHq, match).AllAccepted).IsTrue();
            int hqHpBefore = match.OrangeHq.CurrentHp;
            playerWorker.Worker.TickWorker(1.1f, match);
            AssertThat(match.OrangeHq.CurrentHp).IsEqual(hqHpBefore - 5);

            match.OrangeHq.TakeDamage(match.OrangeHq.CurrentHp - 5);
            playerWorker.Worker.TickWorker(1.1f, match);
            AssertThat(match.OrangeHq.IsAlive).IsFalse();
            AssertThat(match.HasMatchEnded).IsTrue();
            AssertThat(match.Result).IsEqual(MatchResult.Victory);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}

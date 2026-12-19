using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Combat;

/// <summary>
/// GdUnit4 port of Unity's Editor/RecoveryVerifier.cs (#34).
/// Verifies building passive regeneration (delay, reset on hit, fractional accumulation,
/// construction-site rules, destroyed buildings) and idle Robot HQ healing (8m footprint-edge range,
/// own HQ only, busy-state blocking for both Workers and Combat robots, proxy guard, destroyed robots).
/// </summary>
[TestSuite]
public sealed class RecoveryTests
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

    private static void TickBuilding(Building building, float totalSeconds, float stepSeconds, MatchController match)
    {
        float remaining = totalSeconds;
        while (remaining > 0.0001f)
        {
            float dt = Mathf.Min(stepSeconds, remaining);
            building.TickRegeneration(dt, match);
            remaining -= dt;
        }
    }

    private static void TickRobot(Robot robot, float totalSeconds, float stepSeconds, MatchController match)
    {
        float remaining = totalSeconds;
        while (remaining > 0.0001f)
        {
            float dt = Mathf.Min(stepSeconds, remaining);
            robot.TickHqHealing(dt, match);
            remaining -= dt;
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task BuildingRegenerationRespectsDelayFractionalAccumulationAndConstructionSites()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "BuildingRecoveryTestScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = arena.MatchController;
            MatchConfig config = arena.Config;
            match.InitializeMatch();
            arena.FogOfWar.ExploreWholeMap();
            arena.FogOfWar.ToggleFullMapReveal();

            SideState playerSide = match.GetSide(SideId.Cyan);
            playerSide.Stockpile.Reset(new GoodAmounts(wood: 200, ore: 200, crystal: 50, metal: 50, ammo: 50));

            // 1. HQ (max HP 800 -> 2.5% = 20 HP/s) regenerates after 5s without damage,
            //    and taking damage resets the 5s delay.
            Building? hq = match.PlayerHq;
            AssertThat(hq).IsNotNull();
            AssertThat(hq!.MaxHp).IsEqual(800);

            hq.TakeDamage(100);
            AssertThat(hq.CurrentHp).IsEqual(700);

            // 4.9s without damage -> still waiting on 5s delay
            TickBuilding(hq, 4.9f, 0.1f, match);
            AssertThat(hq.CurrentHp).IsEqual(700);

            // Another damaging hit at 4.9s resets the 5s delay
            hq.TakeDamage(20);
            AssertThat(hq.CurrentHp).IsEqual(680);

            // Another 4.5s -> still no regeneration because delay reset
            TickBuilding(hq, 4.5f, 0.1f, match);
            AssertThat(hq.CurrentHp).IsEqual(680);

            // Clear remaining 0.5s delay + 1.0s regen -> +20 HP (2.5% of 800)
            TickBuilding(hq, 1.5f, 0.1f, match);
            AssertThat(hq.CurrentHp).IsEqual(700);

            // Regain remaining 100 HP over 5s and cap at 800
            TickBuilding(hq, 6.0f, 0.2f, match);
            AssertThat(hq.CurrentHp).IsEqual(800);

            // 2. Completed WoodStation (max HP 160 -> 2.5% = 4 HP/s) with small 0.05s frame ticks
            //    verifies fractional HP accumulation (0.2 HP/tick -> 4 HP after 20 ticks).
            Building station = CreateOperationalBuilding(
                arena.BuildingsRoot, "TestWoodStation", SideId.Cyan, BuildingType.WoodStation,
                new Vector3(-20f, 0f, -20f), config, match);
            AssertThat(station.MaxHp).IsEqual(160);

            station.TakeDamage(30);
            AssertThat(station.CurrentHp).IsEqual(130);

            // Clear 5s delay in 0.05s steps -> still 130
            TickBuilding(station, 5.0f, 0.05f, match);
            AssertThat(station.CurrentHp).IsEqual(130);

            // 1.0s in 0.05s steps -> +4 HP (2.5% of 160)
            TickBuilding(station, 1.0f, 0.05f, match);
            AssertThat(station.CurrentHp).IsEqual(134);

            // Damage while regenerating stops healing immediately and resets delay
            station.TakeDamage(10);
            AssertThat(station.CurrentHp).IsEqual(124);
            TickBuilding(station, 4.0f, 0.1f, match);
            AssertThat(station.CurrentHp).IsEqual(124);

            // 3. Construction site retains damage and does NOT regenerate while under construction.
            //    Case A: damaged >5s before completion -> eligible once complete.
            Building siteA = VerifierPlacement.PlaceNear(match, SideId.Cyan, BuildingType.Turret,
                new Vector3(-16f, 0f, -20f), "Recovery Site A", maxRadius: 4f);
            AssertThat(siteA.IsUnderConstruction).IsTrue();
            AssertThat(siteA.MaxHp).IsEqual(200);

            siteA.TakeDamage(50);
            AssertThat(siteA.CurrentHp).IsEqual(150);

            // 7s pass while still under construction -> must NOT regenerate
            TickBuilding(siteA, 7.0f, 0.2f, match);
            AssertThat(siteA.CurrentHp).IsEqual(150);

            // Complete construction: already clear of 5s delay -> regains 2.5% of 200 = 5 HP/s
            siteA.CompleteConstruction();
            AssertThat(siteA.CurrentHp).IsEqual(150);
            TickBuilding(siteA, 2.0f, 0.1f, match);
            AssertThat(siteA.CurrentHp).IsEqual(160);

            //    Case B: damaged 2s before completion -> must still wait remaining 3s after completion.
            Building siteB = VerifierPlacement.PlaceNear(match, SideId.Cyan, BuildingType.Turret,
                new Vector3(-10f, 0f, -20f), "Recovery Site B", maxRadius: 4f);
            siteB.TakeDamage(40);
            TickBuilding(siteB, 2.0f, 0.2f, match);
            AssertThat(siteB.CurrentHp).IsEqual(160);

            siteB.CompleteConstruction();
            TickBuilding(siteB, 2.5f, 0.1f, match);
            AssertThat(siteB.CurrentHp).IsEqual(160);

            // Clear remaining 0.5s + 2.0s regen -> +10 HP
            TickBuilding(siteB, 2.5f, 0.1f, match);
            AssertThat(siteB.CurrentHp).IsEqual(170);

            // 4. Network proxy buildings never regenerate locally
            siteB.SetNetworkProxyMode(true);
            TickBuilding(siteB, 10f, 0.2f, match);
            AssertThat(siteB.CurrentHp).IsEqual(170);

            // 5. Destroyed building never heals
            int beforeDestroyHp = station.CurrentHp;
            station.TakeDamage(beforeDestroyHp);
            AssertThat(station.IsAlive).IsFalse();
            AssertThat(station.CurrentHp).IsEqual(0);
            station.TickRegeneration(10f, match);
            station.Heal(50);
            AssertThat(station.IsAlive).IsFalse();
            AssertThat(station.CurrentHp).IsEqual(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task IdleRobotHqHealingRespectsRangeDelayOwnHqAndBusyStates()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "RobotRecoveryTestScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = arena.MatchController;
            MatchConfig config = arena.Config;
            match.InitializeMatch();
            arena.FogOfWar.ExploreWholeMap();
            arena.FogOfWar.ToggleFullMapReveal();

            SideState playerSide = match.GetSide(SideId.Cyan);
            playerSide.Stockpile.Reset(new GoodAmounts(wood: 200, ore: 200, crystal: 50, metal: 50, ammo: 0));

            Building? playerHq = match.PlayerHq; // (-34, 0, -34), footprint 4x4
            Vector3 hqPos = playerHq!.GlobalPosition;

            // 1. Idle friendly Worker exactly at 8.0m from HQ footprint edge (x = -32 + 8 = -24, z = -34)
            Vector3 atEdgeLimit = new(hqPos.X + 2f + 8f, 0f, hqPos.Z);
            AssertThat(Mathf.Abs(playerHq.GetHorizontalDistanceToEdge(atEdgeLimit) - 8f)).IsLess(0.01f);

            Robot worker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, atEdgeLimit);
            worker.GlobalPosition = atEdgeLimit;
            worker.TakeDamage(30); // 80 -> 50
            AssertThat(worker.CurrentHp).IsEqual(50);

            // 4.9s without damage -> no healing yet
            TickRobot(worker, 4.9f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            // Hit at 4.9s resets delay
            worker.TakeDamage(5); // 50 -> 45
            TickRobot(worker, 4.5f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(45);

            // Clear remaining 0.5s + 1.0s in 0.05s steps -> +5 HP (5 HP/s)
            TickRobot(worker, 1.5f, 0.05f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            // 2. Outside 8m of own HQ footprint (8.5m from edge) -> stops healing
            worker.GlobalPosition = new Vector3(hqPos.X + 2f + 8.5f, 0f, hqPos.Z);
            AssertThat(worker.IsWithinOwnHqHealRange(match)).IsFalse();
            TickRobot(worker, 3.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            // Move back within range -> resumes healing and caps at 80 HP
            worker.GlobalPosition = new Vector3(hqPos.X + 5f, 0f, hqPos.Z);
            TickRobot(worker, 10.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(worker.MaxHp);

            // 3. Enemy Robot within 8m of Player HQ does NOT heal (must be own HQ)
            Robot enemyNearPlayerHq = match.SpawnRobot(SideId.Orange, RobotType.Worker, new Vector3(hqPos.X + 5f, 0f, hqPos.Z));
            enemyNearPlayerHq.TakeDamage(20);
            TickRobot(enemyNearPlayerHq, 8.0f, 0.1f, match);
            AssertThat(enemyNearPlayerHq.CurrentHp).IsEqual(enemyNearPlayerHq.MaxHp - 20);

            // 4. Busy activities prevent healing even within 8m of own HQ and past 5s delay
            Vector3 nearHq = new(hqPos.X + 4.5f, 0f, hqPos.Z + 2f);
            worker.GlobalPosition = nearHq;
            worker.TakeDamage(30); // 80 -> 50
            TickRobot(worker, 5.0f, 0.1f, match); // clear 5s delay

            // 4a. Moving
            MoveOrderResult moveOrder = RobotCommandService.IssueMoveOrder(worker, new Vector3(hqPos.X + 7f, 0f, hqPos.Z + 2f));
            AssertThat(moveOrder.AnyAccepted).IsTrue();
            AssertThat(worker.Mover!.IsMoving).IsTrue();
            TickRobot(worker, 2.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);
            worker.Mover.Stop();

            // 4b. Gathering (MovingToDeposit / Gathering) & Unloading (MovingToStation / Unloading)
            Building woodStation = CreateOperationalBuilding(
                arena.BuildingsRoot, "NearHqWoodStation", SideId.Cyan, BuildingType.WoodStation,
                new Vector3(hqPos.X + 6f, 0f, hqPos.Z - 2f), config, match);
            Deposit woodDeposit = new()
            {
                Name = "NearHqWoodDeposit",
                Position = new Vector3(hqPos.X + 6f, 0f, hqPos.Z + 4f)
            };
            arena.DepositsRoot.AddChild(woodDeposit);
            woodDeposit.Configure(RawResourceType.Wood, 200, new Vector2(1.3f, 1.3f));
            match.RegisterDeposit(woodDeposit);

            uint navIter = NavigationServer3D.MapGetIterationId(arena.NavigationRegion.GetNavigationMap());
            match.RebakeNavigationSync();
            await NavTestHelper.WaitForNavMapSync(runner, arena.NavigationRegion.GetNavigationMap(), navIter);

            AssignWorkerOrderResult assignResult = RobotCommandService.IssueAssignWorkerOrder(worker, woodStation);
            AssertThat(assignResult.AllAccepted).IsTrue();
            AssertThat(worker.Worker!.State).IsEqual(WorkerState.MovingToDeposit);
            TickRobot(worker, 2.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            worker.GlobalPosition = woodDeposit.GlobalPosition + new Vector3(-1.1f, 0f, 0f);
            worker.Worker.TickWorker(0.1f, match);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Gathering);
            TickRobot(worker, 2.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            worker.Worker.TickWorker(config.WorkerFillSeconds + 0.2f, match);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.MovingToStation);
            TickRobot(worker, 2.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            worker.GlobalPosition = woodStation.GetClosestEdgePoint(worker.GlobalPosition) + new Vector3(-0.6f, 0f, 0f);
            worker.Worker.TickWorker(0.1f, match);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Unloading);
            TickRobot(worker, 2.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            // 4c. Building (MovingToConstructionSite / Building)
            Building nearSite = VerifierPlacement.PlaceNear(match, SideId.Cyan, BuildingType.Turret,
                new Vector3(hqPos.X + 2f, 0f, hqPos.Z + 6f), "Near HQ Site", maxRadius: 4f);
            BuildOrderResult buildOrder = RobotCommandService.IssueBuildOrder(worker, nearSite);
            AssertThat(buildOrder.AllAccepted).IsTrue();
            TickRobot(worker, 2.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            worker.GlobalPosition = nearSite.GetClosestEdgePoint(worker.GlobalPosition) + new Vector3(0f, 0f, -0.6f);
            worker.Worker.TickWorker(0.1f, match);
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Building);
            TickRobot(worker, 2.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            // 4d. Explicit Worker attack
            arena.FogOfWar.RefreshVisibility();
            AttackOrderResult workerAttack = RobotCommandService.IssueAttackOrder(worker, enemyNearPlayerHq, match);
            AssertThat(workerAttack.AllAccepted).IsTrue();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Attacking);
            TickRobot(worker, 2.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(50);

            // Cancel worker order & stop -> now idle in HQ range -> heals!
            worker.Worker.CancelAssignmentForMoveOrder();
            worker.Mover.Stop();
            worker.GlobalPosition = nearHq;
            TickRobot(worker, 2.0f, 0.1f, match);
            AssertThat(worker.CurrentHp).IsEqual(60);

            // 5. CombatRobot busy states: auto-fire, explicit attack, rearming, waiting-for-ammo
            Robot combat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, new Vector3(hqPos.X + 5f, 0f, hqPos.Z + 1f));
            combat.Combat!.SetAmmoForTesting(10);
            combat.TakeDamage(40); // 120 -> 80
            TickRobot(combat, 5.0f, 0.1f, match); // clear 5s delay

            // 5a. Automatic fire (Idle state, enemy CombatRobot within 7m, ammo > 0)
            Robot enemyCombat = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, new Vector3(hqPos.X + 10f, 0f, hqPos.Z + 1f));
            arena.FogOfWar.RefreshVisibility();
            AssertThat(combat.Combat.State).IsEqual(CombatRobotState.Idle);
            AssertThat(combat.Combat.IsAutoFiring(match)).IsTrue();
            combat.Combat.TickCombat(0.1f, match);
            TickRobot(combat, 2.0f, 0.1f, match);
            AssertThat(combat.CurrentHp).IsEqual(80);

            // 5b. Explicit attack
            AttackOrderResult combatAttack = RobotCommandService.IssueAttackOrder(combat, enemyCombat, match);
            AssertThat(combatAttack.AllAccepted).IsTrue();
            AssertThat(combat.Combat.State).IsEqual(CombatRobotState.Attacking);
            TickRobot(combat, 2.0f, 0.1f, match);
            AssertThat(combat.CurrentHp).IsEqual(80);

            // Remove enemy CombatRobot so auto-fire stops
            enemyCombat.TakeDamage(enemyCombat.CurrentHp);

            // 5c. Rearming & WaitingForAmmo (stockpile has 0 Ammo)
            Building munitions = CreateOperationalBuilding(
                arena.BuildingsRoot, "NearHqMunitions", SideId.Cyan, BuildingType.MunitionsFactory,
                new Vector3(hqPos.X + 1f, 0f, hqPos.Z - 6f), config, match);
            navIter = NavigationServer3D.MapGetIterationId(arena.NavigationRegion.GetNavigationMap());
            match.RebakeNavigationSync();
            await NavTestHelper.WaitForNavMapSync(runner, arena.NavigationRegion.GetNavigationMap(), navIter);

            RearmOrderResult rearmOrder = RobotCommandService.IssueRearmOrder(combat, munitions, match);
            AssertThat(rearmOrder.AllAccepted).IsTrue();
            AssertThat(combat.Combat.State).IsEqual(CombatRobotState.Rearming);
            TickRobot(combat, 2.0f, 0.1f, match);
            AssertThat(combat.CurrentHp).IsEqual(80);

            combat.GlobalPosition = munitions.GetClosestEdgePoint(combat.GlobalPosition) + new Vector3(0f, 0f, 0.6f);
            combat.Combat.TickCombat(0.1f, match);
            AssertThat(combat.Combat.State).IsEqual(CombatRobotState.WaitingForAmmo);
            TickRobot(combat, 2.0f, 0.1f, match);
            AssertThat(combat.CurrentHp).IsEqual(80);

            // Give Ammo so rearm completes -> CombatRobot becomes Idle near HQ -> heals!
            playerSide.Stockpile.Add(GoodType.Ammo, 24);
            combat.Combat.TickCombat(0.1f, match);
            AssertThat(combat.Combat.State).IsEqual(CombatRobotState.Idle);
            AssertThat(combat.IsIdleForHealing(match)).IsTrue();
            TickRobot(combat, 2.0f, 0.1f, match);
            AssertThat(combat.CurrentHp).IsEqual(90);

            // 6. Network proxy Robot never heals locally
            combat.SetNetworkProxyMode(true);
            TickRobot(combat, 10f, 0.1f, match);
            AssertThat(combat.CurrentHp).IsEqual(90);

            // 7. Destroyed Robot never heals
            combat.SetNetworkProxyMode(false);
            combat.TakeDamage(combat.CurrentHp);
            AssertThat(combat.IsAlive).IsFalse();
            AssertThat(combat.CurrentHp).IsEqual(0);
            combat.TickHqHealing(10f, match);
            combat.Heal(50);
            AssertThat(combat.IsAlive).IsFalse();
            AssertThat(combat.CurrentHp).IsEqual(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}

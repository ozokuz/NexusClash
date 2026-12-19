using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Combat;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Combat;

/// <summary>
/// GdUnit4 port of Unity's Editor/CombatVerifier.cs.
/// Verifies Combat robot auto-fire, explicit attacks, Munitions Factory rearming,
/// Turret targeting &amp; Stockpile Ammo depletion, CombatTracer primitives,
/// and HQ destruction -> Victory/Defeat.
/// </summary>
[TestSuite]
public sealed class CombatTests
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

    private static bool ContainsBuilding(SideState side, Building target)
    {
        for (int i = 0; i < side.Buildings.Count; i++)
        {
            if (side.Buildings[i] == target)
            {
                return true;
            }
        }
        return false;
    }

    private static bool ContainsRobot(SideState side, Robot target)
    {
        for (int i = 0; i < side.Robots.Count; i++)
        {
            if (side.Robots[i] == target)
            {
                return true;
            }
        }
        return false;
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CombatRearmingTurretAndTracerRulesWork()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "CombatTestScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = arena.MatchController;
            MatchConfig config = arena.Config;
            match.InitializeMatch();
            // Reveal map so Combat & Turret placement/targeting tests aren't blocked by fog
            // (FogOfWar targeting is explicitly verified in WorkerMeleeCombatTests).
            arena.FogOfWar.ExploreWholeMap();
            arena.FogOfWar.ToggleFullMapReveal();

            SideState playerSide = match.GetSide(SideId.Cyan);
            SideState orangeSide = match.GetSide(SideId.Orange);

            // Open ground near (-20, 0, -20), wherever this Map's Deposits and HQs are.
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);

            // 1. Spawn Player Combat robot (starts with empty 24-Ammo Magazine)
            Robot playerCombat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            AssertThat(playerCombat.Combat).IsNotNull();
            AssertThat(playerCombat.CurrentAmmo).IsEqual(0);
            AssertThat(playerCombat.MagazineCapacity).IsEqual(24);

            // 2. Idle auto-targeting: ignores enemy Worker & Building, fires only at enemy Combat robot
            playerCombat.Combat!.SetAmmoForTesting(10);
            CombatTracer.ResetDiagnosticsForTesting();

            Robot orangeWorker = match.SpawnRobot(SideId.Orange, RobotType.Worker, basePos + new Vector3(4f, 0f, 0f));
            Building orangeStation = CreateOperationalBuilding(arena.BuildingsRoot, "OrangeWoodStation", SideId.Orange, BuildingType.WoodStation, basePos + new Vector3(0f, 0f, 5f), config, match);
            arena.FogOfWar.RefreshVisibility();

            playerCombat.Combat.TickCombat(0.1f, match);
            AssertThat(orangeWorker.CurrentHp).IsEqual(orangeWorker.MaxHp);
            AssertThat(orangeStation.CurrentHp).IsEqual(orangeStation.MaxHp);
            AssertThat(playerCombat.CurrentAmmo).IsEqual(10);
            AssertThat(CombatTracer.SpawnedCount).IsEqual(0);

            // Place enemy Combat robot in range (7m from edge)
            Robot orangeCombat = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, basePos + new Vector3(6.5f, 0f, 0f));
            arena.FogOfWar.RefreshVisibility();

            playerCombat.Combat.TickCombat(0.1f, match);
            AssertThat(orangeCombat.CurrentHp).IsEqual(orangeCombat.MaxHp - 10);
            AssertThat(playerCombat.CurrentAmmo).IsEqual(9);
            AssertThat(CombatTracer.SpawnedCount).IsEqual(1);

            // Shot cooldown respected (1s)
            playerCombat.Combat.TickCombat(0.5f, match);
            AssertThat(orangeCombat.CurrentHp).IsEqual(orangeCombat.MaxHp - 10);
            playerCombat.Combat.TickCombat(0.6f, match);
            AssertThat(orangeCombat.CurrentHp).IsEqual(orangeCombat.MaxHp - 20);
            AssertThat(CombatTracer.SpawnedCount).IsEqual(2);

            // 3. Explicit attack order can target enemy Worker, Building, and Construction site
            Robot playerWorker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, basePos + new Vector3(-2f, 0f, 0f));
            arena.FogOfWar.RefreshVisibility();

            // Mixed selection: both Worker and Combat robot accepted on visible reachable enemy
            AttackOrderResult mixedResult = RobotCommandService.IssueAttackOrder(new[] { playerWorker, playerCombat }, orangeWorker, match);
            AssertThat(mixedResult.AcceptedCount).IsEqual(2);
            AssertThat(mixedResult.RejectedCount).IsEqual(0);
            AssertThat(playerWorker.Worker!.State).IsEqual(WorkerState.Attacking);
            AssertThat(playerWorker.Activity).IsEqual(RobotActivity.Attacking);

            playerCombat.Combat.TickCombat(1.1f, match);
            AssertThat(orangeWorker.CurrentHp).IsEqual(orangeWorker.MaxHp - 10);
            playerWorker.Worker.CancelAssignmentForMoveOrder();

            // Explicit attack on enemy Building
            AttackOrderResult bldgAttack = RobotCommandService.IssueAttackOrder(playerCombat, orangeStation, match);
            AssertThat(bldgAttack.AllAccepted).IsTrue();
            playerCombat.Combat.TickCombat(1.1f, match);
            AssertThat(orangeStation.CurrentHp).IsEqual(orangeStation.MaxHp - 10);

            // Explicit attack on enemy Construction site and clean destruction
            orangeSide.Stockpile.Reset(new GoodAmounts(wood: 100, ore: 100));
            Building orangeSite = VerifierPlacement.PlaceNear(match, SideId.Orange, BuildingType.OreStation, basePos + new Vector3(0f, 0f, -5f), "Orange Construction site for test", maxRadius: 4f);
            arena.FogOfWar.RefreshVisibility();
            AssertThat(orangeSite.IsUnderConstruction).IsTrue();
            AssertThat(RobotCommandService.IssueAttackOrder(playerCombat, orangeSite, match).AllAccepted).IsTrue();
            playerCombat.Combat.TickCombat(1.1f, match);
            AssertThat(orangeSite.CurrentHp).IsLess(orangeSite.MaxHp);

            // Destroy construction site cleanly
            orangeSite.TakeDamage(orangeSite.CurrentHp);
            AssertThat(orangeSite.IsAlive).IsFalse();
            AssertThat(ContainsBuilding(orangeSide, orangeSite)).IsFalse();

            // 4. Turret wired into Build, targets nearest enemy Robot, spends Stockpile Ammo, stops at 0 Ammo
            playerSide.Stockpile.Reset(new GoodAmounts(wood: 100, ore: 100, crystal: 8, metal: 0, ammo: 24));
            Building turretBuilding = VerifierPlacement.PlaceNear(match, SideId.Cyan, BuildingType.Turret, basePos + new Vector3(0f, 0f, -8f), "Player Turret for test", maxRadius: 4f);
            AssertThat(playerSide.Stockpile.Wood).IsEqual(70);
            AssertThat(playerSide.Stockpile.Ore).IsEqual(80);
            AssertThat(turretBuilding.Turret).IsNotNull();

            // Does not fire while under construction
            Vector3 turretPos = turretBuilding.GlobalPosition;
            Robot orangeNearTurret = match.SpawnRobot(SideId.Orange, RobotType.Worker, turretPos + new Vector3(4f, 0f, 0f));
            Robot orangeFartherTurret = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, turretPos + new Vector3(7f, 0f, 0f));
            arena.FogOfWar.RefreshVisibility();

            turretBuilding.Turret!.TickTurret(0.1f, match);
            AssertThat(orangeNearTurret.CurrentHp).IsEqual(orangeNearTurret.MaxHp);

            // Complete construction -> fires at nearest enemy Robot (orangeNearTurret), 12 dmg / 1.2s, 1 Ammo each
            turretBuilding.CompleteConstruction();
            arena.FogOfWar.RefreshVisibility();
            int tracersBeforeTurret = CombatTracer.SpawnedCount;
            turretBuilding.Turret.TickTurret(0.1f, match);
            AssertThat(orangeNearTurret.CurrentHp).IsEqual(orangeNearTurret.MaxHp - 12);
            AssertThat(orangeFartherTurret.CurrentHp).IsEqual(orangeFartherTurret.MaxHp);
            AssertThat(playerSide.Stockpile.Ammo).IsEqual(23);
            AssertThat(CombatTracer.SpawnedCount).IsEqual(tracersBeforeTurret + 1);

            // Second shot spends last Ammo
            AssertThat(playerSide.Stockpile.TrySpend(new GoodAmounts(wood: 0, ore: 0, ammo: 22))).IsTrue();
            turretBuilding.Turret.TickTurret(1.25f, match);
            AssertThat(orangeNearTurret.CurrentHp).IsEqual(orangeNearTurret.MaxHp - 24);
            AssertThat(playerSide.Stockpile.Ammo).IsEqual(0);

            // Third attempt with 0 Ammo -> does NOT fire
            turretBuilding.Turret.TickTurret(1.5f, match);
            AssertThat(orangeNearTurret.CurrentHp).IsEqual(orangeNearTurret.MaxHp - 24);
            AssertThat(turretBuilding.Turret.IsOutOfAmmo).IsTrue();

            // Destroy enemy Robot cleanly
            orangeNearTurret.TakeDamage(orangeNearTurret.CurrentHp);
            AssertThat(orangeNearTurret.IsAlive).IsFalse();
            AssertThat(ContainsRobot(orangeSide, orangeNearTurret)).IsFalse();

            // 5. Rearming scenarios
            // 5a. Missing Munitions Factory -> waits for a new order (Idle)
            string lastStoppedNote = string.Empty;
            void OnStopped(CombatRobotLogic logic, string note)
            {
                if (logic == playerCombat.Combat)
                {
                    lastStoppedNote = note;
                }
            }
            match.CombatRobotStoppedWithNote += OnStopped;
            try
            {
                // Auto-rearm off (the default): an empty Magazine stops the robot, and it refuses attacks until rearmed.
                AssertThat(playerCombat.Combat.AutoRearm).IsFalse();
                playerCombat.Combat.SetAmmoForTesting(1);
                AssertThat(RobotCommandService.IssueAttackOrder(playerCombat, orangeStation, match).AllAccepted).IsTrue();
                playerCombat.Combat.TickCombat(1.1f, match);
                AssertThat(playerCombat.CurrentAmmo).IsEqual(0);
                AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Idle);
                AssertThat(lastStoppedNote).IsEqual(CombatRobotLogic.MagazineEmptyNote);
                AttackOrderResult emptyAttack = RobotCommandService.IssueAttackOrder(playerCombat, orangeStation, match);
                AssertThat(emptyAttack.AnyAccepted).IsFalse();
                AssertThat(emptyAttack.FailureReason).IsEqual(CombatRobotLogic.MagazineEmptyNote);

                // The rearming scenarios below have Auto-rearm on.
                AssertThat(RobotCommandService.IssueSetAutoRearmOrder(new[] { playerCombat }, true, match).AllAccepted).IsTrue();
                playerCombat.Combat.SetAmmoForTesting(1);
                AssertThat(RobotCommandService.IssueAttackOrder(playerCombat, orangeStation, match).AllAccepted).IsTrue();
                playerCombat.Combat.TickCombat(1.1f, match);
                AssertThat(playerCombat.CurrentAmmo).IsEqual(0);
                AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Idle);
                AssertThat(lastStoppedNote).IsEqual("No reachable Munitions Factory");
            }
            finally
            {
                match.CombatRobotStoppedWithNote -= OnStopped;
            }

            // 5b. Unreachable Munitions Factory -> waits for a new order (Idle)
            Building unreachableMunitions = CreateOperationalBuilding(arena.BuildingsRoot, "UnreachableMunitions", SideId.Cyan, BuildingType.MunitionsFactory, new Vector3(200f, 0f, 200f), config, match);
            AssertThat(RobotCommandService.IssueAttackOrder(playerCombat, orangeStation, match).AllAccepted).IsTrue();
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Idle);
            unreachableMunitions.DestroyBuilding();

            // 5c. Reachable Munitions Factory -> empty-magazine travel, replacement by valid order, partial reload, waiting for Ammo
            Vector3 munitionsPos = basePos + new Vector3(-12f, 0f, -12f);
            Building reachableMunitions = CreateOperationalBuilding(arena.BuildingsRoot, "ReachableMunitions", SideId.Cyan, BuildingType.MunitionsFactory, munitionsPos, config, match);
            uint navIter = NavigationServer3D.MapGetIterationId(arena.NavigationRegion.GetNavigationMap());
            match.RebakeNavigationSync();
            await NavTestHelper.WaitForNavMapSync(runner, arena.NavigationRegion.GetNavigationMap(), navIter);

            playerCombat.Combat.SetAmmoForTesting(1);
            AssertThat(RobotCommandService.IssueAttackOrder(playerCombat, orangeStation, match).AllAccepted).IsTrue();
            playerCombat.Combat.TickCombat(1.1f, match);
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Rearming);
            AssertThat(playerCombat.Combat.RearmFactory).IsEqual(reachableMunitions);
            AssertThat(playerCombat.Combat.ResumeAttackTarget).IsEqual(orangeStation);

            // Invalid order (unreachable destination) does NOT override rearm trip
            MoveOrderResult invalidMove = RobotCommandService.IssueMoveOrder(playerCombat, new Vector3(200f, 0f, 200f));
            AssertThat(invalidMove.AnyAccepted).IsFalse();
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Rearming);

            // Valid Move order DOES override rearm trip
            MoveOrderResult validMove = RobotCommandService.IssueMoveOrder(playerCombat, basePos + new Vector3(-4f, 0f, 0f));
            AssertThat(validMove.AllAccepted).IsTrue();
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Moving);
            AssertThat(playerCombat.Combat.RearmFactory).IsNull();

            // Trigger rearm again and move to Munitions Factory edge with 0 Stockpile Ammo -> WaitingForAmmo
            playerSide.Stockpile.Reset(new GoodAmounts(0, 0, 0, 0, ammo: 0));
            AssertThat(RobotCommandService.IssueAttackOrder(playerCombat, orangeStation, match).AllAccepted).IsTrue();
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Rearming);

            Vector3 edgePos = munitionsPos + new Vector3(reachableMunitions.FootprintSize.X * 0.5f + 0.6f, 0f, 0f);
            playerCombat.GlobalPosition = edgePos;
            playerCombat.Combat.TickCombat(0.1f, match);
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.WaitingForAmmo);

            // Partial reload: add 5 Ammo (< 24 capacity) -> reloads 5 and resumes attacking orangeStation
            playerSide.Stockpile.Add(GoodType.Ammo, 5);
            playerCombat.Combat.TickCombat(0.1f, match);
            AssertThat(playerCombat.CurrentAmmo).IsEqual(5);
            AssertThat(playerSide.Stockpile.Ammo).IsEqual(0);
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Attacking);
            AssertThat(playerCombat.Combat.ExplicitTarget).IsEqual(orangeStation);

            // 5d. Explicit Rearm order: targets specific factory, clears attack target, waits until full, skips full robots
            Vector3 secondMunitionsPos = basePos + new Vector3(-2f, 0f, -12f);
            Building secondMunitions = CreateOperationalBuilding(arena.BuildingsRoot, "SecondMunitions", SideId.Cyan, BuildingType.MunitionsFactory, secondMunitionsPos, config, match);
            navIter = NavigationServer3D.MapGetIterationId(arena.NavigationRegion.GetNavigationMap());
            match.RebakeNavigationSync();
            await NavTestHelper.WaitForNavMapSync(runner, arena.NavigationRegion.GetNavigationMap(), navIter);

            // Under-construction Munitions Factory must be refused
            playerSide.Stockpile.Reset(new GoodAmounts(wood: 100, ore: 100));
            Building constructingMunitions = VerifierPlacement.PlaceNear(match, SideId.Cyan, BuildingType.MunitionsFactory, basePos + new Vector3(10f, 0f, -12f), "Constructing Munitions Factory", maxRadius: 4f);
            AssertThat(constructingMunitions.IsUnderConstruction).IsTrue();
            RearmOrderResult constructingResult = RobotCommandService.IssueRearmOrder(playerCombat, constructingMunitions, match);
            AssertThat(constructingResult.AnyAccepted).IsFalse();
            AssertThat(constructingResult.FailureReason).IsEqual("Munitions Factory under construction");
            constructingMunitions.DestroyBuilding();

            // Full Combat robot alone is refused with "Magazine already full"
            Robot fullCombat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos + new Vector3(-4f, 0f, 0f));
            fullCombat.Combat!.SetAmmoForTesting(fullCombat.MagazineCapacity);
            RearmOrderResult fullOnlyResult = RobotCommandService.IssueRearmOrder(fullCombat, secondMunitions, match);
            AssertThat(fullOnlyResult.AnyAccepted).IsFalse();
            AssertThat(fullOnlyResult.FailureReason).IsEqual("Magazine already full");
            AssertThat(fullCombat.Combat.State).IsEqual(CombatRobotState.Idle);

            // Group of partial + full Combat robots: partial accepts, full skipped silently
            playerCombat.GlobalPosition = basePos;
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Attacking);
            RearmOrderResult squadRearm = RobotCommandService.IssueRearmOrder(new[] { playerCombat, fullCombat }, reachableMunitions, match);
            AssertThat(squadRearm.AcceptedCount).IsEqual(1);
            AssertThat(squadRearm.RejectedCount).IsEqual(0);
            AssertThat(squadRearm.FailureReason).IsEmpty();
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Rearming);
            AssertThat(playerCombat.Combat.RearmFactory).IsEqual(reachableMunitions);
            AssertThat(playerCombat.Combat.ExplicitTarget).IsNull();
            AssertThat(playerCombat.Combat.ResumeAttackTarget).IsNull();
            AssertThat(fullCombat.Combat.State).IsEqual(CombatRobotState.Idle);

            // Mixed selection with Worker: Worker rejected with "Only Combat robots can rearm"
            RearmOrderResult mixedRearm = RobotCommandService.IssueRearmOrder(new[] { playerWorker, playerCombat }, secondMunitions, match);
            AssertThat(mixedRearm.AcceptedCount).IsEqual(1);
            AssertThat(mixedRearm.RejectedCount).IsEqual(1);
            AssertThat(mixedRearm.FailureReason).IsEqual("Only Combat robots can rearm");
            AssertThat(playerCombat.Combat.RearmFactory).IsEqual(secondMunitions);

            // Partial Magazine explicit Rearm waits at the Munitions Factory until full (24/24), then goes Idle without resuming attack
            playerSide.Stockpile.Reset(new GoodAmounts(0, 0, 0, 0, ammo: 4));
            Vector3 secondEdgePos = secondMunitionsPos + new Vector3(secondMunitions.FootprintSize.X * 0.5f + 0.6f, 0f, 0f);
            playerCombat.GlobalPosition = secondEdgePos;
            playerCombat.Combat.TickCombat(0.1f, match);
            AssertThat(playerCombat.CurrentAmmo).IsEqual(9);
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.WaitingForAmmo);

            playerCombat.Combat.TickCombat(0.1f, match);
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.WaitingForAmmo);

            // Destroy secondMunitions while waiting -> falls back to reachableMunitions
            secondMunitions.DestroyBuilding();
            playerCombat.Combat.TickCombat(0.1f, match);
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Rearming);
            AssertThat(playerCombat.Combat.RearmFactory).IsEqual(reachableMunitions);

            // Move to reachableMunitions and supply remaining 15 Ammo -> fills to 24/24 and goes Idle (no attack resume)
            playerSide.Stockpile.Add(GoodType.Ammo, 20);
            playerCombat.GlobalPosition = edgePos;
            playerCombat.Combat.TickCombat(0.1f, match);
            AssertThat(playerCombat.CurrentAmmo).IsEqual(24);
            AssertThat(playerSide.Stockpile.Ammo).IsEqual(5);
            AssertThat(playerCombat.Combat.State).IsEqual(CombatRobotState.Idle);
            AssertThat(playerCombat.Combat.ExplicitTarget).IsNull();

            // 6. R hotkey orders selected partial CombatRobot to rearm
            playerCombat.Combat.SetAmmoForTesting(5);
            arena.PlayerInput.Selection.SelectSingleRobot(playerCombat);
            bool handledR = arena.PlayerInput.HandleHotkey(ControlBindings.RearmCombatRobots, shiftHeld: false, match);
            AssertThat(handledR).IsTrue();

            // 7. CombatTracer spawns a primitive MeshInstance3D beam and cleans up after lifetime
            var tracer = CombatTracer.Spawn(basePos + Vector3.Up, basePos + new Vector3(4f, 1f, 0f), SideId.Cyan, arena.BuildingsRoot);
            AssertThat(tracer).IsNotNull();
            MeshInstance3D? beam = tracer!.GetNodeOrNull<MeshInstance3D>("Beam");
            AssertThat(beam).IsNotNull();
            AssertThat(beam!.Mesh).IsInstanceOf<BoxMesh>();
            tracer._Process(0.2);
            await runner.SimulateFrames(2);
            AssertThat(GodotObject.IsInstanceValid(tracer)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task HqDestructionDecidesVictoryAndBlocksFurtherOrders()
    {
        await VerifyHqDestructionResultAsync(destroyOrangeHqFirst: true);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task HqDestructionDecidesDefeat()
    {
        await VerifyHqDestructionResultAsync(destroyOrangeHqFirst: false);
    }

    private static async Task VerifyHqDestructionResultAsync(bool destroyOrangeHqFirst)
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = $"HqResultScene_{destroyOrangeHqFirst}" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = arena.MatchController;
            match.InitializeMatch();

            int hqDamagedCount = 0;
            Building? lastDamagedHq = null;
            int matchEndedCount = 0;
            MatchResult recordedResult = MatchResult.None;

            match.HqDamaged += (hq, _) =>
            {
                hqDamagedCount++;
                lastDamagedHq = hq;
            };
            match.MatchEnded += res =>
            {
                matchEndedCount++;
                recordedResult = res;
            };

            // Damage Player HQ -> fires HqDamaged alert event
            match.PlayerHq!.TakeDamage(25);
            AssertThat(hqDamagedCount).IsEqual(1);
            AssertThat(lastDamagedHq).IsEqual(match.PlayerHq);
            AssertThat(match.HasMatchEnded).IsFalse();
            AssertThat(match.Result).IsEqual(MatchResult.None);

            // Destroy first HQ
            Building firstHq = destroyOrangeHqFirst ? match.OrangeHq! : match.PlayerHq;
            Building secondHq = destroyOrangeHqFirst ? match.PlayerHq : match.OrangeHq!;
            MatchResult expected = destroyOrangeHqFirst ? MatchResult.Victory : MatchResult.Defeat;

            firstHq.TakeDamage(firstHq.CurrentHp);
            AssertThat(match.HasMatchEnded).IsTrue();
            AssertThat(match.Result).IsEqual(expected);
            AssertThat(matchEndedCount).IsEqual(1);
            AssertThat(recordedResult).IsEqual(expected);

            // Destroying the other HQ afterwards must NOT change result or fire MatchEnded again
            secondHq.TakeDamage(secondHq.CurrentHp);
            AssertThat(match.Result).IsEqual(expected);
            AssertThat(matchEndedCount).IsEqual(1);

            // Commands and placement must be blocked after match end
            Robot testRobot = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, new Vector3(-20f, 0f, -20f));
            MoveOrderResult moveAfterEnd = RobotCommandService.IssueMoveOrder(testRobot, new Vector3(-15f, 0f, -15f));
            AssertThat(moveAfterEnd.AnyAccepted).IsFalse();

            PlacementValidationResult placeAfterEnd = BuildingPlacementService.ValidatePlacement(SideId.Cyan, BuildingType.Turret, new Vector3(-25f, 0f, -25f), match);
            AssertThat(placeAfterEnd.IsValid).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}

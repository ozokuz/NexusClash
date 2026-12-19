using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Bot;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using static NexusClash.Tests.Systems.Bot.BotTestHarness;

namespace NexusClash.Tests.Systems.Bot;

/// <summary>
/// GdUnit4 port of Unity's Editor/BotVerifier.cs.
/// Verifies opening build order, production bottleneck fixes and destruction recovery,
/// Reserve of 2 + normal/fallback attack wave thresholds, threat priority &amp; local sight,
/// HQ damage recall &amp; rearming interruption, Solo vs LAN enable/disable, and full Solo match pacing.
/// </summary>
[TestSuite]
public sealed class BotTests
{
    private struct MatchPacingReport
    {
        public MatchResult Result;
        public float MatchDurationSeconds;
        public float BotFirstAttackSeconds;
        public float PlayerFirstAttackSeconds;
        public int BotLaunchCount;
        public string Diagnostics;
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task OpeningEconomyTechTreeRecoveryAndFirstAttackWork()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "Bot_OpeningScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = arena.MatchController;
            MatchConfig config = arena.Config;
            BotController bot = arena.BotController;
            match.InitializeMatch();
            bot.SetProcess(false); // Driven deterministically by StepSimulation

            SideState orangeSide = match.GetSide(SideId.Orange);

            // Verify starting Stockpile and opening roster.
            AssertThat(match.GoodsOf(orangeSide.Side).Wood).IsEqual(40);
            AssertThat(match.GoodsOf(orangeSide.Side).Ore).IsEqual(20);
            AssertThat(match.GoodsOf(orangeSide.Side).Crystal).IsEqual(8);
            AssertThat(match.GoodsOf(orangeSide.Side).Metal).IsEqual(0);
            AssertThat(match.GoodsOf(orangeSide.Side).Ammo).IsEqual(24);
            AssertThat(CountLiveRobots(orangeSide, RobotType.Worker)).IsEqual(4);
            AssertThat(CountLiveRobots(orangeSide, RobotType.CombatRobot)).IsEqual(0);

            // Opening ticks should place Wood Station and Ore Station using the Bot's own Stockpile.
            StepSimulation(match, bot, null, 0.25f);
            StepSimulation(match, bot, null, 0.25f);

            AssertThat(CountBuildings(orangeSide, BuildingType.WoodStation)).IsEqual(1);
            AssertThat(CountBuildings(orangeSide, BuildingType.OreStation)).IsEqual(1);
            AssertThat(match.GoodsOf(orangeSide.Side).Wood).IsEqual(0);
            AssertThat(match.GoodsOf(orangeSide.Side).Ore).IsEqual(0);

            // Opening sites must be assigned Workers to build before they can complete.
            bool assignedOpeningBuilder = false;
            for (int i = 0; i < orangeSide.Robots.Count; i++)
            {
                Robot r = orangeSide.Robots[i];
                if (r != null && r.IsAlive && r.Type == RobotType.Worker && r.Worker != null
                    && r.Worker.AssignedConstructionSite != null)
                {
                    assignedOpeningBuilder = true;
                    break;
                }
            }
            AssertThat(assignedOpeningBuilder).IsTrue();

            // Advance until opening tech tree is complete (Wood, Ore, Metal, Crystal, Robot Factory, Munitions Factory).
            bool metalOnline = false;
            bool crystalOnline = false;
            bool robotFactoryOnline = false;
            bool munitionsOnline = false;
            float elapsed = 0.5f;

            for (int step = 0; step < 900 && !munitionsOnline; step++)
            {
                StepSimulation(match, bot, null, 0.25f);
                elapsed += 0.25f;

                if (!metalOnline && CountBuildings(orangeSide, BuildingType.MetalFactory) > 0)
                {
                    metalOnline = true;
                    AssertThat(crystalOnline).IsFalse();
                    AssertThat(robotFactoryOnline).IsFalse();
                    AssertThat(munitionsOnline).IsFalse();
                }

                if (!crystalOnline && CountBuildings(orangeSide, BuildingType.CrystalStation) > 0)
                {
                    crystalOnline = true;
                    AssertThat(metalOnline).IsTrue();
                    AssertThat(robotFactoryOnline).IsFalse();
                    AssertThat(munitionsOnline).IsFalse();
                }

                if (!robotFactoryOnline && CountBuildings(orangeSide, BuildingType.RobotFactory) > 0)
                {
                    robotFactoryOnline = true;
                    AssertThat(metalOnline).IsTrue();
                    AssertThat(crystalOnline).IsTrue();
                    AssertThat(munitionsOnline).IsFalse();
                }

                if (!munitionsOnline)
                {
                    Building? munitions = FindFirstBuilding(orangeSide, BuildingType.MunitionsFactory);
                    if (munitions != null && munitions.IsOperational)
                    {
                        munitionsOnline = true;
                    }
                }
            }

            AssertThat(metalOnline && crystalOnline && robotFactoryOnline && munitionsOnline)
                .OverrideFailureMessage($"Bot failed to complete opening tech tree within {elapsed:0.0}s (stage={bot.OpeningStage}, W={match.GoodsOf(orangeSide.Side).Wood}, O={match.GoodsOf(orangeSide.Side).Ore}, C={match.GoodsOf(orangeSide.Side).Crystal}, M={match.GoodsOf(orangeSide.Side).Metal}, A={match.GoodsOf(orangeSide.Side).Ammo}, workers={DescribeWorkers(orangeSide)}, buildings={DescribeBuildings(orangeSide)}).")
                .IsTrue();

            // Test recovery: destroy the Bot's Metal Factory and Wood Station, verify it replaces both and reassigns Workers.
            int minWoodToRecover = config.GetBuildingCost(BuildingType.WoodStation).Wood;
            for (int step = 0; step < 160 && match.GoodsOf(orangeSide.Side).Wood < minWoodToRecover; step++)
            {
                StepSimulation(match, bot, null, 0.25f);
            }

            Building? metalFactory = FindFirstBuilding(orangeSide, BuildingType.MetalFactory);
            Building? woodStation = FindFirstBuilding(orangeSide, BuildingType.WoodStation);
            AssertThat(metalFactory).IsNotNull();
            AssertThat(woodStation).IsNotNull();

            metalFactory!.DestroyBuilding();
            woodStation!.DestroyBuilding();
            AssertThat(CountBuildings(orangeSide, BuildingType.WoodStation)).IsEqual(0);
            AssertThat(CountBuildings(orangeSide, BuildingType.MetalFactory)).IsEqual(0);

            bool replacedWood = false;
            bool replacedMetal = false;
            for (int step = 0; step < 600 && !(replacedWood && replacedMetal); step++)
            {
                StepSimulation(match, bot, null, 0.25f);
                if (CountBuildings(orangeSide, BuildingType.WoodStation) > 0)
                {
                    replacedWood = true;
                }

                if (CountBuildings(orangeSide, BuildingType.MetalFactory) > 0)
                {
                    replacedMetal = true;
                }
            }

            AssertThat(replacedWood)
                .OverrideFailureMessage($"Bot must replace a destroyed Wood Station (stage={bot.OpeningStage}, W={match.GoodsOf(orangeSide.Side).Wood}, O={match.GoodsOf(orangeSide.Side).Ore}, workers={DescribeWorkers(orangeSide)}, buildings={DescribeBuildings(orangeSide)}).")
                .IsTrue();
            AssertThat(replacedMetal)
                .OverrideFailureMessage($"Bot must replace a destroyed Metal Factory (stage={bot.OpeningStage}, W={match.GoodsOf(orangeSide.Side).Wood}, O={match.GoodsOf(orangeSide.Side).Ore}, workers={DescribeWorkers(orangeSide)}, buildings={DescribeBuildings(orangeSide)}).")
                .IsTrue();

            // Wait for replacement Wood Station to finish and verify at least one Worker is reassigned to it.
            for (int step = 0; step < 120; step++)
            {
                StepSimulation(match, bot, null, 0.25f);
                Building? ws = FindFirstBuilding(orangeSide, BuildingType.WoodStation);
                if (ws != null && ws.IsOperational)
                {
                    break;
                }
            }
            StepSimulation(match, bot, null, 0.25f);

            bool hasWoodWorker = false;
            for (int i = 0; i < orangeSide.Robots.Count; i++)
            {
                Robot r = orangeSide.Robots[i];
                if (r != null && r.IsAlive && r.Type == RobotType.Worker && r.Worker != null
                    && r.Worker.AssignedStation != null && r.Worker.AssignedStation.Type == BuildingType.WoodStation)
                {
                    hasWoodWorker = true;
                    break;
                }
            }
            AssertThat(hasWoodWorker).IsTrue();

            // Continue until the Bot launches its first attack without scripted free Robots or Goods.
            for (int step = 0; step < 1600 && bot.LaunchCount == 0; step++)
            {
                StepSimulation(match, bot, null, 0.25f);
            }

            AssertThat(bot.LaunchCount).IsGreaterEqual(1);
            AssertThat(bot.ReserveRobots.Count).IsEqual(config.BotReserveCount);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task ReserveAndNormalOrFallbackLaunchThresholdsWork()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "Bot_ThresholdsScene" });
        var root = (Node3D)runner.Scene();
        MatchConfig config = new()
        {
            StartingWorkers = 0,
            StartingStockpile = new GoodAmounts(wood: 0, ore: 0, crystal: 0, metal: 0, ammo: 24)
        };
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config);

        try
        {
            MatchController match = arena.MatchController;
            BotController bot = arena.BotController;
            match.InitializeMatch();
            bot.SetProcess(false);

            Vector3 rallyAreaPos = match.OrangeHq!.GlobalPosition + new Vector3(-8f, 0f, -8f);

            // 1 fully loaded Combat robot -> Reserve incomplete, fallback timer NOT started.
            Robot r1 = SpawnLoadedCombatRobot(match, SideId.Orange, rallyAreaPos);
            bot.TickBot(0.25f, match);
            AssertThat(bot.HasFullReserve).IsFalse();
            AssertThat(bot.FallbackTimerRunning).IsFalse();

            // 2nd Combat robot with empty Magazine -> Reserve still incomplete; 3rd fully loaded Robot swaps into Reserve!
            Robot rEmpty = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, rallyAreaPos + new Vector3(4f, 0f, 0f));
            bot.TickBot(0.25f, match);
            AssertThat(bot.HasFullReserve).IsFalse();

            Robot r2 = SpawnLoadedCombatRobot(match, SideId.Orange, rallyAreaPos + new Vector3(2f, 0f, 0f));
            bot.TickBot(0.25f, match);
            AssertThat(bot.HasFullReserve).IsTrue();
            AssertThat(bot.FallbackTimerRunning).IsTrue();
            AssertThat(bot.LaunchCount).IsEqual(0);
            rEmpty.TakeDamage(999);

            // Add 3 extra fully loaded Combat robots (below normal threshold 4, before 180s fallback).
            Robot a1 = SpawnLoadedCombatRobot(match, SideId.Orange, rallyAreaPos + new Vector3(-2f, 0f, 0f));
            Robot a2 = SpawnLoadedCombatRobot(match, SideId.Orange, rallyAreaPos + new Vector3(-2f, 0f, -2f));
            Robot a3 = SpawnLoadedCombatRobot(match, SideId.Orange, rallyAreaPos + new Vector3(0f, 0f, -2f));
            bot.TickBot(10f, match);
            AssertThat(bot.LaunchCount).IsEqual(0);

            // Add 4th extra fully loaded Combat robot -> normal launch of 4 while retaining 2 Reserve!
            Robot a4 = SpawnLoadedCombatRobot(match, SideId.Orange, rallyAreaPos + new Vector3(2f, 0f, -2f));
            bot.TickBot(0.25f, match);
            AssertThat(bot.LaunchCount).IsEqual(1);
            AssertThat(bot.AttackGroup.Count).IsEqual(4);
            AssertThat(bot.ReserveRobots.Count).IsEqual(2);
            AssertThat(bot.FallbackTimerRunning).IsTrue();
            AssertThat(bot.FallbackTimerElapsed).IsEqualApprox(0f, 0.001f);

            // Keep 1 attacker alive from wave 1 while spawning 2 new ready attackers to verify wave 2 fallback launch is not blocked by wave 1 survivors.
            a2.TakeDamage(999);
            a3.TakeDamage(999);
            a4.TakeDamage(999);

            Robot f1 = SpawnLoadedCombatRobot(match, SideId.Orange, rallyAreaPos + new Vector3(-3f, 0f, 0f));
            Robot f2 = SpawnLoadedCombatRobot(match, SideId.Orange, rallyAreaPos + new Vector3(-3f, 0f, -2f));

            // 179s elapsed -> still below 180s fallback wait.
            bot.TickBot(179f, match);
            AssertThat(bot.LaunchCount).IsEqual(1);

            // +2s (181s >= 180s) -> fallback launch of 2 while retaining 2 Reserve (even with wave 1 survivor a1 still active)!
            bot.TickBot(2f, match);
            AssertThat(bot.LaunchCount).IsEqual(2);
            AssertThat(bot.AttackGroup.Count).IsEqual(3);
            AssertThat(bot.ReserveRobots.Count).IsEqual(2);
            AssertThat(bot.FallbackTimerRunning).IsTrue();
            AssertThat(bot.FallbackTimerElapsed).IsEqualApprox(0f, 0.001f);
            AssertThat(r1.IsAlive && r2.IsAlive && a1.IsAlive && f1.IsAlive && f2.IsAlive).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task ThreatPrioritiesLocalSightDefenseAndRearmRecallWork()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "Bot_CombatRecallScene" });
        var root = (Node3D)runner.Scene();
        MatchConfig config = new()
        {
            StartingWorkers = 0,
            StartingStockpile = new GoodAmounts(wood: 0, ore: 0, crystal: 0, metal: 0, ammo: 24)
        };
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, config);

        try
        {
            MatchController match = arena.MatchController;
            BotController bot = arena.BotController;
            FogOfWarSystem fog = arena.FogOfWar;
            match.InitializeMatch();
            bot.SetProcess(false);

            // Create operational Orange Munitions Factory so rearming is valid.
            CreateOperationalBuilding(arena.BuildingsRoot, "OrangeMunitions", SideId.Orange, BuildingType.MunitionsFactory, new Vector3(38f, 0f, 44f), config, match);

            // Spawn 2 Reserve near Orange HQ + 4 Attackers near center.
            Robot res1 = SpawnLoadedCombatRobot(match, SideId.Orange, new Vector3(40f, 0f, 40f));
            Robot res2 = SpawnLoadedCombatRobot(match, SideId.Orange, new Vector3(42f, 0f, 38f));
            bot.TickBot(0.25f, match);

            Robot atk1 = SpawnLoadedCombatRobot(match, SideId.Orange, new Vector3(0f, 0f, 0f));
            Robot atk2 = SpawnLoadedCombatRobot(match, SideId.Orange, new Vector3(2f, 0f, 0f));
            Robot atk3 = SpawnLoadedCombatRobot(match, SideId.Orange, new Vector3(0f, 0f, 2f));
            Robot atk4 = SpawnLoadedCombatRobot(match, SideId.Orange, new Vector3(2f, 0f, 2f));
            fog.RefreshVisibility();
            bot.TickBot(0.25f, match);

            AssertThat(bot.LaunchCount).IsEqual(1);
            AssertThat(bot.AttackGroup.Count).IsEqual(4);
            AssertAttackMovingTo(atk1, match.PlayerHq!);

            // Hidden player Combat robot far outside Orange sight -> attackers must still target Player HQ.
            Robot hiddenPlayerCombat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, new Vector3(-30f, 0f, 20f));
            fog.RefreshVisibility();
            bot.TickBot(0.25f, match);
            AssertAttackMovingTo(atk1, match.PlayerHq!);

            // Visible player Resource Station along route -> redirects attackers ahead of Player HQ!
            Building routeStation = CreateOperationalBuilding(arena.BuildingsRoot, "PlayerMidStation", SideId.Cyan, BuildingType.WoodStation, new Vector3(-6f, 0f, -4f), config, match);
            fog.RefreshVisibility();
            bot.TickBot(0.25f, match);
            AssertAttackMovingTo(atk1, routeStation);

            // Visible player Combat robot threatening group -> redirects attackers ahead of Resource Station!
            Robot localThreat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, new Vector3(-4f, 0f, 4f));
            fog.RefreshVisibility();
            bot.TickBot(0.25f, match);
            AssertAttackMovingTo(atk1, localThreat);

            // Remove local threat & route station so attackers resume Player HQ.
            localThreat.TakeDamage(999);
            routeStation.DestroyBuilding();
            fog.RefreshVisibility();
            bot.TickBot(0.25f, match);
            AssertAttackMovingTo(atk1, match.PlayerHq!);

            // Visible enemy near Orange HQ WITHOUT HQ damage -> Reserve responds first, attack group NOT recalled!
            Robot hqRaider = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, new Vector3(36f, 0f, 36f));
            fog.RefreshVisibility();
            bot.TickBot(0.25f, match);
            AssertThat(res1.Combat!.ExplicitTarget).IsEqual(hqRaider);
            AssertThat(res2.Combat!.ExplicitTarget).IsEqual(hqRaider);
            AssertThat(bot.AttackGroup.Count).IsEqual(4);
            AssertThat(bot.IsHqRecallActive).IsFalse();
            AssertAttackMovingTo(atk1, match.PlayerHq!);

            // Put atk1 into Rearming state and verify routine Bot tick preserves rearming!
            atk1.Combat!.SetAmmoForTesting(0);
            AssertThat(atk1.Combat.TryBeginRearm(match)).IsTrue();
            AssertThat(atk1.Combat.State).IsEqual(CombatRobotState.Rearming);

            bot.TickBot(0.25f, match);
            AssertThat(atk1.Combat.State).IsEqual(CombatRobotState.Rearming);

            // Now damage Orange HQ -> MUST recall attack group AND interrupt atk1's rearming via shared new-order rule!
            match.OrangeHq!.TakeDamage(20);
            AssertThat(bot.IsHqRecallActive).IsTrue();
            AssertThat(bot.AttackGroup.Count).IsEqual(0);
            AssertThat(atk1.Combat.State).IsNotEqual(CombatRobotState.Rearming);

            // Clear the HQ threat and advance past grace period -> recall clears, surviving robots must regroup near HQ & rearm before another launch.
            hqRaider.TakeDamage(999);
            fog.RefreshVisibility();
            bot.TickBot(4f, match);
            AssertThat(bot.IsHqRecallActive).IsFalse();
            AssertThat(bot.IsAwaitingRegroup).IsTrue();
            AssertThat(bot.LaunchCount).IsEqual(1);
            AssertThat(atk1.Combat.State == CombatRobotState.Rearming || atk1.Combat.State == CombatRobotState.WaitingForAmmo).IsTrue();
            AssertThat(hiddenPlayerCombat.IsAlive).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    /// <summary>The wave <paramref name="attacker"/> is in is Attack-moving on <paramref name="target"/>.</summary>
    private static void AssertAttackMovingTo(Robot attacker, Node3D target)
    {
        AssertThat(attacker.Combat!.State).IsEqual(CombatRobotState.AttackMoving);
        Vector3 offset = attacker.Combat.AttackMovePoint - target.GlobalPosition;
        offset.Y = 0f;
        AssertThat(offset.Length())
            .OverrideFailureMessage($"{attacker.Name} Attack-moves to {attacker.Combat.AttackMovePoint}, not to {target.Name} at {target.GlobalPosition}")
            .IsLessEqual(6f);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task BotCanBeDisabledForLanMatches()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "Bot_LanDisableScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = arena.MatchController;
            BotController bot = arena.BotController;

            match.SetBotEnabled(false);
            match.InitializeMatch();

            AssertThat(bot.BotEnabled).IsFalse();
            AssertThat(bot.IsProcessing()).IsFalse();

            // Even if ticked manually or HQ takes damage, a disabled Bot must not act.
            bot.TickBot(0.25f, match);
            match.OrangeHq!.TakeDamage(10);

            SideState orangeSide = match.GetSide(SideId.Orange);
            AssertThat(match.GoodsOf(orangeSide.Side).Wood).IsEqual(40);
            AssertThat(match.GoodsOf(orangeSide.Side).Ore).IsEqual(20);
            AssertThat(CountBuildings(orangeSide, BuildingType.WoodStation)).IsEqual(0);
            AssertThat(bot.IsHqRecallActive).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task FullSoloMatchPacingResolvesToHqResult()
    {
        // Match 1: Bot vs passive Player HQ -> verifies uncontested first attack & HQ destruction.
        MatchPacingReport uncontested = await RunFullMatchSimulationAsync(playerHasBot: false, playerStartDelaySeconds: 0f, maxMatchSeconds: 1500f);
        GD.Print($"[NexusClash][Pacing] Uncontested Bot vs Passive Player: Result={uncontested.Result}, FirstAttack={FormatTime(uncontested.BotFirstAttackSeconds)}, MatchDuration={FormatTime(uncontested.MatchDurationSeconds)}, Launches={uncontested.BotLaunchCount}");
        AssertThat(uncontested.Result)
            .OverrideFailureMessage($"Expected Bot to destroy passive Player HQ (Defeat), got {uncontested.Result}. Diag={uncontested.Diagnostics}")
            .IsEqual(MatchResult.Defeat);
        AssertThat(uncontested.BotFirstAttackSeconds).IsGreater(0f);

        // Match 2: Contested match (Bot vs a slightly slower player-side opponent, 60s opening delay)
        // -> avoids symmetric 0-Crystal mirror stalemates while exercising full contested combat & HQ resolution.
        MatchPacingReport contested = await RunFullMatchSimulationAsync(playerHasBot: true, playerStartDelaySeconds: 60f, maxMatchSeconds: 2400f);
        GD.Print($"[NexusClash][Pacing] Contested Match (Bot vs +60s Player-side Bot): Result={contested.Result}, BotFirstAttack={FormatTime(contested.BotFirstAttackSeconds)}, PlayerBotFirstAttack={FormatTime(contested.PlayerFirstAttackSeconds)}, MatchDuration={FormatTime(contested.MatchDurationSeconds)}, Diag={contested.Diagnostics}");
        AssertThat(contested.Result == MatchResult.Victory || contested.Result == MatchResult.Defeat)
            .OverrideFailureMessage($"Contested match must resolve to an HQ destruction result within 40m, got {contested.Result} at {FormatTime(contested.MatchDurationSeconds)} ({contested.Diagnostics}).")
            .IsTrue();
    }

    private static async Task<MatchPacingReport> RunFullMatchSimulationAsync(
        bool playerHasBot,
        float playerStartDelaySeconds,
        float maxMatchSeconds)
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = playerHasBot ? "Bot_Contested" : "Bot_Uncontested" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = arena.MatchController;
            BotController bot = arena.BotController;
            match.InitializeMatch();
            bot.SetProcess(false);

            BotController? playerBot = null;
            if (playerHasBot)
            {
                playerBot = new BotController { Name = "PlayerSideBot" };
                arena.ArenaRoot.AddChild(playerBot);
                playerBot.SetProcess(false);
                playerBot.ConfigureSide(SideId.Cyan, match);
            }

            const float dt = 0.25f;
            int maxSteps = Mathf.CeilToInt(maxMatchSeconds / dt);
            float elapsed = 0f;

            for (int step = 0; step < maxSteps && !match.HasMatchEnded; step++)
            {
                BotController? activePlayerBot = elapsed >= playerStartDelaySeconds ? playerBot : null;
                StepSimulation(match, bot, activePlayerBot, dt);
                elapsed += dt;
            }

            int remainingCrystal = 0;
            for (int i = 0; i < match.Deposits.Count; i++)
            {
                Deposit d = match.Deposits[i];
                if (d != null && GodotObject.IsInstanceValid(d) && d.ResourceType == RawResourceType.Crystal)
                {
                    remainingCrystal += d.RemainingYield;
                }
            }

            SideState orangeSide = match.GetSide(SideId.Orange);
            SideState plSide = match.GetSide(SideId.Cyan);
            string diag = $"OrangeHq={match.OrangeHq?.CurrentHp}, PlHq={match.PlayerHq?.CurrentHp}, RemCrystal={remainingCrystal}, "
                + $"Bot(comb={CountLiveRobots(orangeSide, RobotType.CombatRobot)},res={bot.ReserveRobots.Count},atk={bot.AttackGroup.Count},launches={bot.LaunchCount},recall={bot.IsHqRecallActive},regroup={bot.IsAwaitingRegroup},C={match.GoodsOf(orangeSide.Side).Crystal},M={match.GoodsOf(orangeSide.Side).Metal},A={match.GoodsOf(orangeSide.Side).Ammo}), "
                + $"PL(comb={CountLiveRobots(plSide, RobotType.CombatRobot)},res={(playerBot != null ? playerBot.ReserveRobots.Count : 0)},atk={(playerBot != null ? playerBot.AttackGroup.Count : 0)},launches={(playerBot != null ? playerBot.LaunchCount : 0)},recall={(playerBot != null && playerBot.IsHqRecallActive)},regroup={(playerBot != null && playerBot.IsAwaitingRegroup)},C={match.GoodsOf(plSide.Side).Crystal},M={match.GoodsOf(plSide.Side).Metal},A={match.GoodsOf(plSide.Side).Ammo})";

            return new MatchPacingReport
            {
                Result = match.Result,
                MatchDurationSeconds = elapsed,
                BotFirstAttackSeconds = bot.FirstAttackLaunchSeconds,
                PlayerFirstAttackSeconds = playerBot != null ? playerBot.FirstAttackLaunchSeconds : -1f,
                BotLaunchCount = bot.LaunchCount,
                Diagnostics = diag
            };
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}

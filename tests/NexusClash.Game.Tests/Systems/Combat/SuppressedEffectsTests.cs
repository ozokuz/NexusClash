using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Combat;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Combat;

/// <summary>
/// A Replay seek's fast-forward runs ticks with effects suppressed: they redraw the views but play
/// no tracers, and a seek drops the tracers still showing.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class SuppressedEffectsTests
{
    [TestCase]
    public async Task SuppressedTicksPlayNoTracersAndClearingDropsTheRunningOnes()
    {
        using OpenCountry country = new();
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "SuppressedEffectsScene" });
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, (Node3D)runner.Scene());
        try
        {
            MatchController match = arena.MatchController;
            match.SetBotEnabled(false);
            match.InitializeMatch();
            arena.FogOfWar.ExploreWholeMap();
            arena.FogOfWar.ToggleFullMapReveal();
            Vector3 at = OpenGround.Near(match, Vector3.Zero, 14f);
            Unit shooter = match.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, at);
            Unit target = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot, at + new Vector3(4f, 0f, 0f));
            MatchStaging.SetAmmo(shooter, 24);
            MatchStaging.SetAmmo(target, 24);
            UnitCommandService.IssueAttackOrder(shooter, target, match);

            int spawnedBefore = CombatTracer.SpawnedCount;
            match.EffectsSuppressed = true;
            TestTicks.RunSeconds(match, 3f);
            match.EffectsSuppressed = false;
            AssertThat(target.CurrentHp).IsLess(target.MaxHp);
            AssertThat(CombatTracer.SpawnedCount).IsEqual(spawnedBefore);

            TestTicks.RunSeconds(match, 3f);
            AssertThat(CombatTracer.SpawnedCount).IsGreater(spawnedBefore);

            var running = CombatTracer.Spawn(at + Vector3.Up, at + new Vector3(4f, 1f, 0f), SideId.Cyan, match);
            AssertThat(running).IsNotNull();
            match.ClearRunningEffects();
            AssertThat(running!.IsQueuedForDeletion()).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}

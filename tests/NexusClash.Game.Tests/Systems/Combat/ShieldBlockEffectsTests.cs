using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.Combat;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Combat;

/// <summary>A shot a shield blocked shows as its own effect, a flash of the shield, whether or not the viewer saw the shooter; not as a miss.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ShieldBlockEffectsTests
{
    [TestCase]
    public async Task ABlockedShotFlashesTheShieldAndIsNoMiss()
    {
        using OpenCountry country = new();
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "ShieldBlockScene" });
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
            System.Numerics.Vector3 muzzle = (at + Vector3.Up).ToNumerics();
            System.Numerics.Vector3 aim = (at + new Vector3(4f, 1f, 0f)).ToNumerics();
            int blockedBefore = CombatTracer.BlockedSpawnedCount;
            int missedBefore = CombatTracer.MissedSpawnedCount;

            CombatEffects.Play(match, new ShotFired(0, SideId.Cyan, muzzle, shooter.Id, target.Id, aim, ShotResult.Blocked));
            CombatEffects.Play(new UnseenShot(0, SideId.Orange, aim, target.Id, ShotResult.Blocked));

            AssertThat(CombatTracer.BlockedSpawnedCount).IsEqual(blockedBefore + 2);
            AssertThat(CombatTracer.MissedSpawnedCount).IsEqual(missedBefore);
            int flashes = 0;
            foreach (Node tracer in match.GetTree().GetNodesInGroup("combat_tracers"))
            {
                flashes += tracer is CombatTracer { Result: ShotResult.Blocked } && tracer.FindChild("ShieldFlash", owned: false) != null ? 1 : 0;
            }

            AssertThat(flashes).IsEqual(2);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(arena.ArenaRoot);
        }
    }
}

using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Combat;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Authoritative LAN High-ground visibility and uphill miss replication (#107):
/// Host filters Guest snapshots using High-ground Sight and timed reveal on fire,
/// Guest honours Host-authoritative enemy proxies in world and on Minimap, and
/// uphill misses replicate with miss feedback.
/// </summary>
[TestSuite]
public sealed class LanHighGroundTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task HostFiltersHighGroundSnapshotsAndGuestHonorsAuthoritativeRevealAndMisses()
    {
        ISceneRunner hostRunner = ISceneRunner.Load(new Node3D { Name = "LanHighGroundHostScene" });
        Node3D hostRoot = new() { Name = "HostRoot" };
        hostRunner.Scene().AddChild(hostRoot);

        ISceneRunner? guestRunner = null;
        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp: true);
            // The match reads its rules from the rules Resource, so tune a copy of it.
            var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
            rules.HighGroundRevealSeconds = 2f;
            rules.UphillMissChance = 1f;
            var hostConfig = MatchConfig.FromRules(rules);

            LanSession session = LanSession.From(null)!;
            session.ConfigureModeForTesting(MatchMode.LanHost, LanSessionPhase.Playing);

            ArenaBuildResult hostArena = await NavTestHelper.BuildArenaAndSyncAsync(hostRunner, hostRoot, hostConfig, map);
            MatchController hostMatch = hostArena.MatchController;
            hostMatch.InitializeMatch();
            hostMatch.LanSync!.Initialize(hostMatch, session);
            await hostRunner.SimulateFrames(1);

            FogOfWarSystem hostFog = hostMatch.FogOfWar!;
            LanMatchSync hostSync = hostMatch.LanSync!;

            // Guest Combat robot on low ground, Host Combat robot on High ground across the Cliff.
            Robot guestLow = hostMatch.SpawnRobot(SideId.Orange, RobotType.CombatRobot, map.Terrain.OnGround(new Vector3(-3f, 0f, 20f).ToNumerics()).ToGodot());
            guestLow.Combat!.SetAmmoForTesting(10);
            Robot hostHigh = hostMatch.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, map.Terrain.OnGround(new Vector3(3f, 0f, 20f).ToNumerics()).ToGodot());
            hostHigh.Combat!.SetAmmoForTesting(10);
            int hostHighNetId = hostHigh.NetId;

            hostFog.RefreshVisibility();
            byte[] snapHidden = LanTestHelper.SerializeGuestSnapshot(hostSync);

            // Host high-ground unit fires down at Guest low-ground unit -> revealed to Guest.
            AssertThat(hostHigh.Combat.TryIssueAttackOrder(guestLow, out _, hostMatch)).IsTrue();
            hostHigh.Combat.TickCombat(0.1f, hostMatch);
            AssertThat(hostFog.IsEntityVisibleTo(SideId.Orange, hostHigh)).IsTrue();
            AssertThat(hostSync.CombatShotsSentToGuest).IsGreater(0);
            AssertThat(hostSync.LastSentShotStart.DistanceTo(hostSync.LastSentShotEnd)).IsGreater(1f);
            byte[] snapRevealed = LanTestHelper.SerializeGuestSnapshot(hostSync);

            // Guest low-ground unit returns fire up the Cliff while Host unit is revealed -> guaranteed miss (UphillMissChance = 1).
            int hostHpBefore = hostHigh.CurrentHp;
            AssertThat(guestLow.Combat.TryIssueAttackOrder(hostHigh, out _, hostMatch)).IsTrue();
            guestLow.Combat.TickCombat(0.1f, hostMatch);
            AssertThat(hostHigh.CurrentHp).IsEqual(hostHpBefore);
            AssertThat(hostSync.LastSentShotMissed).IsTrue();
            Vector3 missStart = hostSync.LastSentShotStart;
            Vector3 missEnd = hostSync.LastSentShotEnd;

            // Reveal expires after tuned duration -> Host unit disappears from Guest snapshot.
            hostFog.TickFog(2.1f);
            AssertThat(hostFog.IsEntityVisibleTo(SideId.Orange, hostHigh)).IsFalse();
            byte[] snapExpired = LanTestHelper.SerializeGuestSnapshot(hostSync);

            hostRunner.Scene().QueueFree();
            await hostRunner.SimulateFrames(1);

            // Phase B: Guest replays the snapshots on the same generated Map.
            guestRunner = ISceneRunner.Load(new Node3D { Name = "LanHighGroundGuestScene" });
            Node3D guestRoot = new() { Name = "GuestRoot" };
            guestRunner.Scene().AddChild(guestRoot);

            session.ConfigureModeForTesting(MatchMode.LanGuest, LanSessionPhase.Playing);
            ArenaBuildResult guestArena = await NavTestHelper.BuildArenaAndSyncAsync(guestRunner, guestRoot, MatchConfig.LoadDefault(), map);
            MatchController guestMatch = guestArena.MatchController;
            guestMatch.InitializeMatch();
            guestMatch.LanSync!.Initialize(guestMatch, session);
            await guestRunner.SimulateFrames(1);

            LanMatchSync guestSync = guestMatch.LanSync!;
            Control minimapPanel = GD.Load<PackedScene>("res://Game/Ui/Hud/Minimap/minimap.tscn").Instantiate<Control>();
            guestRoot.AddChild(minimapPanel);
            MinimapView guestMinimap = minimapPanel.GetNode<MinimapView>("Content/Markers");

            // 1. Before fire: Host high-ground unit is absent on Guest.
            LanTestHelper.ApplySerializedSnapshot(guestSync, snapHidden);
            guestMinimap.RefreshNow(guestMatch);
            AssertThat(LanTestHelper.ContainsId(guestSync.LastReceivedEnemyRobotNetIds, hostHighNetId)).IsFalse();
            AssertThat(guestMatch.TryGetRobotByNetId(hostHighNetId, out _)).IsFalse();

            // 2. While revealed: Guest receives and renders Host high-ground unit in world and on Minimap.
            LanTestHelper.ApplySerializedSnapshot(guestSync, snapRevealed);
            guestMinimap.RefreshNow(guestMatch);
            AssertThat(LanTestHelper.ContainsId(guestSync.LastReceivedEnemyRobotNetIds, hostHighNetId)).IsTrue();
            AssertThat(guestMatch.TryGetRobotByNetId(hostHighNetId, out Robot? hostHighProxy)).IsTrue();
            AssertThat(hostHighProxy!.IsVisibleToPlayer).IsTrue();
            AssertThat(guestMinimap.IsEntityVisibleOnMinimap(hostHighProxy)).IsTrue();

            // 3. Uphill miss shot event replicates miss feedback on Guest.
            CombatTracer.ResetDiagnosticsForTesting();
            using (LanPacketWriter writer = new(48))
            {
                LanMessages.WriteCombatShotEvent(writer, missStart, missEnd, SideId.Orange, isMiss: true);
                LanPacketReader reader = new(writer.ToArray());
                LanMessages.ReadCombatShotEvent(reader, out Vector3 rxStart, out Vector3 rxEnd, out SideId rxSide, out bool rxMiss);
                guestSync.ApplyCombatShotEventOnGuest(rxStart, rxEnd, rxSide, rxMiss);
            }

            AssertThat(guestSync.LastReceivedShotMissed).IsTrue();
            AssertThat(CombatTracer.MissedSpawnedCount).IsEqual(1);

            // 4. After reveal expires: Host high-ground unit is despawned on Guest.
            LanTestHelper.ApplySerializedSnapshot(guestSync, snapExpired);
            guestMinimap.RefreshNow(guestMatch);
            AssertThat(LanTestHelper.ContainsId(guestSync.LastReceivedEnemyRobotNetIds, hostHighNetId)).IsFalse();
            AssertThat(guestMatch.TryGetRobotByNetId(hostHighNetId, out _)).IsFalse();
        }
        finally
        {
            var session = LanSession.From(null);
            if (session != null && GodotObject.IsInstanceValid(session))
            {
                session.ShutdownSession(silent: true);
            }

            if (GodotObject.IsInstanceValid(hostRunner.Scene()))
            {
                hostRunner.Scene().QueueFree();
            }

            if (guestRunner != null && GodotObject.IsInstanceValid(guestRunner.Scene()))
            {
                guestRunner.Scene().QueueFree();
            }
        }
    }
}

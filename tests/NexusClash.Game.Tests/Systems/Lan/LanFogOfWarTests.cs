using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Fog;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Port of Unity's LanFogOfWarVerifier:
/// - Host (Cyan) and Guest (Orange) side-specific Current sight and Exploration
/// - Opening enemy Units and Buildings appear/disappear on scout -> retreat -> return
/// - Guest stops receiving out-of-sight enemy live state in StateSnapshot payloads
/// - Explored terrain and discovered Deposits remain known under dimmed fog on both sides
/// - Minimap follows the exact same visibility rules as the arena for both Host and Guest
/// - Solo debug controls (ExploreWholeMap, ToggleFullMapReveal, F3 debug menu) disabled in LAN
/// </summary>
[TestSuite]
public sealed class LanFogOfWarTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void HostSideScoutingDepositPersistenceAndMinimapParity()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController match = nav.Arena!.MatchController;
            FogOfWarSystem fog = match.FogOfWar!;
            MinimapView minimap = nav.Hud!.Minimap;

            AssertThat(fog.IsInitialized).IsTrue();
            AssertThat(match.LocalSide).IsEqual(SideId.Cyan);
            AssertThat(fog.CanSideTargetEntity(SideId.Orange, match.PlayerHq)).IsFalse();

            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            Unit hostScout = match.GetUnits(SideId.Cyan)[0];
            // The Host draws a Unit only while its Team sees it: the Guest's worker by id.
            EntityId guestWorker = TestUnits.Of(match, SideId.Orange)[0].Id;
            Building? guestHq = match.OrangeHq;
            Deposit? targetDeposit = LanTestHelper.FindDepositOutsideSideSight(match, fog, SideId.Cyan);
            AssertThat(targetDeposit).IsNotNull();

            Vector3 depositPos = targetDeposit!.GlobalPosition;
            Vector3 scoutOrigin = hostScout.GlobalPosition;

            // Opening: hidden on arena and minimap
            AssertThat(match.TryGetUnit(guestWorker, out _)).IsFalse();
            AssertThat(guestHq!.IsVisibleToPlayer).IsFalse();
            AssertThat(minimap.IsEntityVisibleOnMinimap(guestHq)).IsFalse();
            AssertThat(fog.GetPlayerVisibilityAt(depositPos)).IsEqual(VisibilityState.Unexplored);
            AssertThat(minimap.GetTerrainVisibilityAt(depositPos)).IsEqual(VisibilityState.Unexplored);
            AssertThat(targetDeposit.IsRenderedForPlayer).IsFalse();
            AssertThat(minimap.IsDepositVisibleOnMinimap(targetDeposit)).IsFalse();

            // Phase 1: Scout deposit
            LanTestHelper.WarpUnit(hostScout, depositPos + new Vector3(-3f, 0f, 0f));
            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            AssertThat(fog.GetPlayerVisibilityAt(depositPos)).IsEqual(VisibilityState.Visible);
            AssertThat(minimap.GetTerrainVisibilityAt(depositPos)).IsEqual(VisibilityState.Visible);
            AssertThat(targetDeposit.IsRenderedForPlayer).IsTrue();
            AssertThat(minimap.IsDepositVisibleOnMinimap(targetDeposit)).IsTrue();
            AssertThat(minimap.IsDepositDimmedOnMinimap(targetDeposit)).IsFalse();

            // Scout Guest HQ and Worker
            Vector3 nearGuestHq = guestHq.GlobalPosition + new Vector3(-4f, 0f, -4f);
            LanTestHelper.WarpUnit(hostScout, nearGuestHq);
            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            AssertThat(guestHq.IsVisibleToPlayer).IsTrue();
            AssertThat(minimap.IsEntityVisibleOnMinimap(guestHq)).IsTrue();
            AssertThat(match.TryGetUnit(guestWorker, out Unit? seenWorker)).IsTrue();
            AssertThat(seenWorker!.IsVisibleToPlayer).IsTrue();
            AssertThat(minimap.IsEntityVisibleOnMinimap(seenWorker)).IsTrue();

            // Phase 2: Retreat -> enemies disappear, deposit stays Explored & dimmed
            LanTestHelper.WarpUnit(hostScout, scoutOrigin);
            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            AssertThat(guestHq.IsVisibleToPlayer).IsFalse();
            AssertThat(minimap.IsEntityVisibleOnMinimap(guestHq)).IsFalse();
            AssertThat(match.TryGetUnit(guestWorker, out _)).IsFalse();
            AssertThat(fog.GetPlayerVisibilityAt(depositPos)).IsEqual(VisibilityState.Explored);
            AssertThat(minimap.GetTerrainVisibilityAt(depositPos)).IsEqual(VisibilityState.Explored);
            AssertThat(targetDeposit.PlayerVisibility).IsEqual(VisibilityState.Explored);
            AssertThat(targetDeposit.IsRenderedForPlayer).IsTrue();
            AssertThat(minimap.IsDepositVisibleOnMinimap(targetDeposit)).IsTrue();
            AssertThat(minimap.IsDepositDimmedOnMinimap(targetDeposit)).IsTrue();

            // Phase 3: Return -> enemies reappear
            LanTestHelper.WarpUnit(hostScout, nearGuestHq);
            fog.RefreshVisibility();
            minimap.RefreshNow(match);

            AssertThat(guestHq.IsVisibleToPlayer).IsTrue();
            AssertThat(minimap.IsEntityVisibleOnMinimap(guestHq)).IsTrue();
            AssertThat(match.TryGetUnit(guestWorker, out Unit? returnedWorker)).IsTrue();
            AssertThat(returnedWorker!.IsVisibleToPlayer).IsTrue();
            AssertThat(minimap.IsEntityVisibleOnMinimap(returnedWorker)).IsTrue();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GuestSnapshotFilteringScoutingRetreatAndReturn()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            // Phase A: Host builds wire snapshots
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            LanMatchSync hostSync = hostMatch.LanSync!;
            FogOfWarSystem hostFog = hostMatch.FogOfWar!;

            EntityId guestScout = TestUnits.Of(hostMatch, SideId.Orange)[0].Id;
            Unit hostWorker = hostMatch.GetUnits(SideId.Cyan)[0];
            Building? hostHq = hostMatch.PlayerHq;
            Deposit? guestTargetDeposit = LanTestHelper.FindDepositOutsideSideSight(hostMatch, hostFog, SideId.Orange);
            AssertThat(guestTargetDeposit).IsNotNull();

            Vector3 guestOrigin = TestUnits.PositionOf(hostMatch, guestScout);
            Vector3 depositPos = guestTargetDeposit!.GlobalPosition;
            Vector3 nearHostHq = hostHq!.GlobalPosition + new Vector3(4f, 0f, 4f);
            EntityId hostWorkerId = hostWorker.Id;
            EntityId hostHqId = hostHq.Id;
            EntityId targetDepositId = guestTargetDeposit.Id;
            Transform3D drawnByHost = guestTargetDeposit.GetNode<Node3D>("Visuals/Prop").Transform;

            hostFog.RefreshVisibility();
            byte[] snapOpening = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.WarpUnit(hostMatch, guestScout, depositPos + new Vector3(3f, 0f, 0f));
            hostFog.RefreshVisibility();
            byte[] snapScoutDeposit = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.WarpUnit(hostMatch, guestScout, nearHostHq);
            hostFog.RefreshVisibility();
            byte[] snapScoutEnemies = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.WarpUnit(hostMatch, guestScout, guestOrigin);
            // Out of its HQ's heal range so the hit still shows on the return. A LAN match takes no
            // debug orders, so staging's Orange shooters stay: they go home too, so Orange sees it no more.
            LanTestHelper.WarpUnit(hostWorker, hostHq.GlobalPosition + new Vector3(12f, 0f, 8f));
            Vector3 shootersHome = guestOrigin + new Vector3(3f, 0f, 0f);
            foreach (EntityId shooter in MatchStaging.Damage(hostWorker, 20))
            {
                LanTestHelper.WarpUnit(hostMatch, shooter, shootersHome);
            }

            hostFog.RefreshVisibility();
            byte[] snapRetreat = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.WarpUnit(hostMatch, guestScout, nearHostHq);
            hostFog.RefreshVisibility();
            byte[] snapReturn = LanTestHelper.SerializeGuestSnapshot(hostSync);
            int mutatedHp = hostMatch.Simulation!.GetUnit(hostWorker.Id).Hp;
            AssertThat(mutatedHp).IsLess(hostWorker.MaxHp);

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            // Phase B: Guest replays wire snapshots
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanMatchSync guestSync = guestMatch.LanSync!;
            FogOfWarSystem guestFog = guestMatch.FogOfWar!;
            MinimapView guestMinimap = guestNav.Hud!.Minimap;

            LanTestHelper.ApplySerializedSnapshot(guestSync, snapOpening);
            guestMinimap.RefreshNow(guestMatch);
            AssertThat(guestSync.LastReceivedEnemyUnitCount).IsEqual(0);
            AssertThat(guestSync.LastReceivedEnemyBuildingCount).IsEqual(0);
            AssertThat(LanTestHelper.ContainsId(guestSync.LastReceivedDepositIds, targetDepositId)).IsFalse();
            AssertThat(guestMatch.PlayerHq!.Visible).IsFalse();
            AssertThat(guestMinimap.IsEntityVisibleOnMinimap(guestMatch.PlayerHq)).IsFalse();

            LanTestHelper.ApplySerializedSnapshot(guestSync, snapScoutDeposit);
            guestMinimap.RefreshNow(guestMatch);
            AssertThat(LanTestHelper.ContainsId(guestSync.LastReceivedDepositIds, targetDepositId)).IsTrue();
            AssertThat(guestMatch.TryGetDeposit(targetDepositId, out Deposit? guestDepositProxy)).IsTrue();
            AssertThat(guestDepositProxy!.PlayerVisibility).IsEqual(VisibilityState.Visible);
            AssertThat(guestDepositProxy.GetNode<Node3D>("Visuals/Prop").Transform.IsEqualApprox(drawnByHost)).IsTrue();
            AssertThat(guestMinimap.IsDepositVisibleOnMinimap(guestDepositProxy)).IsTrue();
            AssertThat(guestMinimap.IsDepositDimmedOnMinimap(guestDepositProxy)).IsFalse();

            LanTestHelper.ApplySerializedSnapshot(guestSync, snapScoutEnemies);
            guestMinimap.RefreshNow(guestMatch);
            AssertThat(LanTestHelper.ContainsId(guestSync.LastReceivedEnemyUnitIds, hostWorkerId)).IsTrue();
            AssertThat(LanTestHelper.ContainsId(guestSync.LastReceivedEnemyBuildingIds, hostHqId)).IsTrue();
            AssertThat(guestMatch.TryGetUnit(hostWorkerId, out Unit? hostWorkerProxy)).IsTrue();
            AssertThat(hostWorkerProxy!.IsVisibleToPlayer).IsTrue();
            AssertThat(guestMatch.PlayerHq.Visible).IsTrue();
            AssertThat(guestMinimap.IsEntityVisibleOnMinimap(guestMatch.PlayerHq)).IsTrue();
            AssertThat(guestMinimap.IsDepositDimmedOnMinimap(guestDepositProxy)).IsTrue();

            // Retreat: enemy proxies despawn/hide, deposit persists
            LanTestHelper.ApplySerializedSnapshot(guestSync, snapRetreat);
            guestMinimap.RefreshNow(guestMatch);
            AssertThat(guestSync.LastReceivedEnemyUnitCount).IsEqual(0);
            AssertThat(guestSync.LastReceivedEnemyBuildingCount).IsEqual(0);
            AssertThat(guestMatch.TryGetUnit(hostWorkerId, out _)).IsFalse();
            AssertThat(guestMatch.PlayerHq.Visible).IsFalse();
            AssertThat(LanTestHelper.ContainsId(guestSync.LastReceivedDepositIds, targetDepositId)).IsTrue();

            // Return: enemy reappears with updated HP
            LanTestHelper.ApplySerializedSnapshot(guestSync, snapReturn);
            guestMinimap.RefreshNow(guestMatch);
            AssertThat(guestMatch.TryGetUnit(hostWorkerId, out Unit? returnedProxy)).IsTrue();
            AssertThat(returnedProxy!.CurrentHp).IsEqual(mutatedHp);
            AssertThat(guestMatch.PlayerHq.Visible).IsTrue();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void DebugControlsDisabledInLanAndWorkingInSolo()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot lanNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            FogOfWarSystem lanFog = lanNav.Arena!.MatchController.FogOfWar!;
            MatchFlowController? lanFlow = lanNav.MatchFlow;

            lanFlow!.ToggleDebugMenu();
            AssertThat(lanFlow.IsDebugMenuOpen).IsFalse();

            lanFog.ToggleFullMapReveal();
            AssertThat(lanFog.IsFullMapRevealEnabled).IsFalse();

            Vector3 farCorner = new(34f, 0f, 34f);
            lanFog.ExploreWholeMap();
            AssertThat(lanFog.GetPlayerVisibilityAt(farCorner)).IsEqual(VisibilityState.Unexplored);

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot soloNav = UiTestHelper.CreateMatchScene(out hostRoot);
            FogOfWarSystem soloFog = soloNav.Arena!.MatchController.FogOfWar!;
            MatchFlowController? soloFlow = soloNav.MatchFlow;

            soloFlow!.ToggleDebugMenu();
            AssertThat(soloFlow.IsDebugMenuOpen).IsTrue();
            soloFlow.ToggleDebugMenu();
            AssertThat(soloFlow.IsDebugMenuOpen).IsFalse();

            soloFog.ToggleFullMapReveal();
            AssertThat(soloFog.IsFullMapRevealEnabled).IsTrue();
            soloFog.ToggleFullMapReveal();
            AssertThat(soloFog.IsFullMapRevealEnabled).IsFalse();

            soloFog.ExploreWholeMap();
            AssertThat(soloFog.GetPlayerVisibilityAt(farCorner)).IsNotEqual(VisibilityState.Unexplored);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void TheSceneHqDrawsTheHostsStartingHqWhateverIdTheHostGaveIt()
    {
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            Building sceneHq = guestMatch.PlayerHq!;

            Building drawn = guestMatch.GuestViews.ShowBuilding(TestViews.Building(
                77, sceneHq.Side, BuildingIds.Hq, sceneHq.GlobalPosition, 800, 800));

            AssertThat(drawn).IsSame(sceneHq);
            AssertThat(sceneHq.Id.Value).IsEqual(77);

            guestMatch.GuestViews.HideBuilding(new EntityId(77));
            AssertThat(sceneHq.IsQueuedForDeletion()).IsFalse();
            AssertThat(sceneHq.Visible).IsFalse();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }
}

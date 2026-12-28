using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.TopStrip;
using NexusClash.Ui.Hud;
using NexusClash.Ui.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>
/// GdUnit4 port of Unity's RefusedActionFeedbackVerifier: rate-limited Error (0.3s)
/// and Alert (10s) audio cues, cursor box flash + clamping, notice line refresh/expiry,
/// Combat unit notes, and HQ under attack alert chime.
/// </summary>
[TestSuite]
public sealed class RefusedActionFeedbackTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void ErrorAndAlertCuesRespectRateLimits()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            NexusClashAudio audio = nav.Audio!;
            float fakeNow = 100f;
            audio.Clock = () => fakeNow;
            audio.ResetPlayCounts();

            AudioStream? error = audio.GetClip(AudioCue.Error);
            AudioStream? alert = audio.GetClip(AudioCue.Alert);
            AudioTestHelper.AssertPlayable(error);
            AudioTestHelper.AssertPlayable(alert);
            AssertThat(error).IsNotEqual(alert);

            NexusClashAudio.PlayCue(nav, AudioCue.Error);
            AssertThat(audio.GetPlayCount(AudioCue.Error)).IsEqual(1);
            fakeNow += 0.2f;
            NexusClashAudio.PlayCue(nav, AudioCue.Error);
            AssertThat(audio.GetPlayCount(AudioCue.Error)).IsEqual(1);
            fakeNow += 0.15f;
            NexusClashAudio.PlayCue(nav, AudioCue.Error);
            AssertThat(audio.GetPlayCount(AudioCue.Error)).IsEqual(2);

            NexusClashAudio.PlayCue(nav, AudioCue.Alert);
            AssertThat(audio.GetPlayCount(AudioCue.Alert)).IsEqual(1);
            fakeNow += 9.5f;
            NexusClashAudio.PlayCue(nav, AudioCue.Alert);
            AssertThat(audio.GetPlayCount(AudioCue.Alert)).IsEqual(1);
            fakeNow += 0.6f;
            NexusClashAudio.PlayCue(nav, AudioCue.Alert);
            AssertThat(audio.GetPlayCount(AudioCue.Alert)).IsEqual(2);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RefusedPlacementNoticeLineAndHqAlertWorkAsSpecified()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        try
        {
            MatchController match = nav.Arena!.MatchController;
            ArenaHudController hud = nav.Hud!;
            NexusClashAudio audio = nav.Audio!;
            BuildingPlacementController placement = nav.Arena!.PlacementController;

            float fakeNow = 100f;
            audio.Clock = () => fakeNow;
            audio.ResetPlayCounts();

            // Refused placement flashes cursor box and plays Error (not notice line)
            match.TrySpendGoods(SideId.Cyan, match.GoodsOf(SideId.Cyan));
            GoodAmounts cost = match.Config!.GetBuildingCost(BuildingIds.WoodStation);
            match.AddGoods(SideId.Cyan, ShippedGoods.Ore, cost.Ore);
            Vector3 spot = UiTestHelper.FindSpot(match, BuildingIds.WoodStation, Vector3.Zero);
            Vector2 pointer = new(400f, 300f);

            placement.BeginPlacement(BuildingIds.WoodStation);
            AssertThat(placement.TryConfirmPlacementAt(spot, pointer)).IsFalse();
            AssertThat(audio.GetPlayCount(AudioCue.Error)).IsEqual(1);
            AssertThat(hud.CursorMessage.IsVisible).IsTrue();
            AssertThat(hud.CursorMessage.Message).IsEqual($"Need {cost.Wood} more Wood");
            AssertThat(hud.CursorMessage.IsFlashing).IsTrue();
            AssertThat(hud.PassingNotice.IsVisible).IsFalse();

            // Flash finishes before hiding
            hud.HideCursorMessage();
            AssertThat(hud.CursorMessage.IsVisible).IsTrue();
            hud.CursorMessage.Tick(CursorMessageBox.FlashSeconds * 0.7f);
            hud.CursorMessage.Tick(CursorMessageBox.FlashSeconds);
            AssertThat(hud.CursorMessage.IsVisible).IsFalse();
            placement.CancelPlacement();

            // A refusal at the cursor outside placement (a queued order after Assign to Station)
            // goes away by itself.
            hud.RefuseAtCursor("Nothing can follow Assign to Station", pointer);
            AssertThat(hud.CursorMessage.IsVisible).IsTrue();
            hud.CursorMessage.Tick(CursorMessageBox.RefusalHoldSeconds + 0.1f);
            AssertThat(hud.CursorMessage.IsVisible).IsFalse();

            // Notice line: repeats refresh instead of stacking; expires after 2s
            audio.ResetPlayCounts();
            hud.RefuseWithNotice("Destination unreachable");
            AssertThat(audio.GetPlayCount(AudioCue.Error)).IsEqual(1);
            AssertThat(hud.PassingNotice.IsVisible).IsTrue();
            AssertThat(hud.PassingNotice.Message).IsEqual("Destination unreachable");
            AssertThat(hud.CursorMessage.IsVisible).IsFalse();

            for (int i = 0; i < 3; i++)
            {
                fakeNow += 0.05f;
                hud.PassingNotice.Tick(0.5f);
                hud.RefuseWithNotice("Destination unreachable");
            }
            AssertThat(hud.PassingNotice.RepeatCount).IsEqual(3);
            AssertThat(hud.PassingNotice.RemainingSeconds).IsEqualApprox(NoticeLine.DurationSeconds, 0.01f);
            AssertThat(audio.GetPlayCount(AudioCue.Error)).IsEqual(1);

            hud.PassingNotice.Tick(NoticeLine.DurationSeconds - 0.2f);
            AssertThat(hud.PassingNotice.IsVisible).IsTrue();
            hud.PassingNotice.Tick(0.3f);
            AssertThat(hud.PassingNotice.IsVisible).IsFalse();

            // HQ under attack alert + 10s rate limit: an enemy Combat unit shoots the HQ.
            Building hq = match.PlayerHq!;
            Unit attacker = match.SpawnUnit(SideId.Orange, UnitIds.CombatRobot,
                OpenGround.Near(match, hq.GlobalPosition + new Vector3(7f, 0f, 0f), 1f));
            MatchStaging.SetAmmo(attacker, attacker.MagazineCapacity);
            UnitCommandService.IssueAttackOrder(attacker, hq, match);
            void HitHq()
            {
                int hp = hq.CurrentHp;
                for (int i = 0; i < 300 && hq.CurrentHp >= hp; i++)
                {
                    match.RunTicks(1);
                }

                AssertThat(hq.CurrentHp).IsLess(hp);
            }

            HitHq();
            AssertThat(hud.HqAlertPanel.Visible).IsTrue();
            AssertThat(audio.GetPlayCount(AudioCue.Alert)).IsEqual(1);
            fakeNow += 5f;
            HitHq();
            AssertThat(audio.GetPlayCount(AudioCue.Alert)).IsEqual(1);
            fakeNow += 6f;
            HitHq();
            AssertThat(audio.GetPlayCount(AudioCue.Alert)).IsEqual(2);
        }
        finally
        {
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }
}

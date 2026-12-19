using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Screens.Title;
using NexusClash.Ui.Screens;

namespace NexusClash.Systems.Lan;
/// <summary>The disconnect scenario's Host and Guest steps.</summary>
public sealed partial class LanLoopbackTestDriver
{
    private void TickDisconnectHost()
    {
        if (_step == 0)
        {
            TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
            if (title == null)
            {
                return;
            }

            title.EnsureTitleUi();
            OpenLanMatchSetup(title);
            var lan = LanSession.From(this);
            if (lan == null || lan.Phase != LanSessionPhase.HostingWaiting)
            {
                Fail($"Host failed to start on port {_port}: {lan?.LastError}");
                return;
            }
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            if (TryStartFromMatchSetup())
            {
                return;
            }

            var nav = GetTree()?.CurrentScene as NavSceneRoot;
            var lan = LanSession.From(this);
            if (nav == null || nav.Arena == null || nav.MatchFlow == null || lan == null || !lan.IsGameplayReady)
            {
                return;
            }

            MatchFlowController flow = nav.MatchFlow;
            flow.HandleEscapePressed();
            if (flow.CurrentScreen != MatchFlowScreen.Paused || Engine.TimeScale != 1.0)
            {
                Fail("Host LAN menu did not open cleanly without freezing time.");
                return;
            }
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            var match = MatchController.FindFor(this);
            var flow = MatchFlowController.Find(this);
            // The seated Guest leaving mid-match surrenders its Side (ADR 0010).
            if (match != null && match.IsDefeated(SideId.Orange) && match.Result == MatchResult.Victory && flow != null)
            {
                Pass($"Host saw the Guest's departure as a Surrender ({match.EndReason}).");
            }
        }
    }

    private void TickDisconnectGuest()
    {
        if (_step == 0)
        {
            if (_elapsed < 0.8f)
            {
                return;
            }

            TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
            if (title == null)
            {
                return;
            }

            title.EnsureTitleUi();
            title.OpenJoinMatch();
            title.JoinMatch.AddressInput.Text = $"127.0.0.1:{_port}";
            title.ConnectToHost();
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            var nav = GetTree()?.CurrentScene as NavSceneRoot;
            var lan = LanSession.From(this);
            if (nav == null || nav.Arena == null || nav.MatchFlow == null || lan == null || !lan.IsGameplayReady)
            {
                return;
            }

            if (nav.Arena.MatchController.LanSync == null || nav.Arena.MatchController.LanSync.SnapshotsReceived < 2)
            {
                return;
            }

            nav.MatchFlow.HandleEscapePressed();
            nav.MatchFlow.PauseQuitButton!.EmitSignal(BaseButton.SignalName.Pressed);
            nav.MatchFlow.ConfirmPendingAction();
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            if (GetTree()?.CurrentScene is TitleSceneRoot && _stepElapsed >= 0.3f)
            {
                var lan = LanSession.From(this);
                NetworkRole currentMode = lan != null ? lan.Mode : NetworkRole.Solo;
                if (currentMode != NetworkRole.Solo)
                {
                    Fail($"Guest LanSession not reset to Solo after Leave Match (mode={currentMode}).");
                    return;
                }
                Pass("Guest left match cleanly and returned to TitleScene in Solo mode.");
            }
        }
    }
}

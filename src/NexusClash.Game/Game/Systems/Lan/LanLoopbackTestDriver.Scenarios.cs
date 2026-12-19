using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "result" and "version" two-process scenarios. "result" plays a LAN match on non-default Map
/// settings from Match setup to the result screen: the Host turns on Hidden map and sets the
/// Obstacles, changes them again once the Guest is in, and starts; the Guest checks what Match setup
/// showed and that the match runs on that Map, then surrenders. "version" launches the Guest as
/// another game version and checks it is turned away with the reason on the Join Match dialog.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private bool _requestedOrangeSeat;

    private const int ResultObstacleDensity = 35;
    private const int ResultFirstObstacleBias = 60;
    private const int ResultObstacleBias = 80;

    private string? _guestGameVersion;
    private MapSettings? _guestShownMap;

    private void ApplyVersionOverride()
    {
        if (!string.IsNullOrEmpty(_guestGameVersion))
        {
            LanSession.From(this)?.SetBuildVersionForTesting(new LanBuildVersion(_guestGameVersion, MapGenerator.Version));
        }
    }

    private void TickResultHost()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        if (_step == 0)
        {
            if (title == null)
            {
                return;
            }

            title.EnsureTitleUi();
            OpenLanMatchSetup(title);
            MatchSetupPanel setup = title.MatchSetup;
            if (!setup.HiddenMapRow.IsOn)
            {
                setup.HiddenMapRow.Toggle.InvokeClick();
            }

            setup.MapControls.ObstacleDensityRow.Slider.Value = ResultObstacleDensity;
            setup.MapControls.ObstacleBiasRow.Slider.Value = ResultFirstObstacleBias;
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            if (title == null || !title.MatchSetup.StartButton.Interactable)
            {
                return;
            }

            // A change after the Guest joined must reach it too.
            title.MatchSetup.MapControls.ObstacleBiasRow.Slider.Value = ResultObstacleBias;
            GD.Print("[LanLoopback:Host] Guest joined; changed Obstacle bias.");
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            if (_stepElapsed < 1f || title == null || !title.MatchSetup.StartButton.Interactable)
            {
                return;
            }

            title.MatchSetup.StartButton.InvokeClick();
            AdvanceStep(3);
        }
        else if (_step == 3)
        {
            MatchController? match = (GetTree()?.CurrentScene as NavSceneRoot)?.Arena?.MatchController;
            var lan = LanSession.From(this);
            if (match == null || !match.IsInitialized || match.Map == null || lan == null || !lan.IsGameplayReady)
            {
                return;
            }

            MapSettings map = match.Map.Settings;
            if (!SceneRoutes.CurrentMatchSettings.HiddenMap || map.ObstacleDensity != ResultObstacleDensity || map.ObstacleBias != ResultObstacleBias)
            {
                Fail($"Host match did not use the chosen settings: hidden={SceneRoutes.CurrentMatchSettings.HiddenMap}, map={map}.");
                return;
            }

            AdvanceStep(4);
        }
        else if (_step == 4)
        {
            var flow = MatchFlowController.Find(this);
            if (flow?.CurrentScreen == MatchFlowScreen.Victory && LanSession.From(this)?.Phase == LanSessionPhase.OnResultScreen)
            {
                AdvanceStep(5);
            }
        }
        else if (_step == 5 && _stepElapsed > 2.5f)
        {
            Pass("Host played a LAN match on Hidden map with chosen Obstacles to the Victory result screen.");
        }
    }

    private void TickResultGuest()
    {
        if (_step == 0)
        {
            JoinHostFromTitle();
        }
        else if (_step == 1)
        {
            TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
            if (title == null || !title.IsMatchSetupOpen || !title.MatchSetup.IsGuestView)
            {
                return;
            }

            MatchSetupPanel setup = title.MatchSetup;
            if (!setup.HiddenMapRow.IsOn
                || setup.MapControls.ObstacleDensityRow.Value != ResultObstacleDensity
                || setup.MapControls.ObstacleBiasRow.Value != ResultObstacleBias)
            {
                return;
            }

            if (!setup.Preview.IsMapHidden || setup.Preview.IsShowingMap)
            {
                Fail("Guest Match setup showed the Map preview although Hidden map is on.");
                return;
            }

            _guestShownMap = setup.Settings.Map;
            GD.Print("[LanLoopback:Guest] Match setup shows Hidden map and the Host's Obstacles.");
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            var nav = GetTree()?.CurrentScene as NavSceneRoot;
            MatchController? match = nav?.Arena?.MatchController;
            var lan = LanSession.From(this);
            if (nav?.MatchFlow == null || match == null || !match.IsInitialized || lan == null || !lan.IsGameplayReady)
            {
                return;
            }

            if (match.LanSync == null || match.LanSync.SnapshotsReceived < 1)
            {
                return;
            }

            if (match.Map == null || match.Map.Settings != _guestShownMap)
            {
                Fail($"Guest match Map settings {match.Map?.Settings} differ from those Match setup showed ({_guestShownMap}).");
                return;
            }

            nav.MatchFlow.SurrenderMatch();
            GD.Print("[LanLoopback:Guest] Surrendered.");
            AdvanceStep(3);
        }
        else if (_step == 3)
        {
            var flow = MatchFlowController.Find(this);
            if (flow?.CurrentScreen == MatchFlowScreen.Defeat && LanSession.From(this)?.Phase == LanSessionPhase.OnResultScreen)
            {
                AdvanceStep(4);
            }
        }
        else if (_step == 4 && _stepElapsed > 1f)
        {
            Pass("Guest saw the Host's settings, played on the same Map and reached the Defeat result screen.");
        }
    }

    private void TickVersionHost()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        if (title == null)
        {
            return;
        }

        if (_step == 0)
        {
            title.EnsureTitleUi();
            OpenLanMatchSetup(title);
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            string notice = title.MatchSetup.LanStatusLabel.Text;
            if (!notice.StartsWith("A Guest on", System.StringComparison.Ordinal))
            {
                return;
            }

            var lan = LanSession.From(this);
            if (lan == null || lan.HasGuest || lan.Phase != LanSessionPhase.HostingWaiting)
            {
                Fail($"Host should keep waiting after turning a Guest away (phase={lan?.Phase}, hasGuest={lan?.HasGuest}).");
                return;
            }

            Pass($"Host turned away a Guest on another version: '{notice}'.");
        }
    }

    private void TickVersionGuest()
    {
        if (_step == 0)
        {
            JoinHostFromTitle();
            return;
        }

        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        var lan = LanSession.From(this);
        if (title == null || lan == null || lan.Phase != LanSessionPhase.Idle)
        {
            return;
        }

        string shown = title.JoinMatch.StatusLabel.Text;
        if (!title.JoinMatch.IsOpen || title.IsMatchSetupOpen || !shown.StartsWith("Host is running a different version", System.StringComparison.Ordinal))
        {
            Fail($"Guest on another version expected the reason on the Join Match dialog, got '{shown}'.");
            return;
        }

        Pass($"Guest was turned away with '{shown}'.");
    }

    private void JoinHostFromTitle()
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
        GD.Print($"[LanLoopback:Guest] Connecting to 127.0.0.1:{_port}.");
        AdvanceStep(1);
    }

    /// <summary>The Guest joins Match setup as a Spectator; here it takes the open Orange Seat, as a player would.</summary>
    private void TakeOpenOrangeSeatAsGuest()
    {
        var lan = LanSession.From(this);
        if (_role != "guest" || lan == null || !lan.IsLanGuest || lan.Phase != LanSessionPhase.InMatchSetup || lan.LocalSeat != null
            || _requestedOrangeSeat || lan.HostMatchSettings.Seats[SideId.Orange] != SeatOccupant.Guest)
        {
            return;
        }

        _requestedOrangeSeat = true;
        lan.RequestSeat(SideId.Orange);
    }
}

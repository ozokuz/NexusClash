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
using NexusClash.World;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Inactive during normal play. When launched with command-line args
/// (-- -lanLoopbackRole host|guest -lanLoopbackPort 17777 -lanLoopbackResult path),
/// drives the real TitleScene -> Match setup / Join Match -> Start -> NavScene -> selection -> movement -> sight
/// (and disconnect recovery) flow across two running headless Godot instances over ENet. The "result" and
/// "version" scenarios live in LanLoopbackTestDriver.Scenarios.cs.
/// Ported 1:1 from Unity's LanLoopbackTestDriver.
/// </summary>
public sealed partial class LanLoopbackTestDriver : Node
{
    private static bool _bootstrapped;

    private string _role = string.Empty;
    private string _scenario = "movement";
    private ushort _port = 17777;
    private string? _resultPath;
    private float _elapsed;
    private float _stepElapsed;
    private int _step;
    private Vector3 _initialWorkerPos;
    private bool _finished;
    private string _mapFingerprint = string.Empty;

    public static void BootstrapIfRequested(SceneTree tree)
    {
        if (_bootstrapped || tree == null || tree.Root == null)
        {
            return;
        }

        string[] combinedArgs = CollectCommandLineArgs();
        string? role = GetArg(combinedArgs, "-lanLoopbackRole");
        if (string.IsNullOrEmpty(role))
        {
            return;
        }

        _bootstrapped = true;

        LanLoopbackTestDriver driver = new()
        {
            Name = "LanLoopbackTestDriver",
            _role = role.ToLowerInvariant(),
            _resultPath = GetArg(combinedArgs, "-lanLoopbackResult")
        };

        string? scenarioArg = GetArg(combinedArgs, "-lanLoopbackScenario");
        if (!string.IsNullOrEmpty(scenarioArg))
        {
            driver._scenario = scenarioArg.ToLowerInvariant();
        }

        driver._guestGameVersion = GetArg(combinedArgs, "-lanLoopbackGameVersion");
        string? portStr = GetArg(combinedArgs, "-lanLoopbackPort");
        if (ushort.TryParse(portStr, out ushort parsedPort) && parsedPort > 0)
        {
            driver._port = parsedPort;
        }

        if (tree.Root.IsNodeReady())
        {
            tree.Root.AddChild(driver);
        }
        else
        {
            tree.Root.CallDeferred(Node.MethodName.AddChild, driver);
        }

        GD.Print($"[LanLoopback] Started driver role={driver._role} scenario={driver._scenario} port={driver._port}");
    }

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready() => ApplyVersionOverride();

    public override void _Process(double delta)
    {
        if (_finished)
        {
            return;
        }

        if (GetTree()?.CurrentScene is NavSceneRoot { Arena: not null } loadedMatch)
        {
            _mapFingerprint = loadedMatch.Arena.Map.Fingerprint;
        }

        TakeOpenOrangeSeatAsGuest();

        float dt = (float)delta;
        _elapsed += dt;
        _stepElapsed += dt;

        float timeout = _scenario == "disconnect" ? 65f : 45f;
        if (_elapsed > timeout)
        {
            string sceneName = GetTree()?.CurrentScene?.Name.ToString() ?? "None";
            Fail($"Timed out at step {_step} (scenario={_scenario}, scene={sceneName}, phase={LanSession.From(this)?.Phase}, status={LanSession.From(this)?.StatusMessage}).");
            return;
        }

        if (_scenario == "disconnect")
        {
            if (_role == "host")
            {
                TickDisconnectHost();
            }
            else if (_role == "guest")
            {
                TickDisconnectGuest();
            }

            return;
        }

        if (_scenario == "result")
        {
            if (_role == "host")
            {
                TickResultHost();
            }
            else if (_role == "guest")
            {
                TickResultGuest();
            }

            return;
        }

        if (_scenario == "version")
        {
            if (_role == "host")
            {
                TickVersionHost();
            }
            else if (_role == "guest")
            {
                TickVersionGuest();
            }

            return;
        }

        if (_role == "host")
        {
            TickHostMovement();
        }
        else if (_role == "guest")
        {
            TickGuestMovement();
        }
    }

    private void OpenLanMatchSetup(TitleScreenController title)
    {
        // Default Match settings, not the last run's, and the port before Open, which may start hosting.
        GameSettings.From(this)?.SetMatchSettings(MatchSettings.Default);
        title.MatchSetup.LanPort = _port;
        title.OpenMatchSetup();
        title.MatchSetup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
    }

    /// <summary>Host: presses Start in Match setup once the Guest has joined. True while still in Match setup.</summary>
    private bool TryStartFromMatchSetup()
    {
        TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
        if (title == null)
        {
            return false;
        }

        if (title.MatchSetup.StartButton.Interactable)
        {
            GD.Print("[LanLoopback:Host] Guest joined Match setup; pressing Start.");
            title.MatchSetup.StartButton.InvokeClick();
        }

        return true;
    }

    private void AdvanceStep(int nextStep)
    {
        _step = nextStep;
        _stepElapsed = 0f;
    }

    private void TickHostMovement()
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
            if (!title.MatchSetup.HostAddressLabel.IsVisibleInTree() || string.IsNullOrEmpty(title.MatchSetup.HostAddressLabel.Text))
            {
                Fail("LAN Match setup did not display a copyable address.");
                return;
            }

            var lan = LanSession.From(this);
            if (lan == null || lan.Phase != LanSessionPhase.HostingWaiting)
            {
                Fail($"Host failed to start on port {_port}: {lan?.LastError}");
                return;
            }

            GD.Print($"[LanLoopback:Host] Listening on port {_port} (display={lan.HostAddressDisplay}).");
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            if (TryStartFromMatchSetup())
            {
                return;
            }

            var nav = GetTree()?.CurrentScene as NavSceneRoot;
            if (nav == null || nav.Arena == null)
            {
                return;
            }

            MatchController match = nav.Arena.MatchController;
            var lan = LanSession.From(this);
            if (match == null || !match.IsInitialized || lan == null || !lan.IsGameplayReady)
            {
                return;
            }

            if (match.LocalSide != SideId.Cyan)
            {
                Fail($"Host LocalSide expected Player, got {match.LocalSide}.");
                return;
            }

            if (match.BotFor(SideId.Orange) != null)
            {
                Fail("No Bot may play the Guest's Seat on the Host in LAN mode.");
                return;
            }

            IReadOnlyList<Robot> hostRobots = match.GetRobots(SideId.Cyan);
            if (hostRobots.Count != 4)
            {
                Fail($"Host expected 4 opening Workers, got {hostRobots.Count}.");
                return;
            }

            GoodAmounts hostStockpile = match.GoodsOf(SideId.Cyan);
            if (hostStockpile.Wood != 40 || hostStockpile.Ore != 20)
            {
                Fail($"Host expected 40W/20O stockpile, got {hostStockpile.Wood}W/{hostStockpile.Ore}O.");
                return;
            }

            // Mutate Host's own stockpile so Guest proves Host stockpile stays private.
            match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, GoodType.Wood, 99);

            RtsCameraController cam = nav.Arena.CameraController;
            if (cam != null)
            {
                cam.CenterOnPlayerHq();
                Vector3 hqFlat = new(match.PlayerHq!.GlobalPosition.X, 0f, match.PlayerHq.GlobalPosition.Z);
                if (cam.FocusPoint.DistanceTo(hqFlat) > 3f)
                {
                    Fail($"Host camera did not center on PlayerHq: focus={cam.FocusPoint}, hq={hqFlat}.");
                    return;
                }
            }

            HumanPlayerInput input = nav.Arena.PlayerInput;
            input.Selection.ReplaceWithRobots(hostRobots);
            _initialWorkerPos = hostRobots[0].GlobalPosition;
            input.IssueMoveOrderForLocalPlayer(input.Selection.SelectedRobots, Vector3.Zero);
            GD.Print("[LanLoopback:Host] Issued move order for Cyan Workers toward arena center.");
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            var match = MatchController.FindFor(this);
            if (match == null)
            {
                return;
            }

            IReadOnlyList<Robot> hostRobots = match.GetRobots(SideId.Cyan);
            IReadOnlyList<Robot> guestRobots = match.GetRobots(SideId.Orange);
            if (hostRobots.Count == 0 || guestRobots.Count == 0)
            {
                return;
            }

            // The Host draws only what Cyan sees: where the Guest's Worker stands comes from the match.
            if (guestRobots[0].SimulationState is not { } guestWorker)
            {
                return;
            }

            Vector3 guestAt = guestWorker.Position.ToGodot();
            float hostMoved = hostRobots[0].GlobalPosition.DistanceTo(_initialWorkerPos);
            float guestDistFromOrangeHq = guestAt.DistanceTo(match.OrangeHq!.GlobalPosition);
            if (hostMoved > 3f && guestDistFromOrangeHq > 8f)
            {
                Vector3 nearGuest = guestAt + new Vector3(-3f, 0f, -3f);
                MatchStaging.PlaceRobot(hostRobots[0], nearGuest);
                match.FogOfWar?.RefreshVisibility();
                match.LanSync?.SendSnapshotToGuest();
                GD.Print("[LanLoopback:Host] Moved Cyan Worker into Guest Current sight.");
                AdvanceStep(3);
            }
        }
        else if (_step == 3)
        {
            if (_stepElapsed > 2.5f)
            {
                Pass("Host verified title->LAN->NavScene->selection->movement->sight over ENet.");
            }
        }
    }

    private void TickGuestMovement()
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
            GD.Print($"[LanLoopback:Guest] Connecting to 127.0.0.1:{_port}.");
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            var nav = GetTree()?.CurrentScene as NavSceneRoot;
            if (nav == null || nav.Arena == null)
            {
                return;
            }

            MatchController match = nav.Arena.MatchController;
            var lan = LanSession.From(this);
            if (match == null || !match.IsInitialized || lan == null || !lan.IsGameplayReady)
            {
                return;
            }

            if (match.LanSync == null || match.LanSync.SnapshotsReceived < 1)
            {
                return;
            }

            if (match.LocalSide != SideId.Orange)
            {
                Fail($"Guest LocalSide expected Orange, got {match.LocalSide}.");
                return;
            }

            if (match.BotFor(SideId.Cyan) != null || match.BotFor(SideId.Orange) != null)
            {
                Fail("No Bot may play on the Guest in LAN mode.");
                return;
            }

            IReadOnlyList<Robot> guestRobots = match.GetRobots(SideId.Orange);
            if (guestRobots.Count != 4)
            {
                Fail($"Guest expected 4 replicated opening Workers, got {guestRobots.Count}.");
                return;
            }

            if (!guestRobots[0].IsRemoteView)
            {
                Fail("Guest Workers must be views of the Host's.");
                return;
            }

            if (match.LanSync.LastReceivedEnemyRobotCount != 0 || match.LanSync.LastReceivedEnemyBuildingCount != 0)
            {
                Fail($"Guest must receive 0 enemy entities at opening, got robots={match.LanSync.LastReceivedEnemyRobotCount}, buildings={match.LanSync.LastReceivedEnemyBuildingCount}.");
                return;
            }

            GoodAmounts guestStockpile = match.GoodsOf(SideId.Orange);
            GoodAmounts hostStockpileOnGuest = match.GoodsOf(SideId.Cyan);
            if (guestStockpile.Wood != 40 || guestStockpile.Ore != 20)
            {
                Fail($"Guest expected 40W/20O Stockpile, got {guestStockpile.Wood}W/{guestStockpile.Ore}O.");
                return;
            }

            if (hostStockpileOnGuest.Wood != 0 || hostStockpileOnGuest.Ore != 0)
            {
                Fail($"Guest must not receive Host Stockpile, got {hostStockpileOnGuest.Wood}W/{hostStockpileOnGuest.Ore}O.");
                return;
            }

            RtsCameraController cam = nav.Arena.CameraController;
            if (cam != null)
            {
                cam.CenterOnPlayerHq();
                Vector3 hqFlat = new(match.OrangeHq!.GlobalPosition.X, 0f, match.OrangeHq.GlobalPosition.Z);
                float expectedHeading = StartHeading.ForLocalSide(match);
                if (Mathf.Abs(cam.StartHeadingDegrees - expectedHeading) > 0.5f || cam.FocusPoint.DistanceTo(hqFlat) > 3f)
                {
                    Fail($"Guest camera expected to face {expectedHeading:0}° from OrangeHq {hqFlat}, got heading={cam.StartHeadingDegrees:0} focus={cam.FocusPoint}.");
                    return;
                }
            }

            HumanPlayerInput input = nav.Arena.PlayerInput;
            input.Selection.ReplaceWithRobots(guestRobots);
            _initialWorkerPos = guestRobots[0].GlobalPosition;
            input.IssueMoveOrderForLocalPlayer(input.Selection.SelectedRobots, Vector3.Zero);
            GD.Print("[LanLoopback:Guest] Sent move order for Orange Workers toward arena center.");
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            var match = MatchController.FindFor(this);
            if (match == null || match.LanSync == null)
            {
                return;
            }

            IReadOnlyList<Robot> guestRobots = match.GetRobots(SideId.Orange);
            float moved = guestRobots.Count > 0 ? guestRobots[0].GlobalPosition.DistanceTo(_initialWorkerPos) : 0f;

            if (moved > 3f && match.LanSync.LastReceivedEnemyRobotCount >= 1)
            {
                Pass($"Guest verified opening, private stockpile, movement ({moved:0.1}m), and enemy sight replication (enemies={match.LanSync.LastReceivedEnemyRobotCount}).");
            }
        }
    }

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

    private void Pass(string message)
    {
        _finished = true;
        GD.Print($"[LanLoopback:{_role}] PASS: {message}");
        WriteResultJson("PASS", message);
        LanSession.From(this)?.ShutdownSession(silent: true);
        GetTree()?.Quit(0);
    }

    private void Fail(string message)
    {
        _finished = true;
        GD.PushError($"[LanLoopback:{_role}] FAIL: {message}");
        WriteResultJson("FAIL", message);
        LanSession.From(this)?.ShutdownSession(silent: true);
        GetTree()?.Quit(1);
    }

    private void WriteResultJson(string status, string message)
    {
        if (string.IsNullOrEmpty(_resultPath))
        {
            return;
        }

        try
        {
            string? dir = Path.GetDirectoryName(_resultPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(new
            {
                status,
                role = _role,
                scenario = _scenario,
                port = _port,
                message,
                mapFingerprint = _mapFingerprint
            }, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_resultPath, json);
        }
        catch (Exception ex)
        {
            GD.PushError($"[LanLoopback] Failed to write result JSON: {ex.Message}");
        }
    }

    private T? FindInCurrentScene<T>() where T : Node
    {
        Node? scene = GetTree()?.CurrentScene;
        return FindRecursive<T>(scene);
    }

    private static T? FindRecursive<T>(Node? root) where T : Node
    {
        if (root == null || !GodotObject.IsInstanceValid(root))
        {
            return null;
        }

        if (root is T matched)
        {
            return matched;
        }

        foreach (Node child in root.GetChildren())
        {
            T? found = FindRecursive<T>(child);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static string[] CollectCommandLineArgs()
    {
        List<string> all = new();
        all.AddRange(OS.GetCmdlineUserArgs());
        all.AddRange(OS.GetCmdlineArgs());
        all.AddRange(System.Environment.GetCommandLineArgs());
        return all.ToArray();
    }

    private static string? GetArg(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}

using NexusClash.Simulation.Definitions;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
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
/// "version" scenarios live in LanLoopbackTestDriver.Scenarios.cs, "factions" in LanLoopbackTestDriver.Factions.cs,
/// "mineral-planet" in LanLoopbackTestDriver.MineralPlanet.cs, "short-economy" in LanLoopbackTestDriver.ShortEconomy.cs,
/// "long-combined" in LanLoopbackTestDriver.LongCombined.cs, "storm" in LanLoopbackTestDriver.Storm.cs, "tide" in LanLoopbackTestDriver.Tide.cs, "research" in LanLoopbackTestDriver.Research.cs,
/// "glades" in LanLoopbackTestDriver.Glades.cs.
/// Ported 1:1 from Unity's LanLoopbackTestDriver.
/// </summary>
public sealed partial class LanLoopbackTestDriver : Node
{
    private static readonly DefinitionId _wood = new("wood");
    private static readonly DefinitionId _ore = new("ore");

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
        if (GetArg(combinedArgs, "-lanLoopbackHostFaction") is { Length: > 0 } hostFaction)
        {
            driver._hostFaction = new DefinitionId(hostFaction);
        }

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

    public override void _Ready()
    {
        // Keeps the player's own settings and the hints they have seen as they are.
        GameSettings.From(this)?.UseSettingsPath($"user://lan_loopback_{_role}.cfg");
        ApplyVersionOverride();
    }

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

        float timeout = _scenario switch { "long-combined" or "glades" => 110f, "disconnect" or "factions" or "storm" or "tide" or "research" => 70f, _ => 45f };
        if (_elapsed > timeout)
        {
            string sceneName = GetTree()?.CurrentScene?.Name.ToString() ?? "None";
            Fail($"Timed out at step {_step} (scenario={_scenario}, scene={sceneName}, phase={LanSession.From(this)?.Phase}, status={LanSession.From(this)?.StatusMessage}).");
            return;
        }

        Action? tick = (_scenario, _role) switch
        {
            ("disconnect", "host") => TickDisconnectHost,
            ("disconnect", "guest") => TickDisconnectGuest,
            ("result", "host") => TickResultHost,
            ("result", "guest") => TickResultGuest,
            ("factions", "host") => TickFactionsHost,
            ("factions", "guest") => TickFactionsGuest,
            ("mineral-planet", "host") => TickMineralPlanetHost,
            ("mineral-planet", "guest") => TickMineralPlanetGuest,
            ("short-economy", "host") => TickShortEconomyHost,
            ("short-economy", "guest") => TickShortEconomyGuest,
            ("long-combined", "host") => TickLongCombinedHost,
            ("long-combined", "guest") => TickLongCombinedGuest,
            ("storm", "host") => TickStormHost,
            ("storm", "guest") => TickStormGuest,
            ("tide", "host") => TickTideHost,
            ("tide", "guest") => TickTideGuest,
            ("research", "host") => TickResearchHost,
            ("research", "guest") => TickResearchGuest,
            ("glades", "host") => TickGladesHost,
            ("glades", "guest") => TickGladesGuest,
            ("version", "host") => TickVersionHost,
            ("version", "guest") => TickVersionGuest,
            (_, "host") => TickHostMovement,
            (_, "guest") => TickGuestMovement,
            _ => null,
        };
        WriteDownDeposits();
        tick?.Invoke();
    }

    private void OpenLanMatchSetup(TitleScreenController title, MatchSettings? settings = null)
    {
        // Default Match settings, not the last run's, and the port before Open, which may start hosting.
        GameSettings.From(this)?.SetMatchSettings(settings ?? MatchSettings.Default);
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
        GD.Print($"[LanLoopback:{_role}] Step {nextStep} after {_elapsed:0.0} s.");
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

            IReadOnlyList<Unit> hostUnits = match.GetUnits(SideId.Cyan);
            if (hostUnits.Count != 4)
            {
                Fail($"Host expected 4 opening Workers, got {hostUnits.Count}.");
                return;
            }

            GoodAmounts hostStockpile = match.GoodsOf(SideId.Cyan);
            if (hostStockpile[_wood] != 40 || hostStockpile[_ore] != 20)
            {
                Fail($"Host expected 40W/20O stockpile, got {hostStockpile[_wood]}W/{hostStockpile[_ore]}O.");
                return;
            }

            // Mutate Host's own stockpile so Guest proves Host stockpile stays private.
            match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, _wood, 99);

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
            input.Selection.ReplaceWithUnits(hostUnits);
            _initialWorkerPos = hostUnits[0].GlobalPosition;
            input.IssueMoveOrderForLocalPlayer(input.Selection.SelectedUnits, Vector3.Zero);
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

            IReadOnlyList<Unit> hostUnits = match.GetUnits(SideId.Cyan);
            IReadOnlyList<Unit> guestUnits = match.GetUnits(SideId.Orange);
            if (hostUnits.Count == 0 || guestUnits.Count == 0)
            {
                return;
            }

            // The Host draws only what Cyan sees: where the Guest's Worker stands comes from the match.
            if (guestUnits[0].SimulationState is not { } guestWorker)
            {
                return;
            }

            Vector3 guestAt = guestWorker.Position.ToGodot();
            float hostMoved = hostUnits[0].GlobalPosition.DistanceTo(_initialWorkerPos);
            float guestDistFromOrangeHq = guestAt.DistanceTo(match.OrangeHq!.GlobalPosition);
            if (hostMoved > 3f && guestDistFromOrangeHq > 8f)
            {
                Vector3 nearGuest = guestAt + new Vector3(-3f, 0f, -3f);
                MatchStaging.WalkUnit(hostUnits[0], nearGuest);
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

            IReadOnlyList<Unit> guestUnits = match.GetUnits(SideId.Orange);
            if (guestUnits.Count != 4)
            {
                Fail($"Guest expected 4 replicated opening Workers, got {guestUnits.Count}.");
                return;
            }

            if (!guestUnits[0].IsRemoteView)
            {
                Fail("Guest Workers must be views of the Host's.");
                return;
            }

            if (match.LanSync.LastReceivedEnemyUnitCount != 0 || match.LanSync.LastReceivedEnemyBuildingCount != 0)
            {
                Fail($"Guest must receive 0 enemy entities at opening, got units={match.LanSync.LastReceivedEnemyUnitCount}, buildings={match.LanSync.LastReceivedEnemyBuildingCount}.");
                return;
            }

            GoodAmounts guestStockpile = match.GoodsOf(SideId.Orange);
            GoodAmounts hostStockpileOnGuest = match.GoodsOf(SideId.Cyan);
            if (guestStockpile[_wood] != 40 || guestStockpile[_ore] != 20)
            {
                Fail($"Guest expected 40W/20O Stockpile, got {guestStockpile[_wood]}W/{guestStockpile[_ore]}O.");
                return;
            }

            if (hostStockpileOnGuest[_wood] != 0 || hostStockpileOnGuest[_ore] != 0)
            {
                Fail($"Guest must not receive Host Stockpile, got {hostStockpileOnGuest[_wood]}W/{hostStockpileOnGuest[_ore]}O.");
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
            input.Selection.ReplaceWithUnits(guestUnits);
            _initialWorkerPos = guestUnits[0].GlobalPosition;
            input.IssueMoveOrderForLocalPlayer(input.Selection.SelectedUnits, Vector3.Zero);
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

            IReadOnlyList<Unit> guestUnits = match.GetUnits(SideId.Orange);
            float moved = guestUnits.Count > 0 ? guestUnits[0].GlobalPosition.DistanceTo(_initialWorkerPos) : 0f;

            if (moved > 3f && match.LanSync.LastReceivedEnemyUnitCount >= 1)
            {
                Pass($"Guest verified opening, private stockpile, movement ({moved:0.1}m), and enemy sight replication (enemies={match.LanSync.LastReceivedEnemyUnitCount}).");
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
                mapFingerprint = _mapFingerprint,
                accounts = _accounts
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

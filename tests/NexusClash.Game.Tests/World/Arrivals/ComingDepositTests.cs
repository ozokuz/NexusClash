using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Notices;
using NexusClash.World;
using NexusClash.World.Arrivals;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.World.Arrivals;

/// <summary>What the player sees of a wreck that falls, and the two ways to take it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class ComingDepositTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [BeforeTest]
    public void SetUp()
    {
        MatchSettings settings = MatchSettings.Default with { Environment = new DefinitionId("breaker_fields"), MapSeed = 42 };
        SceneRoutes.UseMatchSettings(settings);
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    /// <summary>Its ring goes when it is down. A click takes it apart, and with Alt held tears it.</summary>
    [TestCase]
    public void AWreckHasARingUntilItIsDownAndIsTakenApartUnlessAltIsHeld()
    {
        Unit worker = _match.GetUnits(SideId.Cyan).First(unit => unit.Definition!.CanBuild);
        Vector3 hq = _match.Simulation!.Buildings.First(building => building.Side == SideId.Cyan).Position.ToGodot();
        Vector3 place = Enumerable.Range(0, 24).Select(i => hq + (Vector3.Back.Rotated(Vector3.Up, Mathf.Tau * i / 24f) * 13f))
            .First(at => _match.Simulation.Deposits.All(deposit => deposit.Fill != null || deposit.Position.ToGodot().DistanceTo(at) > 5f));
        MatchStaging.ClearGround(_match, place, 6f);
        ComingDeposit coming = _match.Simulation.StageComing(0, place.ToNumerics(), 2f);
        _match.RunTicks(1);
        ComingDepositRings rings = _nav.GetNode<ComingDepositRings>("%ComingDepositRings");
        AssertThat(rings.Rings[coming.Id].Text).Contains("Hull").Contains("0:02");
        AssertThat(new MatchNotices(_ => true).Of(_match).Any(notice => notice.Text.Contains("Hull"))).IsTrue();

        _match.RunTicks(3 * TickRate.TicksPerSecond);
        AssertThat(rings.Rings.Count).IsEqual(0);
        EntityId wreck = _match.LastView!.Deposits.Single(deposit => deposit.Fill == new DefinitionId("wreck_hull") && Vector3.Zero.DistanceTo((deposit.Position - coming.Place).ToGodot()) < 1f).Id;
        AssertThat(_match.TryGetDeposit(wreck, out _)).IsTrue();

        HumanPlayerInput input = _nav.PlayerInput;
        input.Selection.SelectSingleUnit(worker);
        Camera3D camera = _nav.GetViewport().GetCamera3D();
        camera.SetProcess(false);
        camera.GlobalPosition = coming.Place.ToGodot() + new Vector3(0f, 28f, 20f);
        camera.LookAt(coming.Place.ToGodot());
        Vector2 at = camera.UnprojectPosition(coming.Place.ToGodot());

        Click(input, at);
        AssertThat(worker.ShownDetail!.Route!.Current!.Value.Kind).IsEqual(MatchOrderKind.TakeApart);
        Alt(pressed: true);
        try
        {
            Click(input, at);
        }
        finally
        {
            Alt(pressed: false);
        }

        AssertThat(worker.ShownDetail!.Route!.Current!.Value.Kind).IsEqual(MatchOrderKind.Clear);
    }

    private void Click(HumanPlayerInput input, Vector2 at)
    {
        AssertThat(input.ToggleClearing()).IsTrue();
        input.MoveClearingTo(at);
        AssertThat(input.ClearHint()).Contains("hull");
        input.PressToClear(at);
        input.ReleaseToClear(at, queued: false);
        _match.RunTicks(1);
    }

    private static void Alt(bool pressed)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = Key.Alt, PhysicalKeycode = Key.Alt, Pressed = pressed });
        Input.FlushBufferedEvents();
    }
}

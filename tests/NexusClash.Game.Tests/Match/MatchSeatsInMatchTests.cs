using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Bot;
using NexusClash.Tests.Systems.Bot;
using static GdUnit4.Assertions;
using NexusClash.Tests.Shared;

namespace NexusClash.Tests.Match;

/// <summary>
/// The Seats chosen in Match setup decide who plays each Side of the loaded match: a Bot plays
/// every Seat a Bot holds, and with a Bot in every Seat the Host controls no Side and spectates.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSeatsInMatchTests
{
    private Node3D? _host;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
        if (_host != null && GodotObject.IsInstanceValid(_host))
        {
            _host.GetParent()?.RemoveChild(_host);
            _host.Free();
        }
        _host = null;
    }

    private MatchController LoadMatch(MatchSeats seats)
    {
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.LoadMatchScene(MatchSettings.Default with { Seats = seats });

        _host = new Node3D { Name = "MatchSeatsHost" };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(_host);
        var nav = NavSceneRoot.Instantiate();
        _host.AddChild(nav);
        return nav.MatchController;
    }

    [TestCase]
    public void TheHostPlaysCyanAgainstABotPlayingOrange()
    {
        MatchController match = LoadMatch(MatchSeats.HostVsBot);

        AssertThat(match.IsSpectating).IsFalse();
        AssertThat(match.LocalSide).IsEqual(SideId.Cyan);
        AssertThat(match.BotFor(SideId.Cyan)).IsNull();
        MatchBot? orange = match.BotFor(SideId.Orange);
        AssertThat(orange).IsNotNull();
        AssertThat(orange!.Enabled).IsTrue();
        AssertThat(orange.Side).IsEqual(SideId.Orange);
    }

    [TestCase]
    public void WithABotInEverySeatBotsPlayBothSidesAndTheHostSpectates()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);

        AssertThat(match.IsSpectating).IsTrue();
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            MatchBot? bot = match.BotFor(side);
            AssertThat(bot).IsNotNull();
            AssertThat(bot!.Enabled).IsTrue();
            AssertThat(bot.Side).IsEqual(side);

            // Each Bot opens by building on its own Side.
            int woodBefore = match.GoodsOf(side).Wood;
            TestTicks.RunSeconds(match, 0.5f);
            AssertThat(match.GoodsOf(side).Wood).IsLess(woodBefore);
        }

        AssertThat(match.BotFor(SideId.Cyan)).IsNotSame(match.BotFor(SideId.Orange));
    }

    [TestCase]
    public void BothSeatedBotsPlayOnTheMatchSimulationTicks()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);
        match.InitializeMatch();
        match.SimulationSpeed = 0f;
        int cyanWood = match.GoodsOf(SideId.Cyan).Wood;
        int orangeWood = match.GoodsOf(SideId.Orange).Wood;

        match.RunTicks(TickRate.TicksPerSecond * 2);

        AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsLess(cyanWood);
        AssertThat(match.GoodsOf(SideId.Orange).Wood).IsLess(orangeWood);
    }

    [TestCase]
    public void ASpectatingHostCannotGiveOrdersOrPlaceBuildings()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);
        var nav = (NavSceneRoot)_host!.GetChild(0);
        HumanPlayerInput input = nav.PlayerInput;

        AssertThat(input.HandleHotkey(GameActions.SelectCombatUnits, addHeld: false, match)).IsFalse();
        AssertThat(input.HandleHotkey(GameActions.BuildingMode, addHeld: false, match)).IsFalse();
        AssertThat(input.BuildKeys.IsBuilding).IsFalse();
        AssertThat(nav.PlacementController.IsPlacing).IsFalse();
        nav.PlacementController.BeginPlacement(BuildingIds.WoodStation);
        AssertThat(nav.PlacementController.IsPlacing).IsFalse();
    }
}

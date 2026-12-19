using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Bot;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// The Seats chosen in Match setup decide who plays each Side of the loaded match: a Bot plays
/// every Seat a Bot holds, and with a Bot in every Seat the Host controls no Side and spectates.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchSeatsInMatchTests
{
    private Node3D? host;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SetLoaderForTesting(null);
        SceneRoutes.ResetMatchSettingsForTesting();
        if (host != null && GodotObject.IsInstanceValid(host))
        {
            host.GetParent()?.RemoveChild(host);
            host.Free();
        }
        host = null;
    }

    private MatchController LoadMatch(MatchSeats seats)
    {
        SceneRoutes.SetLoaderForTesting(_ => { });
        SceneRoutes.LoadMatchScene(MatchSettings.Default with { Seats = seats });

        host = new Node3D { Name = "MatchSeatsHost" };
        ((SceneTree)Engine.GetMainLoop()).Root.AddChild(host);
        NavSceneRoot nav = NavSceneRoot.Instantiate();
        host.AddChild(nav);
        return nav.MatchController;
    }

    [TestCase]
    public void TheHostPlaysCyanAgainstABotPlayingOrange()
    {
        MatchController match = LoadMatch(MatchSeats.HostVsBot);

        AssertThat(match.IsSpectating).IsFalse();
        AssertThat(match.LocalSide).IsEqual(SideId.Cyan);
        AssertThat(match.BotFor(SideId.Cyan)).IsNull();
        BotController? orange = match.BotFor(SideId.Orange);
        AssertThat(orange).IsNotNull();
        AssertThat(orange!.BotEnabled).IsTrue();
        AssertThat(orange.ControlledSide).IsEqual(SideId.Orange);
    }

    [TestCase]
    public void WithABotInEverySeatBotsPlayBothSidesAndTheHostSpectates()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);

        AssertThat(match.IsSpectating).IsTrue();
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            BotController? bot = match.BotFor(side);
            AssertThat(bot).IsNotNull();
            AssertThat(bot!.BotEnabled).IsTrue();
            AssertThat(bot.ControlledSide).IsEqual(side);

            // Each Bot opens by building on its own Side.
            int woodBefore = match.GetSide(side).Stockpile.Wood;
            bot.TickBot(0.25f, match);
            AssertThat(match.GetSide(side).Stockpile.Wood).IsLess(woodBefore);
        }

        AssertThat(match.BotFor(SideId.Cyan)).IsNotSame(match.BotFor(SideId.Orange));
    }

    [TestCase]
    public void BothSeatedBotsPlayOnTheMatchSimulationTicks()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);
        match.InitializeMatch();
        match.SimulationSpeed = 0f;
        int cyanWood = match.GetSide(SideId.Cyan).Stockpile.Wood;
        int orangeWood = match.GetSide(SideId.Orange).Stockpile.Wood;

        match.RunTicks(SimulationClock.TicksPerSecond * 2);

        AssertThat(match.GetSide(SideId.Cyan).Stockpile.Wood).IsLess(cyanWood);
        AssertThat(match.GetSide(SideId.Orange).Stockpile.Wood).IsLess(orangeWood);
    }

    [TestCase]
    public void ASpectatingHostCannotGiveOrdersOrPlaceBuildings()
    {
        MatchController match = LoadMatch(MatchSeats.BotVsBot);
        NavSceneRoot nav = (NavSceneRoot)host!.GetChild(0);
        HumanPlayerInput input = nav.PlayerInput;

        AssertThat(input.HandleHotkey(ControlBindings.SelectCombatRobots, shiftHeld: false, match)).IsFalse();
        AssertThat(input.HandleHotkey(Key.Key1, shiftHeld: false, match)).IsFalse();
        AssertThat(nav.PlacementController.IsPlacing).IsFalse();
        nav.PlacementController.BeginPlacement(BuildingType.WoodStation);
        AssertThat(nav.PlacementController.IsPlacing).IsFalse();
    }
}

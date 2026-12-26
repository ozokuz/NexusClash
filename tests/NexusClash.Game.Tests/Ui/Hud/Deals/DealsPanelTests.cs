using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Deals;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Screens;
using NexusClash.World.Traders;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Deals;

/// <summary>Contracts, Traders and the Broker's Office from the player's side: every button and click gives its Order, and the HUD shows what came of it.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class DealsPanelTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Seats = MatchSeats.HostVsBot }, new DefinitionId("short_economy")));
        // A fixed Event seed: what a Trader brings is random, and one that sells out to the first Worker is gone before the test looks at its ship.
        _nav = UiTestHelper.CreateMatchScene(out Node3D created, eventSeed: 2);
        _host = created;
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
    }

    [AfterTest]
    public void TearDown()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void AContractIsSignedFromTheOpenBoardAndDeliveredFromTheClosedOne()
    {
        DealsPanelView deals = _nav.Hud!.Deals;
        PlayTo(EconomyOf().Contracts!.OpensAtSeconds * TickRate.TicksPerSecond);
        AssertThat(deals.ContractRows.Count).IsEqual(0);
        deals.BoardHead.EmitSignal(BaseButton.SignalName.Pressed);
        int offers = deals.ContractRows.Count;
        AssertThat(offers).IsGreater(0);

        deals.ContractRows[0].Button.InvokeClick();
        Play(1);
        Contract signed = _match.Simulation!.ContractOf(_match.LocalSide)!;
        DealRow own = deals.ContractRows[0];
        AssertThat(own.WhoText).IsEqual("You");
        AssertThat(deals.ContractRows.Skip(1).Any(row => row.Button.Interactable)).IsFalse();

        deals.BoardHead.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(deals.ContractRows.Count).IsEqual(1);
        own = deals.ContractRows[0];
        MatchStaging.SetGoods(_match, _match.LocalSide, [new GoodAmount(signed.Good, signed.Amount)]);
        Play(1);
        AssertThat(own.Button.Interactable).IsTrue();
        own.Button.InvokeClick();
        Play(1);
        AssertThat(_match.Simulation.ContractOf(_match.LocalSide)).IsNull();
        AssertThat(deals.ContractRows.Count).IsEqual(0);
        deals.BoardHead.EmitSignal(BaseButton.SignalName.Pressed);
        AssertThat(deals.ContractRows.Count).IsEqual(offers - 1);
    }

    [TestCase]
    public void ARightClickOnTheLandingSendsWorkersToTheAnnouncedTrader()
    {
        PlayTo(EconomyOf().Traders!.Times.AnnouncedAt(0) + 1);
        TraderVisit visit = _match.LastView!.Market!.Trader!;
        TraderLanding landing = UiTestHelper.FindAllOfType<TraderLandings>(_nav).Single().Landings[visit.Landing];
        AssertThat(_nav.Hud!.Deals.UrgentRows[0].Text).StartsWith("Trader lands in 1:00: ");
        AssertThat(landing.HasShip).IsFalse();

        Unit worker = _match.GetUnits(_match.LocalSide)[0];
        _nav.PlayerInput.Selection.SelectSingleUnit(worker);
        AssertThat(_nav.PlayerInput.LandingHintFor(landing)).StartsWith("Right-click to send a bill: ");
        _nav.PlayerInput.HandleRightClickTarget(landing.GetNode("HitBody"), landing.GlobalPosition, false);
        Play(1);
        AssertThat(_match.Simulation!.RaceOf(worker.Id)!.Value.Place).IsEqual(visit.Id);
        AssertThat(DealsText.Sent(_match.LastView!.Market!.SentToTrader)).IsEqual("sent: Cyan 1");
        AssertThat(landing.SignText).EndsWith("sent: Cyan 1");

        PlayTo(visit.LandsAt + 1);
        AssertThat(landing.HasShip).IsTrue();
    }

    [TestCase]
    public void AFinishedBrokersOfficeLendsAGoodAndReadsARivalsLines()
    {
        MarketGoodPanel panel = _nav.Hud!.Market.GoodPanel;
        _nav.Hud.Market.Pick(StagedGoods.Ore);
        AssertThat(panel.Broker.IsShown).IsFalse();

        _match.Simulation!.AddBuilding(_match.LocalSide, BuildingIds.BrokersOffice, new System.Numerics.Vector3(8f, 0f, 8f));
        _match.Submit(MatchOrder.SetSellLine(SideId.Orange, StagedGoods.Ore, 7, Credits.Of(90)));
        MatchStaging.SetGoods(_match, _match.LocalSide, []);
        Play(1);
        AssertThat(panel.Broker.IsShown).IsTrue();
        panel.Broker.BorrowButton.InvokeClick();
        panel.Broker.RivalButtons[0].InvokeClick();
        Play(1);

        AssertThat(_match.Simulation.DeskOf(_match.LocalSide)!.Loan!.Good).IsEqual(StagedGoods.Ore);
        AssertThat(panel.SideLinesLabel.Text).IsEqual("Orange: keeps 7 and sells the rest above 90");
        DealRow loan = _nav.Hud.Deals.UrgentRows.Single();
        AssertThat(loan.WhoText).IsEqual("Loan");
        loan.Button.InvokeClick();
        Play(1);
        AssertThat(_nav.Hud.Deals.UrgentRows.Count).IsEqual(0);
    }

    private EconomyRecord EconomyOf() => _match.Simulation!.Mode.Economy!;

    private void PlayTo(long tick) => Play((int)(tick - _match.Simulation!.Tick) + 1);

    private void Play(int ticks)
    {
        _match.RunTicks(ticks);
        _nav.Hud!.Market.Refresh();
        _nav.Hud.Deals.Refresh();
    }
}

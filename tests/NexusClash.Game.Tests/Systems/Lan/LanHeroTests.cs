using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Factions.Rules;
using NexusClash.Heroes.Visuals;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Combat;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using HeroIds = NexusClash.Simulation.Tests.Shared.ShippedHeroes;
using Orcs = NexusClash.Simulation.Tests.Shared.ShippedGorrakai;
using Kobolds = NexusClash.Simulation.Tests.Shared.ShippedCinderhoard;
using Crows = NexusClash.Simulation.Tests.Shared.ShippedBlackquill;
using Bees = NexusClash.Simulation.Tests.Shared.ShippedCombhold;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest gives its Hero the same orders as the Host does, and sees its cooldowns, wall and revive cost.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanHeroTests
{
    private Node3D? _sceneHost;

    [AfterTest]
    public void TearDown()
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        _sceneHost = null;
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    [TestCase]
    public void AGuestCastsSeesTheCooldownAndRevives()
    {
        MatchController host = Play(NetworkRole.LanHost).MatchController;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(500, 500, 500, 500));
        EntityId dock = LanTestHelper.PlaceOperational(host, SideId.Orange, HeroIds.BlastDock, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f));
        host.RunTicks(2);
        EntityId hero = TestUnits.Of(host, SideId.Orange).Single(unit => unit.Definition == HeroIds.Bulwark).Id;
        host.SpawnUnit(SideId.Cyan, UnitIds.CombatRobot, TestUnits.Of(host, SideId.Orange).Single(unit => unit.Id == hero).Position.ToGodot() + new Vector3(3f, 0f, 0f));
        host.RunTicks(1);
        byte[] ready = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.SecondCombat)).Succeeded).IsTrue();
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.FirstCombat)).Succeeded).IsTrue();
        host.RunTicks(2);
        byte[] cast = LanTestHelper.SerializeLastTickForGuest(host);
        MatchStaging.Damage(host, hero, 10000);
        host.RunTicks(1);
        byte[] dead = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, ready);
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        input.HandleHotkey(Key.H, addHeld: false, guest);
        AssertThat(input.Selection.SelectedUnits.Single().Id).IsEqual(hero);

        input.HandleHotkey(GameActions.HeroSecondCombat, addHeld: false, guest);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.CastAbility);
        AssertThat((AbilitySlot)received.Value).IsEqual(AbilitySlot.SecondCombat);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, cast);
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        AssertThat(panel.AbilityButtons.Single(button => button.Slot == AbilitySlot.SecondCombat).CooldownText).IsEqual("25");
        AssertThat(guest.TryGetUnit(hero, out Unit? drawn)).IsTrue();
        AssertThat(drawn!.IsWallShown).IsTrue();

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, dead);
        AssertThat(guest.TryGetBuilding(dock, out Building? home)).IsTrue();
        input.Selection.SelectSingleBuilding(home!);
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        AssertThat(panel.HeroHomeText).IsEqual("Bulwark comes back in 60 s");
        AssertThat(panel.ReviveCostRow.AmountText(ShippedGoods.Metal)).IsEqual("16");

        received = null;
        panel.ReviveButton.InvokeClick();
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Kind).IsEqual(MatchOrderKind.ReviveHero);
        AssertThat(received.Target).IsEqual(dock);
    }

    [TestCase]
    public void AGuestSeesItsHeroLeaveItsBodyAndWhatItStillNeeds()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [new DefinitionId("clankers"), new DefinitionId("snaggletooths")] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        Vector3 at = OpenGround.Near(host, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f), 9f);
        EntityId hero = MatchStaging.SpawnUnit(host, SideId.Orange, HeroIds.Grizzik, at);
        LeaveBody eject = ShippedAbilities.Effect<LeaveBody>(HeroIds.Grizzik);
        host.RunTicks(1);
        byte[] walking = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.SecondCombat, (at + new Vector3(4f, 0f, 0f)).ToNumerics())).Succeeded).IsTrue();
        byte[] ejected = LanTestHelper.SerializeLastTickForGuest(host);
        host.RunTicks(TickRate.TicksPerSecond);
        host.Simulation!.AddPile(ShippedGoods.Scrap, host.Simulation.GetUnit(hero).Position, eject.RebuildGoods, 120f);
        host.RunTicks(2);
        byte[] rebuilt = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, walking);
        input.HandleHotkey(Key.H, addHeld: false, guest);
        AssertThat(input.Selection.SelectedUnits.Single().Type).IsEqual(HeroIds.Grizzik);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, ejected);
        input._Process(0.0);
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        AssertThat(input.Selection.SelectedUnits.Single().Type).IsEqual(HeroIds.GrizzikOnFoot);
        AssertThat(panel.AbilityButtons.Single(button => button.Slot == AbilitySlot.SecondCombat).CooldownText).IsEqual($"-{eject.RebuildGoods}");
        AssertThat(nav.GetNode<Explosions>("MatchSystems/Explosions").Running.Single().Reach).IsEqual(eject.BlastRadius);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, rebuilt);
        input._Process(0.0);
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        AssertThat(input.Selection.SelectedUnits.Single().Type).IsEqual(HeroIds.Grizzik);
        AssertThat(panel.AbilityButtons.Single(button => button.Slot == AbilitySlot.SecondCombat).CooldownText).IsEqual(ShippedAbilities.Cooldown(HeroIds.Grizzik, AbilitySlot.SecondCombat));
    }

    [TestCase]
    public void AGuestSeesABarrelRollAndTheirSiteBeingTakenApart()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [new DefinitionId("snaggletooths"), new DefinitionId("clankers")] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        Vector3 at = OpenGround.Near(host, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f), 7f);
        EntityId fizz = MatchStaging.SpawnUnit(host, SideId.Cyan, HeroIds.Fizz, at);
        EntityId site = host.Simulation!.AddBuilding(SideId.Orange, BuildingIds.Turret, host.OnGround(at + new Vector3(3f, 0f, 0f)).ToNumerics(), underConstruction: true);
        host.RunTicks(2);
        host.Submit(MatchOrder.CastAbility(SideId.Cyan, fizz, AbilitySlot.Support, target: site));
        host.Submit(MatchOrder.CastAbility(SideId.Cyan, fizz, AbilitySlot.SecondCombat, (at + new Vector3(0f, 0f, 6f)).ToNumerics()));
        host.RunTicks(4);
        byte[] working = LanTestHelper.SerializeLastTickForGuest(host);
        host.RunTicks(5 * TickRate.TicksPerSecond);
        byte[] later = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        AbilityAreas areas = nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas");
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, working);
        AssertThat(guest.TryGetBuilding(site, out Building? shown)).IsTrue();
        AssertThat(shown!.ConditionIcon!.Visible).IsTrue();
        AssertThat(areas.Visuals.Count).IsEqual(1);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, later);
        AssertThat(areas.Visuals.Count).IsEqual(0);
    }

    [TestCase]
    public void AGuestChangesItsOathByTheNamesItWasOffered()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [new DefinitionId("clankers"), Orcs.Id] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(500, 500));
        LanTestHelper.PlaceOperational(host, SideId.Orange, Orcs.MootStone, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -9f));
        EntityId hero = MatchStaging.SpawnUnit(host, SideId.Orange, HeroIds.Ursha, OpenGround.Near(host, host.OrangeHq.GlobalPosition + new Vector3(0f, 0f, -16f), 3f));
        host.RunTicks(2);
        DefinitionId[] offers = [.. host.Simulation!.OathsOf(SideId.Orange)!.Offers];
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.Choose(SideId.Orange, offers[0])).Succeeded).IsTrue();
        host.RunTicks(1);
        byte[] sworn = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.Support, choice: 2)).Succeeded).IsTrue();
        host.RunTicks(1);
        byte[] changed = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        HumanPlayerInput input = nav.PlayerInput;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, sworn);
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        input.HandleHotkey(Key.H, addHeld: false, guest);
        input.HandleHotkey(GameActions.HeroSupport, addHeld: false, guest);
        panel.Refresh(input.Selection, guest.GetSide(SideId.Orange), guest);
        RuleDefinition rule = guest.Config!.GetRule(SideId.Orange, OathsRecord.Rule)!;
        AssertThat(panel.ChoiceButtons.Select(button => button.Text).ToArray()).IsEqual(offers.Skip(1).Select(oath => rule.SubjectOf(oath)!.DisplayName).ToArray());

        panel.ChoiceButtons[1].InvokeClick();
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat(received!.Slot).IsEqual(AbilitySlot.Support);
        AssertThat(received.Choice).IsEqual(2);

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, changed);
        AssertThat(guest.LastView!.SideOf(SideId.Orange)!.RuleStates[0].Subject).IsEqual(offers[2]);
        AssertThat(guest.LastView.Units.Single(unit => unit.Id == hero).Detail!.Hero!.Choices.Count).IsEqual(0);
    }

    [TestCase]
    public void AGuestDrumsSeesItsRhythmAndTheHorn()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [new DefinitionId("clankers"), Orcs.Id] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        Vector3 at = OpenGround.Near(host, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f), 6f);
        EntityId hero = MatchStaging.SpawnUnit(host, SideId.Orange, HeroIds.Skarn, at);
        EntityId friend = MatchStaging.SpawnUnit(host, SideId.Orange, Orcs.Cleaver, at + new Vector3(3f, 0f, 0f));
        host.RunTicks(1);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.FirstCombat)).Succeeded).IsTrue();
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.Support)).Succeeded).IsTrue();
        host.RunTicks(2);
        byte[] drumming = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, drumming);
        nav.PlayerInput.HandleHotkey(Key.H, addHeld: false, guest);
        panel.Refresh(nav.PlayerInput.Selection, guest.GetSide(SideId.Orange), guest);

        AssertThat(panel.AbilityButtons.Single(button => button.Slot == AbilitySlot.FirstCombat).IsLit).IsTrue();
        AssertThat(panel.AbilityButtons.Single(button => button.Slot == AbilitySlot.SecondCombat).BonusText).IsEqual(ShippedAbilities.Bonus(2f * ShippedAbilities.Effect<Rhythm>(HeroIds.Skarn).StepBonus));
        AssertThat(guest.LastView!.Units.Single(unit => unit.Id == friend).Conditions.HasFlag(UnitConditionFlags.AttacksFaster)).IsTrue();
        AssertThat(nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas").Visuals.Count).IsEqual(1);
    }

    [TestCase]
    public void AGuestSeesVexarraGrowBurnTheGroundSmellAndFlyOff()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [new DefinitionId("clankers"), new DefinitionId("cinderhoard")] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(500, 500, 500, 500));
        Vector3 at = OpenGround.Near(host, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f), 7f);
        EntityId hero = MatchStaging.SpawnUnit(host, SideId.Orange, HeroIds.Vexarra, at);
        VexarraStaging.StageDelivery(host, SideId.Cyan, host.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 8f));
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.FirstCombat, (at + new Vector3(5f, 0f, 0f)).ToNumerics())).Succeeded).IsTrue();
        host.RunTicks(2);
        byte[] burning = LanTestHelper.SerializeLastTickForGuest(host);
        EntityId deposit = host.Simulation!.Deposits.First(each => host.Simulation.Fog.IsDepositVisible(SideId.Orange, each.Id)).Id;
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.Support, target: deposit)).Succeeded).IsTrue();
        host.RunTicks(1);
        byte[] away = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, burning);
        AssertThat(guest.TryGetUnit(hero, out Unit? drawn)).IsTrue();
        AssertThat(drawn!.DrawnSize).IsEqual(1f);
        AbilityAreaVisual fire = nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas").Visuals.Values.Single();
        AssertThat(Mathf.Abs(fire.Rotation.Y - (Mathf.Pi * 0.5f))).IsLess(0.05f);
        AssertThat(nav.GetNode<ScentMarkers>("MatchSystems/ScentMarkers").Markers.Single().Text).IsEqual("Smells Ore");

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, away);
        AssertThat(guest.LastView!.TryGetUnit(hero, out _)).IsFalse();
        string? refusal = null;
        nav.PlayerInput.OrderRefused += text => refusal = text;
        nav.PlayerInput.HandleHotkey(Key.H, addHeld: false, guest);
        AssertThat(refusal).IsEqual($"Your Hero is back in {ShippedAbilities.WholeSeconds(ShippedAbilities.Effect<FetchFromDeposit>(HeroIds.Vexarra).AwaySeconds)} s");
    }

    [TestCase]
    public void AGuestSwingsBreaksABuildingAndSeesItStandStill()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [new DefinitionId("clankers"), new DefinitionId("blackquill")] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        Vector3 at = OpenGround.Near(host, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f), 7f);
        EntityId hero = MatchStaging.SpawnUnit(host, SideId.Orange, HeroIds.JackdawFinch, at);
        EntityId factory = host.Simulation!.AddBuilding(SideId.Cyan, BuildingIds.MetalFactory, host.OnGround(at + new Vector3(0f, 0f, -6f)).ToNumerics());
        host.RunTicks(5);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.FirstCombat, host.Simulation.GetBuilding(factory).Position)).Rejection).IsEqual(OrderRejection.None);
        host.RunTicks(3);
        byte[] swinging = LanTestHelper.SerializeLastTickForGuest(host);
        host.RunTicks(2 * TickRate.TicksPerSecond);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.Support, target: factory)).Succeeded).IsTrue();
        host.RunTicks(6 * TickRate.TicksPerSecond);
        byte[] broken = LanTestHelper.SerializeLastTickForGuest(host);

        MatchController guest = Play(NetworkRole.LanGuest, settings).MatchController;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, swinging);
        AssertThat(guest.TryGetUnit(hero, out Unit? drawn)).IsTrue();
        AssertThat(drawn!.IsDrawnFlying).IsTrue();

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, broken);
        AssertThat(drawn.IsDrawnFlying).IsFalse();
        AssertThat(guest.GetBuildings(SideId.Cyan).Single(building => building.Id == factory).ConditionIcon!.Visible).IsTrue();
    }

    [TestCase]
    public void AGuestLaysATrapSpendsItsHoardAndIsNotToldOfTheHostsTrap()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [Kobolds.Id, Kobolds.Id] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(wood: 160));
        Vector3 at = OpenGround.Near(host, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f), 7f);
        EntityId hero = MatchStaging.SpawnUnit(host, SideId.Orange, HeroIds.Skitch, at);
        EntityId rival = MatchStaging.SpawnUnit(host, SideId.Cyan, HeroIds.Skitch, at + new Vector3(4f, 0f, 0f));
        host.RunTicks(1);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.FirstCombat, (at + new Vector3(-4f, 0f, 0f)).ToNumerics())).Succeeded).IsTrue();
        host.Submit(MatchOrder.CastAbility(SideId.Cyan, rival, AbilitySlot.FirstCombat, (at + new Vector3(0f, 0f, 5f)).ToNumerics()));
        host.RunTicks(1);
        AssertThat(host.Simulation!.AbilityAreas.Count).IsEqual(2);
        byte[] laid = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        SelectionPanelView panel = nav.Hud!.SelectionView;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, laid);
        AbilityAreaVisual mine = nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas").Visuals.Values.Single();
        AssertThat(new Vector2(mine.Position.X - at.X + 4f, mine.Position.Z - at.Z).Length()).IsLess(0.5f);
        AssertThat(guest.LastView!.Units.Any(unit => unit.Id == rival)).IsTrue();

        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        nav.PlayerInput.HandleHotkey(Key.H, addHeld: false, guest);
        nav.PlayerInput.HandleHotkey(GameActions.HeroSecondCombat, addHeld: false, guest);
        nav.PlayerInput.HandleHotkey(GameActions.OfChoice(2)!, addHeld: false, guest);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat((received!.Slot, received.Choice)).IsEqual((AbilitySlot.SecondCombat, 2));
        AssertThat(panel.ChoiceButtons.Count).IsEqual(0);
    }

    [TestCase]
    public void AGuestJelliesAUnitSeesTheSwarmOnItsOwnAndHowLittleThatSees()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [Bees.Id, Bees.Id] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        Vector3 at = OpenGround.Near(host, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f), 7f);
        EntityId hero = MatchStaging.SpawnUnit(host, SideId.Orange, HeroIds.Amberlyn, at);
        EntityId worker = MatchStaging.SpawnUnit(host, SideId.Orange, Bees.Worker, at + new Vector3(-2f, 0f, 0f));
        EntityId rival = MatchStaging.SpawnUnit(host, SideId.Cyan, HeroIds.Amberlyn, at + new Vector3(4f, 0f, 0f));
        host.RunTicks(1);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.FirstCombat, target: worker)).Succeeded).IsTrue();
        host.Submit(MatchOrder.CastAbility(SideId.Cyan, rival, AbilitySlot.SecondCombat, target: worker));
        host.RunTicks(2);
        byte[] cast = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, cast);

        AssertThat(guest.LastView!.Units.Single(unit => unit.Id == worker).SightLimit).IsEqual(2f);
        AssertThat(guest.TryGetUnit(worker, out Unit? drawn)).IsTrue();
        AssertThat(drawn!.IsShownEnlarged).IsTrue();
        AssertThat(nav.GetNode<AbilityAreas>("MatchSystems/AbilityAreas").Visuals.Count).IsEqual(1);
    }

    /// <summary>The Guest's own factory is spoiled in front of its eyes, and it reads the Stockpile of the Host by its own Hero.</summary>
    [TestCase]
    public void AGuestReadsTheHostsStockpileAndHearsOfACounterfeitOnlyWhenTheBatchIsDone()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [Crows.Id, new DefinitionId("clankers")] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        MatchStaging.SetGoods(host, SideId.Cyan, ShippedGoods.Of(wood: 77));
        MatchStaging.SetGoods(host, SideId.Orange, ShippedGoods.Of(wood: 100, ore: 100));
        Vector3 at = OpenGround.Near(host, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f), 7f);
        MatchStaging.SpawnUnit(host, SideId.Orange, HeroIds.Corvina, at);
        EntityId rival = MatchStaging.SpawnUnit(host, SideId.Cyan, HeroIds.Corvina, at + new Vector3(2f, 0f, 0f));
        host.Simulation!.AddBuilding(SideId.Cyan, BuildingIds.Turret, (at + new Vector3(-5f, 0f, 0f)).ToNumerics());
        EntityId factory = host.Simulation.AddBuilding(SideId.Orange, BuildingIds.MetalFactory, (at + new Vector3(5f, 0f, 0f)).ToNumerics());
        host.RunTicks(1);
        host.Submit(MatchOrder.CastAbility(SideId.Cyan, rival, AbilitySlot.Support, target: factory));
        host.RunTicks(1);
        AssertThat(host.Simulation.GetUnit(rival).Hero!.CooldownOf(AbilitySlot.Support)).IsGreater(0f);
        byte[] cast = LanTestHelper.SerializeLastTickForGuest(host);
        while (!host.LastTick!.Events.OfType<BatchSpoiled>().Any())
        {
            host.RunTicks(1);
        }

        byte[] done = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, cast);
        AssertThat(guest.LastView!.SideOf(SideId.Cyan)!.Goods!.Value[ShippedGoods.Wood]).IsEqual(77);
        AssertThat(guest.LastView.Buildings.Single(building => building.Id == factory).Conditions).IsEqual(BuildingConditionFlags.None);
        AssertThat(nav.Hud!.TheftNotice.IsVisible).IsFalse();

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, done);
        AssertThat(nav.Hud.TheftNotice.Button.Text).StartsWith("Counterfeit: ");
    }

    [TestCase]
    public void AGuestLancesATargetAndSeesItsUnitsTauntedByTheHostsHero()
    {
        MatchSettings settings = MatchSettings.Default with { Seats = MatchSeats.HostVsGuest, Factions = [Bees.Id, Bees.Id] };
        MatchController host = Play(NetworkRole.LanHost, settings).MatchController;
        Vector3 at = OpenGround.Near(host, host.OrangeHq!.GlobalPosition + new Vector3(0f, 0f, -12f), 7f);
        EntityId hero = MatchStaging.SpawnUnit(host, SideId.Orange, HeroIds.Bumble, at);
        EntityId rival = MatchStaging.SpawnUnit(host, SideId.Cyan, HeroIds.Bumble, at + new Vector3(4f, 0f, 0f));
        host.RunTicks(1);
        byte[] before = LanTestHelper.SerializeLastTickForGuest(host);
        host.Submit(MatchOrder.CastAbility(SideId.Cyan, rival, AbilitySlot.SecondCombat));
        host.RunTicks(2);
        byte[] taunted = LanTestHelper.SerializeLastTickForGuest(host);
        AssertThat(LanTestHelper.SubmitAsGuest(host, SideId.Orange, MatchOrder.CastAbility(SideId.Orange, hero, AbilitySlot.FirstCombat, target: rival)).Succeeded).IsTrue();
        host.RunTicks(TickRate.TicksPerSecond / 2);
        byte[] landed = LanTestHelper.SerializeLastTickForGuest(host);

        NavSceneRoot nav = Play(NetworkRole.LanGuest, settings);
        MatchController guest = nav.MatchController;
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, before);
        AssertThat(ConditionsOf(hero).HasFlag(UnitConditionFlags.Taunted)).IsFalse();
        MatchOrder? received = null;
        LanTestHelper.Partners[0].OrderReceived += (_, reader) => received = OrderCodec.Read(reader).Order;
        AssertThat(guest.TryGetUnit(rival, out Unit? target)).IsTrue();
        nav.PlayerInput.HandleHotkey(Key.H, addHeld: false, guest);
        nav.PlayerInput.UseAbility(AbilitySlot.FirstCombat);
        nav.PlayerInput.ConfirmAim(target, Vector3.Zero, Vector2.Zero);
        AssertThat(LanTestHelper.PumpLoopback(() => received != null)).IsTrue();
        AssertThat((received!.Slot, received.Target)).IsEqual((AbilitySlot.FirstCombat, rival));

        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, taunted);
        AssertThat(ConditionsOf(hero).HasFlag(UnitConditionFlags.Taunted)).IsTrue();
        LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, landed);
        AssertThat(ConditionsOf(rival).HasFlag(UnitConditionFlags.Stunned)).IsTrue();

        UnitConditionFlags ConditionsOf(EntityId unit) => guest.LastView!.Units.Single(view => view.Id == unit).Conditions;
    }

    private NavSceneRoot Play(NetworkRole role, MatchSettings? settings = null)
    {
        LanTestHelper.CleanupLanAndUi(_sceneHost);
        NavSceneRoot nav = settings == null
            ? LanTestHelper.CreateLanMatchScene(role, out Node3D created)
            : LanTestHelper.CreateLanMatchScene(role, out created, settings, SideId.Orange);
        _sceneHost = created;
        return nav;
    }
}

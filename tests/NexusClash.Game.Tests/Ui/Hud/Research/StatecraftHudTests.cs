using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.Assembly;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Hud.Statecraft;
using NexusClash.World;
using NexusClash.World.Statecraft;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Research;

/// <summary>What a Side does about others has its buttons at the buildings of both, and shows on the Map.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class StatecraftHudTests
{
    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void AnEarIsBoughtAtARivalsBuildingAndAFoundOneIsToldWhatToSay()
    {
        Begin("paid_ears");
        Building mill = Add(SideId.Orange, "sawmill");
        SettlementBar bar = Select(mill);
        AssertThat(bar.Actions.Select(action => action.Text)).ContainsExactly("Buy an ear");
        bar.ButtonOf(0).InvokeClick();
        _match.RunTicks(1);
        AssertThat(Select(mill).StatusText).StartsWith("Your ear");
        AssertThat(Ears.Shown).Contains(mill.Id);

        Building own = Add(SideId.Cyan, "sawmill", 9f, 6f);
        _match.Simulation!.StageTechnologies(SideId.Orange, new DefinitionId("paid_ears"));
        _match.Submit(MatchOrder.BuyEar(SideId.Orange, own.Id));
        _match.RunTicks(1);
        AssertThat(Ears.Shown).NotContains(own.Id);
        Select(own).ButtonOf(0).InvokeClick();
        _match.RunTicks(1);
        AssertThat(Ears.Shown).Contains(own.Id);
        AssertThat(Select(own).StatusText).EndsWith("the truth");
        Select(own).ButtonOf(2).InvokeClick();
        _match.RunTicks(1);
        AssertThat(Select(own).StatusText).EndsWith("nothing");
    }

    [TestCase]
    public void AMarketPostOpensAsAPortAndClosesAgain()
    {
        Begin("free_port");
        Building post = Add(SideId.Cyan, "market_post");
        Press(post, "Open the port");
        AssertThat(Ports.Shown).ContainsExactly(post.Id);
        Press(post, "Close the port");
        AssertThat(Ports.Shown).IsEmpty();
    }

    [TestCase]
    public void AVoteIsCalledAtTheTableAndAnsweredOnTheCard()
    {
        Begin("the_assembly");
        Building table = Add(SideId.Cyan, "assembly_table");
        AssertThat(_nav.Hud!.AssemblyCard.Visible).IsFalse();
        Press(table, "No attacks on roads");
        AssemblyCard card = _nav.Hud.AssemblyCard;
        card.Refresh();
        AssertThat(card.LawName).IsEqual("No attacks on roads");
        AssertThat(card.VotesText).IsEqual("Yes: Cyan");
        AssertThat(card.YesButton.Disabled).IsTrue();
        card.NoButton.InvokeClick();
        _match.RunTicks(1);
        card.Refresh();
        AssertThat(card.VotesText).IsEqual("No: Cyan");
        AssertThat(UiTestHelper.FindAllOfType<AssemblyVisuals>(table).Single().ShowsLaw).IsTrue();
    }

    /// <summary>The build bar then offers what either of the two may have, and the panel of the colony shows its own way to the next Tier.</summary>
    [TestCase]
    public void ASecondHqBecomesAColonyWithAFlagAndATierOfItsOwn()
    {
        Begin("daughter_colony", "boiler_houses");
        Building second = Add(SideId.Cyan, "elaran_hq", z: 22f);
        DefinitionId wheel = new("great_wheel");
        AssertThat(_match.MayMake(SideId.Cyan, wheel).IsAllowed).IsFalse();
        Press(second, "Colony with Wind and Water");
        AssertThat(second.WorkSigns!.IsColonyShown).IsTrue();
        AssertThat(_match.MayMake(SideId.Cyan, wheel).IsAllowed).IsTrue();
        AssertThat(_match.LockTextOf(SideId.Cyan, wheel, place: _match.PlayerHq!.GlobalPosition.ToNumerics())).IsNotNull();
        AssertThat(Select(second).Actions.Select(action => action.Text)).NotContains("Found a colony");
        TierBar tiers = _nav.Hud!.SelectionView.TierBar;
        AssertThat(tiers.TitleText).Contains("Wind and Water");
        AssertThat(tiers.StartButton.IsVisibleInTree()).IsTrue();
    }

    private void Press(Building building, string text)
    {
        SettlementBar bar = Select(building);
        bar.ButtonOf(bar.Actions.Select(action => action.Text).ToList().IndexOf(text)).InvokeClick();
        _match.RunTicks(1);
    }

    private PortViews Ports => UiTestHelper.FindAllOfType<PortViews>(_nav).Single();

    private EarViews Ears => UiTestHelper.FindAllOfType<EarViews>(_nav).Single();

    private Building Add(SideId side, string building, float x = 9f, float z = 0f)
    {
        EntityId id = MatchStaging.AddFinished(_match, side, new DefinitionId(building), OpenGround.Near(_match, _match.PlayerHq!.GlobalPosition + new Vector3(x, 0f, z), 2f));
        _match.RunTicks(1);
        AssertThat(_match.TryGetBuilding(id, out Building? added)).IsTrue();
        return added!;
    }

    private void Begin(params string[] technologies)
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Factions = [new("elarans"), new("clankers")] }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.Simulation!.StageTechnologies(SideId.Cyan, [.. technologies.Select(id => new DefinitionId(id))]);
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            _match.Simulation.StageGoods(_match.Simulation.StartingHqOf(side), StoreRole.Depot, [new GoodAmount(new DefinitionId("planks"), 60)]);
        }

        _match.RunTicks(1);
    }

    private SettlementBar Select(Building building)
    {
        _nav.PlayerInput.Selection.SelectSingleBuilding(building);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel.StatecraftBar;
    }
}

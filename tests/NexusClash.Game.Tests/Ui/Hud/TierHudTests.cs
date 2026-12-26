using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World.Landmarks;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud;

/// <summary>In Long Combined the player grows the HQ from its Info card, and the build bar says which Tier a building waits for.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class TierHudTests
{
    private static readonly DefinitionId _elarans = new("elarans");

    private Node3D? _host;
    private NavSceneRoot _nav = null!;
    private MatchController _match = null!;
    private Building _hq = null!;

    [BeforeTest]
    public void SetUp()
    {
        SceneRoutes.UseMatchSettings(PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242, Factions = [_elarans, _elarans] }, new DefinitionId("long_combined")));
        _nav = UiTestHelper.CreateMatchScene(out _host);
        _match = _nav.MatchController;
        _match.SetBotEnabled(false);
        _match.RunTicks(1);
        _hq = _match.PlayerHq!;
    }

    [AfterTest]
    public void TearDown() => UiTestHelper.CleanupUiSingletonsAndHost(_host!);

    [TestCase]
    public void ThePlayerPutsABillOnTheHqChoosesALineAndSeesItCloseAndGrow()
    {
        _match.Simulation!.StageSafeStorms(SideId.Cyan, storms: 1);
        TierBar bar = Select();
        TierLook before = _hq.TierLook!;
        bar.StartButton.InvokeClick();
        _match.RunTicks(1);
        BuildRights rights = _match.Definitions!.RightsOf(_elarans, _match.Config.Mode);
        ValueList<BillLineRecord> bill = rights.Tiers[1].Bill;
        int line = bill.ToList().FindIndex(entry => entry.Choices.Count > 1);
        GoodAmount other = bill[line].Choices[1];

        BillRow row = Select().Lines[line];
        AssertThat(row.Good).IsEqual(bill[line].Choices[0].Good);
        row.Others[0].InvokeClick();
        _match.RunTicks(1);
        MatchStaging.AddGoods(_match, _hq.Id, StoreRole.Bill, [other with { Amount = 1 }]);
        _match.RunTicks(1);
        AssertThat(Select().Lines[line].Good).IsEqual(other.Good);
        AssertThat(row.AmountText).Contains($"1/{other.Amount}");

        MatchStaging.AddGoods(_match, _hq.Id, StoreRole.Bill, [.. bill.Select((entry, i) => i == line ? other with { Amount = other.Amount - 1 } : entry.Choices[0])]);
        _match.RunTicks(2);
        AssertThat(Select().Lines).IsEmpty();
        AssertThat(bar.StartButton.IsVisibleInTree()).IsFalse();
        AssertThat(_nav.Hud!.NewsNotice.IsVisible).IsTrue();
        AssertThat(_hq.ShowsTierScaffold).IsTrue();

        MatchStaging.SetTier(_match, SideId.Cyan, 1);
        _match.RunTicks(1);
        AssertThat(Select().TitleText).Contains(_match.Config.TierNameOf(SideId.Cyan, 1));
        AssertThat(_hq.TierLook).IsNotSame(before);
        AssertThat(_hq.ShowsTierScaffold).IsFalse();
    }

    /// <summary>What a Tier gives and what it asks for good is on the card before the player begins, not in a tooltip. What it needs only once isn't promised as lasting.</summary>
    [TestCase]
    public void TheCardSaysWhatTheNextTierOpensAndWhatItsPeopleExpectFromThenOn()
    {
        MatchStaging.SetTier(_match, SideId.Cyan, 1);
        _match.RunTicks(1);
        TierRecord next = _match.Definitions!.RightsOf(_elarans, _match.Config.Mode).Tiers[2];
        int comforts = next.Needs.Single(need => need.Kind == TierNeedKind.Comforts).Amount;
        DefinitionId opened = _match.Config.BuildableBy(SideId.Cyan).First(id => _match.MayMake(SideId.Cyan, id, true) is { IsAllowed: false, Tier: 2 });

        string promise = Select().PromiseText;
        AssertThat(promise).Contains(_match.Config.Buildings.Find(opened)!.DisplayName);
        AssertThat(promise).Contains($"{comforts} comfort");

        Select().StartButton.InvokeClick();
        _match.RunTicks(1);
        AssertThat(Select().PromiseText).IsEmpty();
    }

    [TestCase]
    public void ALockedCardNamesItsTierAndCannotBePlacedUntilTheHqGrows()
    {
        DefinitionId locked = _match.Config.BuildableBy(SideId.Cyan).First(id => !_match.MayMake(SideId.Cyan, id, true).IsAllowed);
        BuildBarView bar = _nav.Hud!.BuildBar;
        int page = _match.Config.BuildMenuOf(SideId.Cyan).PageOf(locked);
        bar.ShowPage(page);
        _nav.Hud.RefreshBuildMenuVisuals();
        BuildCard card = bar.Cards.First(shown => shown.Type == locked);
        int tier = _match.MayMake(SideId.Cyan, locked, true).Tier;
        AssertThat(card.LockText).IsEqual(_match.Config.TierNameOf(SideId.Cyan, tier));
        _nav.PlacementController.BeginPlacement(locked);
        AssertThat(_nav.PlacementController.IsPlacing).IsFalse();

        MatchStaging.SetTier(_match, SideId.Cyan, tier);
        _match.RunTicks(1);
        _nav.Hud.RefreshBuildMenuVisuals();
        AssertThat(card.LockText).IsEmpty();
        _nav.PlacementController.BeginPlacement(locked);
        AssertThat(_nav.PlacementController.IsPlacing).IsTrue();
        _nav.PlacementController.CancelPlacement();
    }

    [TestCase]
    public void OnlyTheTowerOfARivalsTownLooksOutOfTheFog()
    {
        TowersInFog towers = _nav.GetNode<TowersInFog>("MatchSystems/TowersInFog");
        MatchStaging.SetTier(_match, SideId.Orange, 1);
        _match.RunTicks(TickRate.TicksPerSecond);
        AssertThat(towers.Shown.Count()).IsEqual(0);

        MatchStaging.SetTier(_match, SideId.Orange, 2);
        MatchStaging.SetTier(_match, SideId.Cyan, 2);
        _match.RunTicks(TickRate.TicksPerSecond);
        EntityId hq = _match.Simulation!.Buildings.Single(building => building.Side == SideId.Orange).Id;
        AssertThat(towers.Shown).ContainsExactly(hq);
        AssertThat(_match.TryGetBuilding(hq, out _)).IsFalse();
    }

    private TierBar Select()
    {
        _nav.PlayerInput.Selection.SelectSingleBuilding(_hq);
        SelectionPanelView panel = _nav.Hud!.SelectionView;
        panel.Refresh(_nav.PlayerInput.Selection, _match.GetSide(SideId.Cyan), _match);
        return panel.TierBar;
    }
}

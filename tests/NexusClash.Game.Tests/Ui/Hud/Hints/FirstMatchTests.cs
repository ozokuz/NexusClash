using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Weather;
using NexusClash.Tests.Shared;
using NexusClash.Tools;
using NexusClash.Ui.Hud.Hints;
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Kit;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Hud.Hints;

/// <summary>What the first match of a mode tells the player, and what they hear of Short Economy.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class FirstMatchTests
{
    private static readonly DefinitionId _warehouse = new("warehouse");

    private BuyoutRules? _rules;
    private IDisposable? _settings;
    private Node3D? _host;

    [BeforeTest]
    public void SetUp()
    {
        _rules = new BuyoutRules();
        _settings = UiTestHelper.UseIsolatedSettings("user://first_match_test.cfg");
    }

    [AfterTest]
    public void TearDown()
    {
        EndMatch();
        TestSceneRoutes.Reset();
        _settings?.Dispose();
        _rules?.Dispose();
    }

    [TestCase]
    public void EachHintComesAtItsMomentAndNeverAgain()
    {
        AssertThat(string.Join(", ", PlayThroughTheMoments())).IsEqual("Your first Claim, Your first sale, Your first Charter, The first Final Call");
        EndMatch();

        // The next match, after a restart of the game.
        GameSettings settings = GameSettings.From(null)!;
        settings.Reload();
        AssertThat(PlayThroughTheMoments().Any(title => title.Length > 0)).IsFalse();
        EndMatch();

        // Whoever turned hints off gets none, and all of them once they are back.
        settings.ForgetHints();
        settings.Hints.Value = false;
        AssertThat(PlayThroughTheMoments().Any(title => title.Length > 0)).IsFalse();
        EndMatch();
        settings.Hints.Value = true;
        AssertThat(PlayThroughTheMoments().All(title => title.Length > 0)).IsTrue();
    }

    [TestCase]
    public async Task AHintPointsToTheButtonOfItsPanelAndAClickOnItOpensThat()
    {
        NavSceneRoot nav = Start();
        FirstMatchHints hints = nav.Hud!.Hints;
        UiButton button = nav.Hud.Panels.ButtonOf(HudPanelTable.Market);
        AssertThat(button.ThemeTypeVariation.ToString()).IsNotEqual(UiStyles.PanelHintButton);

        hints.HearSale();
        AssertThat(button.ThemeTypeVariation.ToString()).IsEqual(UiStyles.PanelHintButton);
        AssertThat(nav.Hud.Panels[HudPanelTable.Market].WantsAttention).IsFalse();
        for (int i = 0; i < 4; i++)
        {
            await nav.ToSignal(nav.GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        AssertThat(hints.Panel.GetChildren().OfType<UiTooltipTrigger>().Count()).IsEqual(1);

        // In the middle of its text.
        Vector2 at = hints.Panel.GetGlobalRect().GetCenter();
        foreach (bool isPressed in new[] { true, false })
        {
            nav.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = isPressed, Position = at, GlobalPosition = at }, inLocalCoords: true);
        }

        AssertThat(nav.Hud.Panels.IsOpen(HudPanelTable.Market)).IsTrue();
        nav.Hud.Panels.Close(HudPanelTable.Market);
        hints.CloseButton.InvokeClick();
        AssertThat(button.ThemeTypeVariation.ToString()).IsNotEqual(UiStyles.PanelHintButton);
    }

    /// <summary>Of a Scheme that is still to be found the player hears nothing, as a hint would give it away.</summary>
    [TestCase]
    public void TheFirstTellAuctionAndForecastAreExplainedButNoHiddenScheme()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        FirstMatchHints hints = nav.Hud!.Hints;
        DefinitionId strike = new("strike");
        DefinitionId books = new("leaked_books");
        EntityId factory = match.Simulation!.AddBuilding(SideId.Cyan, BuildingIds.RobotFactory, match.PlayerHq!.GlobalPosition.ToNumerics() + new System.Numerics.Vector3(9f, 0f, 0f));
        match.RunTicks(1);
        hints.CloseButton.InvokeClick(); // The factory took a Claim.
        match.Simulation.GiveScheme(SideId.Orange, books);
        match.Simulation.GiveScheme(SideId.Orange, strike);

        match.Submit(MatchOrder.PlaySchemeOnSide(SideId.Orange, books, SideId.Cyan));
        match.RunTicks(2);
        AssertThat(match.LastView!.Tells.Count).IsEqual(1);
        AssertThat(hints.Title).IsEmpty();

        MatchStaging.SpawnUnit(match, SideId.Orange, UnitIds.Worker, match.PlayerHq.GlobalPosition + new Vector3(13f, 0f, 0f));
        match.RunTicks(1);
        match.Submit(MatchOrder.PlayScheme(SideId.Orange, strike, factory));
        match.RunTicks(2);
        AssertThat(hints.Title).IsEqual("The first Tell");
        hints.CloseButton.InvokeClick();

        HashSet<string> later = [];
        for (int second = 0; second < 700 && later.Count < 2; second++)
        {
            match.RunTicks(TickRate.TicksPerSecond);
            if (hints.IsVisible)
            {
                later.Add(hints.Title);
                hints.CloseButton.InvokeClick();
            }
        }

        AssertThat(later).ContainsExactlyInAnyOrder("The first auction", "The first forecast");
    }

    [TestCase]
    public void ASaleByHandIsHeardAndOneByALineIsNot()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        List<AudioCue> heard = Listen(match);
        DefinitionId good = GoodInStock(match);

        match.Submit(MatchOrder.SetSellLine(SideId.Cyan, good, 0, default));
        int stock = match.GoodsOf(SideId.Cyan)[good];
        match.RunTicks(10 * TickRate.TicksPerSecond);
        AssertThat(match.GoodsOf(SideId.Cyan)[good]).IsLess(stock);
        AssertThat(heard).NotContains(AudioCue.Sale);

        SellByHand(nav);
        AssertThat(heard).Contains(AudioCue.Sale);
    }

    [TestCase]
    public void APlayerHearsWhatHappensToTheirSharesAndToSides()
    {
        MatchController match = Start().MatchController;
        List<AudioCue> heard = Listen(match);

        match.Submit(SideId.Orange, MatchOrder.BuyShare(SideId.Orange, SideId.Lime, null, Credits.Of(100)));
        match.RunTicks(2);
        AssertThat(heard).NotContains(AudioCue.ShareBought);
        match.Submit(SideId.Orange, MatchOrder.BuyShare(SideId.Orange, SideId.Cyan, null, Credits.Of(100)));
        match.RunTicks(2);
        AssertThat(heard).Contains(AudioCue.ShareBought).NotContains(AudioCue.Bell);

        BuyoutRules.StartFinalCall(match, SideId.Lime, SideId.Orange);
        AssertThat(heard).Contains(AudioCue.Bell).NotContains(AudioCue.Buyout);
        match.RunTicks(BuyoutRules.FinalCallSeconds * TickRate.TicksPerSecond);
        AssertThat(heard).Contains(AudioCue.Buyout);
    }

    /// <summary>A Robot doesn't eat or breathe, and its first minutes look the same otherwise: no hint speaks of what it doesn't need. A Breakthrough may come by chance, by what the Map shows, and isn't told of here.</summary>
    [TestCase("elarans", "mineral_planet", "The first Omen, Your first Settlement, The first who is out of air, The first who is hungry")]
    [TestCase("clankers", "mineral_planet", "The first Omen, Your first Version 2.0")]
    public void AColonyIsToldOnlyOfWhatItsPeopleNeed(string faction, string world, string expected)
    {
        NavSceneRoot nav = StartColony(faction, world);
        MatchController match = nav.MatchController;
        FirstMatchHints hints = nav.Hud!.Hints;
        MatchStaging.SetGoods(match, SideId.Cyan, []);
        List<string> told = [];
        MatchStaging.SetWeather(match, WeatherPhase.Omen, 60f);
        Read();
        MatchStaging.SetWeather(match, WeatherPhase.Calm, 300f, number: 2);
        MatchStaging.SetTier(match, SideId.Cyan, 1);
        Read();
        EntityId far = MatchStaging.SpawnUnit(match, SideId.Cyan, new DefinitionId(faction == "clankers" ? "worker" : "human_worker"), Vector3.Zero);
        match.Simulation!.StageAir(far, 7f);
        for (int second = 0; second < 260; second++)
        {
            Read();
            match.RunTicks(TickRate.TicksPerSecond);
        }

        AssertThat(string.Join(", ", told)).IsEqual(expected);

        void Read()
        {
            match.RunTicks(1);
            if (hints.IsVisible)
            {
                AssertThat(hints.Text).NotContains("{");
                if (hints.Title != "The first Breakthrough")
                {
                    told.Add(hints.Title);
                }

                hints.CloseButton.InvokeClick();
            }
        }
    }

    /// <summary>Each at its moment: the first technology that is studied, the first deed that makes one cheaper, and the first fork, before either way is taken.</summary>
    [TestCase]
    public void ResearchIsExplainedAtTheFirstStudyBreakthroughAndFork()
    {
        NavSceneRoot nav = StartColony("elarans", "forest_world");
        MatchController match = nav.MatchController;
        FirstMatchHints hints = nav.Hud!.Hints;
        MatchStaging.SetWeather(match, WeatherPhase.Calm, 300f);
        Vector3 hq = match.PlayerHq!.GlobalPosition;
        float inward = hq.X < 0f ? 1f : -1f;
        EntityId hall = MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("study_hall"), hq + new Vector3(10f * inward, 0f, 0f));
        match.RunTicks(TickRate.TicksPerSecond);
        AssertThat(hints.IsVisible).IsFalse();

        match.Submit(MatchOrder.Study(SideId.Cyan, hall, new DefinitionId("waystations")));
        AssertThat(Next()).IsEqual("Your first study");

        // Four of one type are the deed of Standard Patterns.
        for (int i = 0; i < 4; i++)
        {
            MatchStaging.AddFinished(match, SideId.Cyan, new DefinitionId("sawmill"), hq + new Vector3((18f + (5f * i)) * inward, 0f, 0f));
        }

        AssertThat(Next()).IsEqual("The first Breakthrough");

        match.Simulation!.StageTechnologies(SideId.Cyan, new DefinitionId("swing_crews"));
        MatchStaging.SetTier(match, SideId.Cyan, 1);
        AssertThat(Next()).IsEqual("Your first Settlement");
        AssertThat(Next()).IsEqual("The first fork");

        string Next()
        {
            for (int second = 0; second < 5 && !hints.IsVisible; second++)
            {
                match.RunTicks(TickRate.TicksPerSecond);
            }

            string title = hints.Title;
            AssertThat(hints.Text).NotContains("{");
            hints.CloseButton.InvokeClick();
            return title;
        }
    }

    private List<string> PlayThroughTheMoments()
    {
        NavSceneRoot nav = Start();
        MatchController match = nav.MatchController;
        FirstMatchHints hints = nav.Hud!.Hints;
        List<string> shown = [];
        AssertThat(hints.IsVisible).IsFalse();

        MatchStaging.SetGoods(match, SideId.Cyan, match.Config.GetBuildingCost(_warehouse));
        AssertThat(LandStaging.Stake(match, SideId.Cyan, _warehouse, match.PlayerHq!.GlobalPosition + new Vector3(8f, 0f, 0f))).IsNotNull();
        match.RunTicks(1);
        Read();

        SellByHand(nav);
        Read();

        LandRecord land = match.Definitions!.ModeOrDefault(match.Config.Mode).Economy!.Land!;
        MatchStaging.SetGoods(match, SideId.Cyan, land.Charters[0].Goods);
        OrderRejection? refusal = null;
        match.Submit(SideId.Cyan, MatchOrder.RaiseCharter(SideId.Cyan), outcome => refusal = outcome.Rejection);
        match.RunTicks(1);
        AssertThat(refusal).IsEqual(OrderRejection.None);
        Read();

        BuyoutRules.StartFinalCall(match, SideId.Orange, SideId.Lime);
        Read();
        return shown;

        void Read()
        {
            shown.Add(hints.Title);
            if (hints.IsVisible)
            {
                hints.CloseButton.InvokeClick();
            }

            AssertThat(hints.IsVisible).IsFalse();
        }
    }

    private NavSceneRoot Start()
    {
        SceneRoutes.UseMatchSettings(WithoutWilds(BuyoutRules.FreeForAll(SeatOccupant.Host, SeatOccupant.Bot, SeatOccupant.Bot)));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        nav.MatchController.RunTicks(1);
        return nav;
    }

    private NavSceneRoot StartColony(string faction, string world)
    {
        DefinitionId played = new(faction);
        MatchSettings settings = PresetLibrary.BuiltIn.ApplyMode(MatchSettings.Default with { MapSeed = 4242 }, new DefinitionId("long_combined")) with { Environment = new DefinitionId(world), Factions = [played, played] };
        SceneRoutes.UseMatchSettings(WithoutWilds(settings with { Map = settings.Fit(settings.Map) }));
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D created);
        _host = created;
        nav.MatchController.SetBotEnabled(false);
        nav.MatchController.RunTicks(1);
        return nav;
    }

    /// <summary>No Glades, Map events or peoples: <see cref="WildsHintTests"/> has their hints, and where they lie would decide what these matches show.</summary>
    private static MatchSettings WithoutWilds(MatchSettings settings) => settings with { Glades = GladeAmount.Off, Economy = settings.Economy with { Events = settings.Economy.Events with { Pace = EventPace.Off } } };

    private void EndMatch()
    {
        if (_host != null)
        {
            UiTestHelper.CleanupUiSingletonsAndHost(_host);
        }

        _host = null;
    }

    private static List<AudioCue> Listen(MatchController match)
    {
        List<AudioCue> heard = [];
        NexusClashAudio audio = NexusClashAudio.From(match)!;
        audio.ResetPlayCounts();
        audio.CuePlayed += heard.Add;
        match.TreeExiting += () => audio.CuePlayed -= heard.Add;
        return heard;
    }

    private static DefinitionId GoodInStock(MatchController match) =>
        match.LastView!.Market!.Goods.First(each => match.GoodsOf(SideId.Cyan)[each.Good] > 10).Good;

    private static void SellByHand(NavSceneRoot nav)
    {
        MatchController match = nav.MatchController;
        MatchStaging.SetGoods(match, SideId.Cyan, ShippedGoods.Of(50, 50, 50, 50));
        nav.Hud!.Market.Pick(GoodInStock(match));
        nav.Hud.Market.Refresh();
        nav.Hud.Market.GoodPanel.SellFewButton.InvokeClick();
        match.RunTicks(1);
    }
}

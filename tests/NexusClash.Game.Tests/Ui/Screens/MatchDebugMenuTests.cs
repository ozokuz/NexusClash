using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Victory;
using NexusClash.Systems.Replays;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Units;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Tests.Systems.Replays;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// The F3 debug menu's tools are orders for the local Side that the Solo Replay records, or start a match in any
/// Match mode and Environment. A Replay being played takes no orders at all.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchDebugMenuTests
{
    [TestCase]
    public void TheDebugToolsGiveOrdersForTheLocalSideThatTheReplayRecords()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        var menu = MatchDebugMenu.Instantiate();
        try
        {
            MatchController match = nav.MatchController;
            match.SetBotEnabled(false);
            host.AddChild(menu);
            menu.Open(match);
            int unitsBefore = UnitsOf(match);

            menu.SpawnUnit(UnitIds.CombatRobot);
            PickItem(menu.GoodChoice, "Metal");
            GoodAmounts goodsBefore = match.GoodsOf(match.LocalSide);
            menu.OnAddGoodsPressed();
            GoodAmounts goods = match.GoodsOf(match.LocalSide);
            AssertThat(goods[new DefinitionId("metal")]).IsGreater(goodsBefore[new DefinitionId("metal")]);
            AssertThat(goods[new DefinitionId("wood")]).IsEqual(goodsBefore[new DefinitionId("wood")]);
            menu.OnExploreMapPressed();

            AssertThat(UnitsOf(match)).IsEqual(unitsBefore + 1);
            EntityId spawned = NewestUnitOf(match);
            AssertThat(match.TryGetUnit(spawned, out _)).IsTrue();
            List<MatchOrderKind> recorded = new();
            foreach (AppliedOrder applied in match.Recorder!.Orders)
            {
                AssertThat(applied.Order.Side).IsEqual(match.LocalSide);
                recorded.Add(applied.Order.Kind);
            }

            AssertThat(recorded).ContainsExactly(MatchOrderKind.DebugSpawnUnit, MatchOrderKind.DebugAddGoods, MatchOrderKind.DebugExploreMap);
        }
        finally
        {
            menu.QueueFree();
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase]
    public void AnyModeAndEnvironmentStartWithTheSameSettingsAndArePlayed()
    {
        DefinitionId longCombined = new("long_combined");
        DefinitionId mineralPlanet = new("mineral_planet");
        Node3D? host = null;
        SceneRoutes.UseMatchSettings(MatchSettings.Default with { StartingResources = StartingResourcesLevel.Plentiful, MapSeed = 4242 });
        SceneRoutes.SceneChanger = _ => { };
        var menu = MatchDebugMenu.Instantiate();
        try
        {
            NavSceneRoot nav = UiTestHelper.CreateMatchScene(out host);
            host.AddChild(menu);
            menu.Open(nav.MatchController);
            PickItem(menu.ModeChoice, "Long Combined");
            PickItem(menu.EnvironmentChoice, "Mineral Planet");
            menu.OnStartMatchPressed();
            MatchSettings started = SceneRoutes.CurrentMatchSettings;
            AssertThat(started.StartingResources).IsEqual(StartingResourcesLevel.Plentiful);

            // The clean-up resets the settings, so hand them to the next match scene again.
            UiTestHelper.CleanupUiSingletonsAndHost(host);
            SceneRoutes.UseMatchSettings(started);

            nav = UiTestHelper.CreateMatchScene(out host);

            AssertThat(nav.MatchController.Simulation!.Mode.Id).IsEqual(longCombined);
            AssertThat(nav.MatchController.Simulation!.Environment.Id).IsEqual(mineralPlanet);
            nav.MatchController.RunTicks(30);
            AssertThat(nav.MatchController.Recorder!.Finish(EmptyHeader()).Header.Mode).IsEqual(longCombined);
        }
        finally
        {
            SceneRoutes.SceneChanger = null;
            TestSceneRoutes.Reset();
            UiTestHelper.CleanupUiSingletonsAndHost(host!);
        }
    }

    /// <summary>Picks the item named <paramref name="name"/>, which has to be there.</summary>
    private static void PickItem(OptionButton choice, string name)
    {
        for (int i = 0; i < choice.ItemCount; i++)
        {
            if (choice.GetItemText(i) == name)
            {
                choice.Select(i);
                return;
            }
        }

        AssertThat(name).OverrideFailureMessage($"There is no {name} to pick.").IsNull();
    }

    private static ReplayHeader EmptyHeader() => GameReplays.NewHeader(MatchSettings.Default, [], System.DateTime.UtcNow, 0, false, null, MatchEndReason.None);

    [TestCase(Timeout = 120000)]
    public async Task AReplayBeingPlayedRefusesEveryOrderAndTheDebugTools()
    {
        Replay replay = await ReplayTestMatches.RecordAsync(ReplayTestMatches.BotDuel(1_292_026), seconds: 3);
        bool inspected = false;

        await ReplayTestMatches.PlayAsync(replay, inspect: nav =>
        {
            MatchController match = nav.MatchController;
            OrderOutcome? answer = null;
            match.Submit(MatchOrder.Surrender(SideId.Cyan), outcome => answer = outcome);

            AssertThat(answer.HasValue).IsTrue();
            AssertThat(answer!.Value.Rejection).IsEqual(OrderRejection.InvalidOrder);
            AssertThat(match.AllowsDebugOrders).IsFalse();
            AssertThat(match.GiveDebugOrder(MatchOrder.DebugAddGoods(SideId.Cyan, 50)).HasValue).IsFalse();
            AssertDestroyRefused(match);
            inspected = true;
        });

        AssertThat(inspected).IsTrue();
    }

    [TestCase]
    public void ALanMatchRefusesTheDebugDestroy()
    {
        NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D hostRoot);
        try
        {
            AssertDestroyRefused(hostNav.Arena!.MatchController);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    /// <summary>A debug destroy of the local Side's first Unit is refused at once, and the Unit stays.</summary>
    private static void AssertDestroyRefused(MatchController match)
    {
        EntityId unit = EntityId.None;
        foreach (UnitState state in match.Simulation!.Units)
        {
            if (state.IsAlive && state.Side == match.LocalSide)
            {
                unit = state.Id;
                break;
            }
        }

        OrderOutcome? answer = null;
        match.Submit(MatchOrder.DebugDestroy(match.LocalSide, unit), outcome => answer = outcome);
        AssertThat(answer.HasValue).IsTrue();
        AssertThat(answer!.Value.Rejection).IsEqual(OrderRejection.InvalidOrder);
        AssertThat(match.Simulation.TryGetUnit(unit, out _)).IsTrue();
    }

    /// <summary>The local Side's live Unit with the highest id: the one spawned last.</summary>
    private static EntityId NewestUnitOf(MatchController match)
    {
        EntityId newest = EntityId.None;
        foreach (UnitState unit in match.Simulation!.Units)
        {
            if (unit.IsAlive && unit.Side == match.LocalSide && unit.Id.CompareTo(newest) > 0)
            {
                newest = unit.Id;
            }
        }

        return newest;
    }

    private static int UnitsOf(MatchController match)
    {
        int count = 0;
        foreach (UnitState unit in match.Simulation!.Units)
        {
            if (unit.IsAlive && unit.Side == match.LocalSide)
            {
                count++;
            }
        }

        return count;
    }
}

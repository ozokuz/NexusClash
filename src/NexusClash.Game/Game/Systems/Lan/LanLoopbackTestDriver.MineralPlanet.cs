using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Construction;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "mineral-planet" two-process scenario: the Host picks the Mineral Planet in Match setup, which the Guest sees
/// there. In the match the Host stages a Worker of the Guest's beside a Gas Vent and Goods for one Metal Factory, with no
/// Wood to spare. The Guest places the factory on the vent, the Host finishes it, and the Guest sees it make Metal
/// without Wood. The Guest then Surrenders, and both reach the result screen.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private static readonly DefinitionId _mineralPlanet = new("mineral_planet");
    private static readonly DefinitionId _gas = new("gas");
    private static readonly DefinitionId _metal = new("metal");
    private static readonly DefinitionId _metalFactory = new("metal_factory");
    private static readonly DefinitionId _worker = new("worker");

    private void TickMineralPlanetHost()
    {
        MatchController? match = (GetTree()?.CurrentScene as NavSceneRoot)?.Arena?.MatchController;
        if (_step == 0)
        {
            TitleScreenController? title = FindInCurrentScene<TitleScreenController>();
            if (title == null)
            {
                return;
            }

            title.EnsureTitleUi();
            OpenLanMatchSetup(title);
            title.MatchSetup.EnvironmentRow.Pick(MatchConfig.AvailableEnvironments.ToList().FindIndex(environment => environment.Id == _mineralPlanet.Value));
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            if (TryStartFromMatchSetup() || match is not { IsInitialized: true, Simulation: { } simulation } || LanSession.From(this) is not { IsGameplayReady: true })
            {
                return;
            }

            if (simulation.Environment.Id != _mineralPlanet || match.GetHq(SideId.Orange) is not Building guestHq)
            {
                Fail($"Host plays in {simulation.Environment.Id}, or the Guest has no HQ.");
                return;
            }

            Vector3 hq = guestHq.GlobalPosition;
            Vector3 vent = simulation.Deposits.Where(deposit => deposit.Good == _gas).Select(deposit => deposit.Position.ToGodot()).MinBy(at => at.DistanceTo(hq));
            MatchStaging.SetGoods(match, SideId.Orange, [.. simulation.Definitions.GetBuilding(_metalFactory).Cost]);
            match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, _ore, 20);
            MatchStaging.SpawnUnit(match, SideId.Orange, _worker, vent.MoveToward(hq, 5f));
            GD.Print("[LanLoopback:Host] Staged a Worker of the Guest's beside a Gas Vent.");
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            if (match?.Simulation?.Buildings.FirstOrDefault(building => building.Side == SideId.Orange && building.Definition == _metalFactory) is { } site)
            {
                MatchStaging.FinishConstruction(match, site.Id);
                GD.Print("[LanLoopback:Host] Finished the Guest's Metal Factory.");
                AdvanceStep(3);
            }
        }
        else if (_step == 3)
        {
            if (MatchFlowController.Find(this)?.CurrentScreen == MatchFlowScreen.Victory && LanSession.From(this)?.Phase == LanSessionPhase.OnResultScreen)
            {
                AdvanceStep(4);
            }
        }
        else if (_stepElapsed > 2.5f)
        {
            Pass("Host played on the Mineral Planet, where the Guest built on a Gas Vent, to the Victory result screen.");
        }
    }

    private void TickMineralPlanetGuest()
    {
        if (_step == 0)
        {
            JoinHostFromTitle();
            return;
        }

        if (_step == 1)
        {
            if (FindInCurrentScene<TitleScreenController>() is { IsMatchSetupOpen: true, MatchSetup: { IsGuestView: true } setup }
                && setup.EnvironmentRow.SelectedText == MatchConfig.GetEnvironmentDisplayName(_mineralPlanet))
            {
                GD.Print("[LanLoopback:Guest] Match setup shows the Mineral Planet.");
                AdvanceStep(2);
            }

            return;
        }

        if (_step == 5)
        {
            if (_stepElapsed > 1f)
            {
                Pass("Guest saw the Mineral Planet in Match setup, made Metal without Wood on a Gas Vent and reached the Defeat result screen.");
            }

            return;
        }

        var nav = GetTree()?.CurrentScene as NavSceneRoot;
        if (nav?.MatchFlow is not { } flow || nav.Arena?.MatchController is not { IsInitialized: true, LanSync.SnapshotsReceived: > 0 } match)
        {
            return;
        }

        if (_step == 4)
        {
            if (flow.CurrentScreen == MatchFlowScreen.Defeat && LanSession.From(this)?.Phase == LanSessionPhase.OnResultScreen)
            {
                AdvanceStep(5);
            }

            return;
        }

        if (LanSession.From(this) is not { IsGameplayReady: true })
        {
            return;
        }

        if (_step == 2)
        {
            // Until the Host's Worker stands beside the vent, the Guest sees none it could build on.
            Deposit? vent = match.Deposits.FirstOrDefault(deposit => deposit.Good == _gas && BuildingPlacementService.ValidatePlacement(SideId.Orange, _metalFactory, deposit.GlobalPosition, match).IsValid);
            if (vent != null && BuildingPlacementService.TryPlaceBuilding(SideId.Orange, _metalFactory, vent.GlobalPosition, out _, match))
            {
                GD.Print("[LanLoopback:Guest] Placed a Metal Factory on the Gas Vent.");
                AdvanceStep(3);
            }
        }
        else if (match.GoodsOf(SideId.Orange) is var goods && goods[_metal] > 0)
        {
            FactoryRecipeRecord? recipe = match.GetBuildings(SideId.Orange).FirstOrDefault(building => building.Type == _metalFactory)?.AutomaticFactory?.ActiveRecipe(match);
            if (goods[_wood] != 0 || recipe?.OnDeposit != _gas)
            {
                Fail($"Guest's Metal Factory runs {recipe?.Id} and leaves {goods[_wood]} Wood.");
                return;
            }

            flow.SurrenderMatch();
            GD.Print("[LanLoopback:Guest] The factory made Metal without Wood; Surrendered.");
            AdvanceStep(4);
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "factions" two-process scenario: the Host plays the Elarans and the Guest the Snaggletooths, from
/// Match setup to a result won in play. The Host stages a finished Fight Pit and Scrap Workshop; the Guest Retrains
/// two Workers into Stabbers, crews the Workshop with the other two, Cranks it and turns it off as it lets them out
/// again. Then the Host stages more Stabbers at its own HQ, and the Guest orders them all to destroy it.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private const int FactionsRetrained = 2;
    private const int FactionsCrew = 2;
    private const int FactionsOpeningWorkers = 4;
    private const int FactionsStagedStabbers = 12;

    private static readonly DefinitionId _elarans = new("elarans");
    private static readonly DefinitionId _snaggletooths = new("snaggletooths");
    private static readonly DefinitionId _goblinHq = new("goblin_hq");
    private static readonly DefinitionId _fightPit = new("fight_pit");
    private static readonly DefinitionId _scrapWorkshop = new("scrap_workshop");
    private static readonly DefinitionId _goblinWorker = new("goblin_worker");
    private static readonly DefinitionId _stabber = new("stabber");

    private bool _hasOrderedCrank;
    private bool _hasReleasedCrew;

    private void TickFactionsHost()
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
            title.MatchSetup.ChooseFaction(SideId.Cyan, _elarans);
            title.MatchSetup.ChooseFaction(SideId.Orange, _snaggletooths);
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            if (TryStartFromMatchSetup() || match is not { IsInitialized: true } || LanSession.From(this) is not { IsGameplayReady: true })
            {
                return;
            }

            if (match.Config.FactionOf(SideId.Cyan).Id != _elarans || match.Config.FactionOf(SideId.Orange).Id != _snaggletooths)
            {
                Fail($"Host match has the Factions {match.Config.FactionOf(SideId.Cyan).Id} and {match.Config.FactionOf(SideId.Orange).Id}.");
                return;
            }

            GoodAmounts goods = [new GoodAmount(_wood, 200), new GoodAmount(_ore, 200), new GoodAmount(new DefinitionId("scrap"), 200)];
            MatchStaging.SetGoods(match, SideId.Orange, goods);
            if (!StageForGuest(match, _fightPit) || !StageForGuest(match, _scrapWorkshop))
            {
                Fail("Host found no Guest HQ, or no room near it for the Guest's Fight Pit and Scrap Workshop.");
                return;
            }

            GD.Print("[LanLoopback:Host] Staged the Guest's Fight Pit and Scrap Workshop.");
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            if (match?.Simulation == null || match.Simulation.Units.Count(unit => unit.Side == SideId.Orange && unit.Definition == _stabber) < FactionsRetrained)
            {
                return;
            }

            if (match.GetHq(SideId.Cyan) is not Building hostHq)
            {
                Fail("Host has no HQ to stage the Guest's Stabbers at.");
                return;
            }

            Vector3 hq = hostHq.GlobalPosition;
            for (int i = 0; i < FactionsStagedStabbers; i++)
            {
                float angle = i * Mathf.Tau / FactionsStagedStabbers;
                MatchStaging.SpawnUnit(match, SideId.Orange, _stabber, hq + (new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 5f));
            }

            GD.Print("[LanLoopback:Host] The Guest Retrained its Stabbers; staged more at the Host's HQ.");
            AdvanceStep(3);
        }
        else if (_step == 3)
        {
            if (MatchFlowController.Find(this)?.CurrentScreen == MatchFlowScreen.Defeat && LanSession.From(this)?.Phase == LanSessionPhase.OnResultScreen)
            {
                AdvanceStep(4);
            }
        }
        else if (_stepElapsed > 2.5f)
        {
            Pass("Host's Elarans lost their HQ to the Guest's Snaggletooths and reached the Defeat result screen.");
        }
    }

    private void TickFactionsGuest()
    {
        var nav = GetTree()?.CurrentScene as NavSceneRoot;
        MatchController? match = nav?.Arena?.MatchController;
        if (_step == 0)
        {
            JoinHostFromTitle();
            return;
        }

        if (_step == 5)
        {
            if (_stepElapsed > 1f)
            {
                Pass("Guest's Snaggletooths Retrained Stabbers, crewed and Cranked a Scrap Workshop, destroyed the Elarans' HQ and reached the Victory result screen.");
            }

            return;
        }

        if (nav?.Hud == null || match is not { IsInitialized: true } || match.LanSync is not { SnapshotsReceived: > 0 }
            || LanSession.From(this) is not { } lan)
        {
            return;
        }

        if (nav.MatchFlow?.CurrentScreen == MatchFlowScreen.Victory && lan.Phase == LanSessionPhase.OnResultScreen && _step == 4)
        {
            AdvanceStep(5);
            return;
        }

        if (!lan.IsGameplayReady)
        {
            return;
        }

        if (nav.Arena is not ArenaBuildResult arena)
        {
            Fail("Guest's match scene has no arena.");
            return;
        }

        HumanPlayerInput input = arena.PlayerInput;
        IReadOnlyList<Unit> units = match.GetUnits(SideId.Orange);
        if (_step == 1)
        {
            DefinitionId? hq = match.GetHq(SideId.Orange)?.Type;
            if (hq != _goblinHq || units.Count != FactionsOpeningWorkers || units.Any(unit => unit.Definition?.DefinitionId != _goblinWorker))
            {
                Fail($"Guest expected the Snaggletooths' HQ and {FactionsOpeningWorkers} of their Workers, got {hq} and {string.Join(", ", units.Select(unit => unit.Definition?.Id))}.");
                return;
            }

            if (!nav.Hud.BuildBar.Cards.Select(card => card.Type).SequenceEqual(match.Config.FactionOf(SideId.Orange).Buildings))
            {
                Fail("Guest's Build bar does not hold the Snaggletooths' buildings.");
                return;
            }

            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            if (match.GetBuildings(SideId.Orange).FirstOrDefault(building => building.Type == _fightPit && building.IsOperational) is not Building fightPit
                || WorkshopOf(match) is not { IsOperational: true } workshop)
            {
                return;
            }

            QueueOrderResult result = input.IssueRetrainOrderForLocalPlayer([.. units.Take(FactionsRetrained)], fightPit, _stabber);
            GD.Print($"[LanLoopback:Guest] Ordered {result.AcceptedCount} Workers to Retrain into Stabbers.");
            result = input.IssueCrewOrderForLocalPlayer([.. units.Skip(FactionsRetrained).Take(FactionsCrew)], workshop);
            GD.Print($"[LanLoopback:Guest] Ordered {result.AcceptedCount} Workers to crew the Scrap Workshop.");
            AdvanceStep(3);
        }
        else if (_step == 3)
        {
            if (WorkshopOf(match) is not { ShownDetail.Interior: { } interior } workshop)
            {
                return;
            }

            bool isCranked = workshop.Shown?.Conditions.HasFlag(BuildingConditionFlags.Cranked) == true;
            if (!_hasOrderedCrank && interior.Units.Count == FactionsCrew)
            {
                _hasOrderedCrank = true;
                match.Submit(MatchOrder.SetCranked(SideId.Orange, workshop.Id, true));
            }
            else if (!_hasReleasedCrew && isCranked && interior.Units.Count == FactionsCrew)
            {
                GD.Print($"[LanLoopback:Guest] The Cranked Scrap Workshop works at {interior.CrewSpeed:P0} with its crew; letting it out.");
                match.Submit(MatchOrder.SetCranked(SideId.Orange, workshop.Id, false));
                _hasReleasedCrew = input.ReleaseCrewForLocalPlayer(workshop, []);
            }
            else if (_hasReleasedCrew && !isCranked && interior.Units.Count == 0)
            {
                AdvanceStep(4);
            }
        }
        else if (_stepElapsed > 1f && match.GetHq(SideId.Cyan) is Building { IsAlive: true } enemyHq)
        {
            // Asked again each second: the first Stabbers may not see the HQ yet.
            Unit[] stabbers = [.. units.Where(unit => unit.Definition?.DefinitionId == _stabber)];
            if (stabbers.Length > FactionsRetrained)
            {
                input.IssueAttackOrderForLocalPlayer(stabbers, enemyHq, match);
            }

            _stepElapsed = 0f;
        }
    }

    private static Building? WorkshopOf(MatchController match) =>
        match.GetBuildings(SideId.Orange).FirstOrDefault(building => building.Type == _scrapWorkshop);

    /// <summary>Finishes a <paramref name="type"/> for the Guest on the nearest free ground to its HQ; false when there is no such ground or no HQ.</summary>
    private static bool StageForGuest(MatchController match, DefinitionId type)
    {
        if (match.GetHq(SideId.Orange) is not Building guestHq)
        {
            return false;
        }

        Vector3 hq = guestHq.GlobalPosition;
        for (int i = 0; i < 48; i++)
        {
            float angle = i * Mathf.Tau / 12f;
            Vector3 spot = hq + (new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (7f + (i / 12 * 1.5f)));
            EntityId created = EntityId.None;
            if (BuildingPlacementService.TryPlaceBuilding(SideId.Orange, SideId.Orange, type, spot, out _, match, outcome => created = outcome.Created))
            {
                match.RunTicks(1);
                if (!created.IsNone)
                {
                    MatchStaging.FinishConstruction(match, created);
                    return true;
                }
            }
        }

        return false;
    }
}

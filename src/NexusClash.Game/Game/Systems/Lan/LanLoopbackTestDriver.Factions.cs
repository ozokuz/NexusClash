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
using NexusClash.Systems.Construction;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "factions" two-process scenario: the Host plays the Clankers and the Guest the Elarans, from
/// Match setup to a result won in play. The Host stages a finished Barracks and Smelter; the Guest Retrains two
/// Workers into Guards, crews the Smelter with two more and lets them out again. Then the Host stages more Guards at its own HQ, and the Guest orders
/// them all to destroy it.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private const int FactionsRetrained = 2;
    private const int FactionsCrew = 2;
    private const int FactionsOpeningWorkers = 5;
    private const int FactionsStagedGuards = 12;

    private static readonly DefinitionId _clankers = new("clankers");
    private static readonly DefinitionId _elarans = new("elarans");
    private static readonly DefinitionId _elaranHq = new("elaran_hq");
    private static readonly DefinitionId _barracks = new("barracks");
    private static readonly DefinitionId _smelter = new("smelter");
    private static readonly DefinitionId _humanWorker = new("human_worker");
    private static readonly DefinitionId _guard = new("guard");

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
            title.MatchSetup.ChooseFaction(SideId.Orange, _elarans);
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            if (TryStartFromMatchSetup() || match is not { IsInitialized: true } || LanSession.From(this) is not { IsGameplayReady: true })
            {
                return;
            }

            if (match.Config.FactionOf(SideId.Cyan).Id != _clankers || match.Config.FactionOf(SideId.Orange).Id != _elarans)
            {
                Fail($"Host match has the Factions {match.Config.FactionOf(SideId.Cyan).Id} and {match.Config.FactionOf(SideId.Orange).Id}.");
                return;
            }

            GoodAmounts goods = [new GoodAmount(_wood, 200), new GoodAmount(_ore, 200), new GoodAmount(new DefinitionId("metal"), 200)];
            MatchStaging.SetGoods(match, SideId.Orange, goods);
            if (!StageForGuest(match, _barracks) || !StageForGuest(match, _smelter))
            {
                Fail("Host found no Guest HQ, or no room near it for the Guest's Barracks and Smelter.");
                return;
            }

            GD.Print("[LanLoopback:Host] Staged the Guest's Barracks and Smelter.");
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            if (match?.Simulation == null || match.Simulation.Units.Count(unit => unit.Side == SideId.Orange && unit.Definition == _guard) < FactionsRetrained)
            {
                return;
            }

            if (match.GetHq(SideId.Cyan) is not Building hostHq)
            {
                Fail("Host has no HQ to stage the Guest's Guards at.");
                return;
            }

            Vector3 hq = hostHq.GlobalPosition;
            for (int i = 0; i < FactionsStagedGuards; i++)
            {
                float angle = i * Mathf.Tau / FactionsStagedGuards;
                MatchStaging.SpawnUnit(match, SideId.Orange, _guard, hq + (new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 5f));
            }

            GD.Print("[LanLoopback:Host] The Guest Retrained its Guards; staged more at the Host's HQ.");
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
            Pass("Host's Clankers lost their HQ to the Guest's Elarans and reached the Defeat result screen.");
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
                Pass("Guest's Elarans Retrained Guards, crewed a Smelter, destroyed the Clankers' HQ and reached the Victory result screen.");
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
            if (hq != _elaranHq || units.Count != FactionsOpeningWorkers || units.Any(unit => unit.Definition?.DefinitionId != _humanWorker))
            {
                Fail($"Guest expected the Elarans' HQ and {FactionsOpeningWorkers} of their Workers, got {hq} and {string.Join(", ", units.Select(unit => unit.Definition?.Id))}.");
                return;
            }

            if (!nav.Hud.BuildBar.Cards.Select(card => card.Type).SequenceEqual(match.Config.FactionOf(SideId.Orange).Buildings))
            {
                Fail("Guest's Build bar does not hold the Elarans' buildings.");
                return;
            }

            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            if (match.GetBuildings(SideId.Orange).FirstOrDefault(building => building.Type == _barracks && building.IsOperational) is not Building barracks
                || SmelterOf(match) is not { IsOperational: true } smelter)
            {
                return;
            }

            QueueOrderResult result = input.IssueRetrainOrderForLocalPlayer([.. units.Take(FactionsRetrained)], barracks, _guard);
            GD.Print($"[LanLoopback:Guest] Ordered {result.AcceptedCount} Workers to Retrain into Guards.");
            result = input.IssueCrewOrderForLocalPlayer([.. units.Skip(FactionsRetrained).Take(FactionsCrew)], smelter);
            GD.Print($"[LanLoopback:Guest] Ordered {result.AcceptedCount} Workers to crew the Smelter.");
            AdvanceStep(3);
        }
        else if (_step == 3)
        {
            if (SmelterOf(match) is not { ShownDetail.Interior: { } interior } smelter)
            {
                return;
            }

            if (!_hasReleasedCrew && interior.Units.Count == FactionsCrew)
            {
                GD.Print($"[LanLoopback:Guest] The Smelter works at {interior.CrewSpeed:P0} with its crew; letting it out.");
                _hasReleasedCrew = input.ReleaseCrewForLocalPlayer(smelter, []);
            }
            else if (_hasReleasedCrew && interior.Units.Count == 0)
            {
                AdvanceStep(4);
            }
        }
        else if (_stepElapsed > 1f && match.GetHq(SideId.Cyan) is Building { IsAlive: true } enemyHq)
        {
            // Asked again each second: the first Guards may not see the HQ yet.
            Unit[] guards = [.. units.Where(unit => unit.Definition?.DefinitionId == _guard)];
            if (guards.Length > FactionsRetrained)
            {
                input.IssueAttackOrderForLocalPlayer(guards, enemyHq, match);
            }

            _stepElapsed = 0f;
        }
    }

    private static Building? SmelterOf(MatchController match) =>
        match.GetBuildings(SideId.Orange).FirstOrDefault(building => building.Type == _smelter);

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

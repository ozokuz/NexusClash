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
using NexusClash.Ui.Hud.Panels;
using NexusClash.Ui.Screens;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Lan;

/// <summary>
/// The "factions" two-process scenario: the Host plays the Faction it was launched with and the Guest the Gorrakai, from
/// Match setup to a result won in play. The Host stages a finished Fighting Ring and Moot Stone. A Faction that steals also stages
/// a thief that robs the Guest's HQ, which the Guest is told of, and the Guest sees the Cinderhoard's Hoard. The Guest swears the
/// first Oath it is offered, Retrains two Workers into a Cleaver and a Drummer, and the Cleaver into an elite for its
/// opening Glory. Once the Host sees the Oath and the elite it stages Cleavers at its own HQ, and the Guest orders them
/// all to destroy it.
/// </summary>
public sealed partial class LanLoopbackTestDriver
{
    private const int FactionsOpeningWorkers = 4;
    private const int FactionsStagedCleavers = 12;

    private static readonly DefinitionId _blackquill = new("blackquill");
    private static readonly DefinitionId _gorrakai = new("gorrakai");
    private static readonly DefinitionId _orcHq = new("orc_hq");
    private static readonly DefinitionId _fightingRing = new("fighting_ring");
    private static readonly DefinitionId _mootStone = new("moot_stone");
    private static readonly DefinitionId _orcWorker = new("orc_worker");
    private static readonly DefinitionId _cleaver = new("cleaver");
    private static readonly DefinitionId _drummer = new("drummer");
    private static readonly DefinitionId _eliteCleaver = new("elite_cleaver");

    private DefinitionId _hostFaction = _blackquill;
    private bool _hasOrderedElite;
    private EntityId _thief = EntityId.None;

    /// <summary>True once the Host's thief carried Goods, or the Guest was told of them.</summary>
    private bool _hasSeenTheft;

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
            title.MatchSetup.ChooseFaction(SideId.Cyan, _hostFaction);
            title.MatchSetup.ChooseFaction(SideId.Orange, _gorrakai);
            AdvanceStep(1);
        }
        else if (_step == 1)
        {
            if (TryStartFromMatchSetup() || match is not { IsInitialized: true } || LanSession.From(this) is not { IsGameplayReady: true })
            {
                return;
            }

            if (match.Config.FactionOf(SideId.Cyan).Id != _hostFaction || match.Config.FactionOf(SideId.Orange).Id != _gorrakai)
            {
                Fail($"Host match has the Factions {match.Config.FactionOf(SideId.Cyan).Id} and {match.Config.FactionOf(SideId.Orange).Id}.");
                return;
            }

            // The Glory is what the Gorrakai open with, enough for one elite.
            GoodAmounts goods = [new GoodAmount(_wood, 200), new GoodAmount(_ore, 200), new GoodAmount(new DefinitionId("glory"), 6)];
            MatchStaging.SetGoods(match, SideId.Orange, goods);
            if (!StageForGuest(match, _fightingRing) || !StageForGuest(match, _mootStone))
            {
                Fail("Host found no Guest HQ, or no room near it for the Guest's Fighting Ring and Moot Stone.");
                return;
            }

            if (ThiefOf(match) is DefinitionId thief)
            {
                // It robs the HQ before the Guest has a fighter to stop it.
                Building guestHq = match.GetHq(SideId.Orange)!;
                _thief = MatchStaging.SpawnUnit(match, SideId.Cyan, thief, match.OnGround(guestHq.GlobalPosition + new Vector3(-5f, 0f, 0f)));
                match.RunTicks(1);
                match.Submit(MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Cyan, [_thief], guestHq.Id));
            }

            GD.Print($"[LanLoopback:Host] Staged the Guest's Fighting Ring and Moot Stone{(_thief.IsNone ? "" : ", and sent a thief to its HQ")}.");
            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            _hasSeenTheft |= match?.Simulation?.Units.Any(unit => unit.Id == _thief && unit.Stolen != null) == true;
            if (match?.Simulation == null || (ThiefOf(match) != null && !_hasSeenTheft) || !match.Simulation.Units.Any(unit => unit.Side == SideId.Orange && unit.Definition == _eliteCleaver)
                || !HasSwornOath(match, SideId.Orange))
            {
                return;
            }

            if (match.GetHq(SideId.Cyan) is not Building hostHq)
            {
                Fail("Host has no HQ to stage the Guest's Cleavers at.");
                return;
            }

            Vector3 hq = hostHq.GlobalPosition;
            for (int i = 0; i < FactionsStagedCleavers; i++)
            {
                float angle = i * Mathf.Tau / FactionsStagedCleavers;
                MatchStaging.SpawnUnit(match, SideId.Orange, _cleaver, hq + (new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 5f));
            }

            GD.Print("[LanLoopback:Host] Sees the Guest's Oath and its elite; staged Cleavers at the Host's HQ.");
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
            Pass($"Host's {_hostFaction} {(_hasSeenTheft ? "robbed the Guest, " : "")}saw the Guest's Oath, lost their HQ to its Gorrakai and reached the Defeat result screen.");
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

        if (_step == 6)
        {
            if (_stepElapsed > 1f)
            {
                Pass($"Guest's Gorrakai {(_hasSeenTheft ? "were told of a theft, " : "")}swore an Oath, Retrained a Cleaver, a Drummer and an elite, destroyed the Host's HQ and reached the Victory result screen.");
            }

            return;
        }

        if (nav?.Hud == null || match is not { IsInitialized: true } || match.LanSync is not { SnapshotsReceived: > 0 }
            || LanSession.From(this) is not { } lan)
        {
            return;
        }

        if (nav.MatchFlow?.CurrentScreen == MatchFlowScreen.Victory && lan.Phase == LanSessionPhase.OnResultScreen && _step == 5)
        {
            AdvanceStep(6);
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
        _hasSeenTheft |= nav.Hud.TheftNotice.IsVisible;
        if (_step == 1)
        {
            DefinitionId? hq = match.GetHq(SideId.Orange)?.Type;
            if (hq != _orcHq || units.Count != FactionsOpeningWorkers || units.Any(unit => unit.Definition?.DefinitionId != _orcWorker))
            {
                Fail($"Guest expected the Gorrakai's HQ and {FactionsOpeningWorkers} of their Workers, got {hq} and {string.Join(", ", units.Select(unit => unit.Definition?.Id))}.");
                return;
            }

            if (!nav.Hud.BuildBar.Cards.Select(card => card.Type).SequenceEqual(match.Config.FactionOf(SideId.Orange).Buildings))
            {
                Fail("Guest's Build bar does not hold the Gorrakai's buildings.");
                return;
            }

            // The Host's HQ is out of sight, but everyone sees its Hoard.
            if (match.Config.FactionOf(SideId.Cyan).Hoard != null && match.LastView?.SideOf(SideId.Cyan)?.RuleStates.Any(state => state.Rule == HoardRecord.Rule) != true)
            {
                Fail("Guest does not see the Host's Hoard.");
                return;
            }

            AdvanceStep(2);
        }
        else if (_step == 2)
        {
            if (FinishedOf(match, _fightingRing) is not Building ring || nav.Hud.RuleStates.Own.FirstOrDefault() is not { ChooseButton.Visible: true } offers)
            {
                return;
            }

            QueueOrderResult cleaver = input.IssueRetrainOrderForLocalPlayer([units[0]], ring, _cleaver);
            QueueOrderResult drummer = input.IssueRetrainOrderForLocalPlayer([units[1]], ring, _drummer);
            GD.Print($"[LanLoopback:Guest] Ordered {cleaver.AcceptedCount} Worker to Retrain into a Cleaver and {drummer.AcceptedCount} into a Drummer.");
            nav.Hud.Panels.Open(HudPanelTable.RuleStates);
            offers.ChooseButton.EmitSignal(BaseButton.SignalName.Pressed);
            nav.Hud.RuleStates.Choices[0].Button.EmitSignal(BaseButton.SignalName.Pressed);
            AdvanceStep(3);
        }
        else if (_step == 3)
        {
            if (HasSwornOath(match, SideId.Orange))
            {
                GD.Print($"[LanLoopback:Guest] Swore \"{nav.Hud.RuleStates.Own[0].TitleText}\".");
                AdvanceStep(4);
            }
        }
        else if (_step == 4)
        {
            if (!_hasOrderedElite && FinishedOf(match, _mootStone) is Building stone
                && units.FirstOrDefault(unit => unit.Definition?.DefinitionId == _cleaver && unit.Visible) is Unit cleaver)
            {
                _hasOrderedElite = input.IssueRetrainOrderForLocalPlayer([cleaver], stone, _eliteCleaver).AcceptedCount == 1;
            }

            DefinitionId?[] kinds = [.. units.Select(unit => unit.Definition?.DefinitionId)];
            if ((_hasSeenTheft || ThiefOf(match) == null) && kinds.Contains(_eliteCleaver) && kinds.Contains(_drummer))
            {
                AdvanceStep(5);
            }
        }
        else if (_stepElapsed > 1f && match.GetHq(SideId.Cyan) is Building { IsAlive: true } enemyHq)
        {
            if (enemyHq.Type != match.Config.FactionOf(SideId.Cyan).Hq)
            {
                Fail($"Guest sees a {enemyHq.Type} as the Host's HQ.");
                return;
            }

            // Asked again each second: the first of them may not see the HQ yet.
            Unit[] cleavers = [.. units.Where(unit => unit.Definition?.DefinitionId == _cleaver)];
            if (cleavers.Length > 0)
            {
                input.IssueAttackOrderForLocalPlayer(cleavers, enemyHq, match);
            }

            _stepElapsed = 0f;
        }
    }

    /// <summary>The Unit of the Host's Faction that robs the Guest; null when it has none that steals.</summary>
    private static DefinitionId? ThiefOf(MatchController match) =>
        match.Config.UnitsOf(SideId.Cyan).FirstOrDefault(unit => unit.StealAmount > 0)?.DefinitionId;

    private static Building? FinishedOf(MatchController match, DefinitionId type) =>
        match.GetBuildings(SideId.Orange).FirstOrDefault(building => building.Type == type && building.IsOperational);

    /// <summary>True when this process's own view shows an Oath <paramref name="side"/> has sworn.</summary>
    private static bool HasSwornOath(MatchController match, SideId side) =>
        match.LastView?.SideOf(side)?.RuleStates.Any(state => state.Rule == OathsRecord.Rule && state.Subject != null) == true;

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

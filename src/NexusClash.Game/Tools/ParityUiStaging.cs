using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Simulation.Orders;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Dialogs.FieldGuide;
using NexusClash.Ui.Hud.BuildBar;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens.Title;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// HUD, screen and dialog shots of the parity screenshot set (see <see cref="ParityShotStaging"/>).
/// Pointer-driven HUD (tooltips, placement ghost, cursor messages) is staged at fixed screen
/// points and frozen, so the real mouse cannot change the capture.
/// </summary>
public static class ParityUiStaging
{
    /// <summary>Short Economy with a stake waiting for its Goods, a building for sale and the HQ's Charter.</summary>
    public const string ClaimsShot = "hud_claims";

    private const string FixedHostAddress = "192.168.1.10:7777";
    private const string FixedMapSeed = "12345";
    private static readonly Vector2 _cursorPoint = new(560f, 300f);

    public static NavSceneRoot BuildMatch(Node parent, MatchRulesResource? rules = null)
    {
        var navRoot = NavSceneRoot.Instantiate();
        navRoot.MatchRules = rules;
        parent.AddChild(navRoot);
        navRoot.BuildMatchScene(initializeMatch: true);

        ArenaBuildResult arena = navRoot.Arena!;
        // No autonomous Bot decisions while staging; the camera ignores edge panning.
        arena.MatchController.SetBotEnabled(false);
        arena.CameraController.SetProcess(false);
        arena.CameraController.CenterOn(arena.PlayerHq.GlobalPosition);
        return navRoot;
    }

    public static Node Stage(Node parent, string shotId)
    {
        switch (shotId)
        {
            case "screen_title":
            case "screen_lan_host":
            case "screen_match_setup_four":
            case MineralPlanetStaging.SetupShot:
            case MineralPlanetStaging.LongSetupShot:
            case FactionPickerStaging.PickerShot:
            case FactionPickerStaging.LargePickerShot:
            case FactionPickerStaging.SearchShot:
            case FactionPickerStaging.LargeSetupShot:
            case "screen_lan_join":
            case "screen_settings":
            case "screen_controls":
            case "screen_field_guide":
            case "screen_field_guide_worlds":
            case "screen_field_guide_longer_modes":
            case "screen_field_guide_heroes":
            case "screen_field_guide_snaggletooths":
            case "screen_field_guide_gorrakai":
            case "screen_field_guide_cinderhoard":
            case "screen_field_guide_blackquill":
            case "screen_field_guide_combhold":
                return StageTitle(parent, shotId);
        }

        if (ElaranStaging.IsElaranShot(shotId))
        {
            ElaranStaging.ChooseFactions();
        }

        if (SnaggletoothStaging.IsSnaggletoothShot(shotId))
        {
            SnaggletoothStaging.ChooseFactions();
        }

        // The debug menu is at its longest with the Gorrakai, who have the most Units.
        if (GorrakaiStaging.IsGorrakaiShot(shotId) || shotId == "hud_debug_menu")
        {
            GorrakaiStaging.ChooseFactions(shotId);
        }

        if (CinderhoardStaging.IsCinderhoardShot(shotId))
        {
            CinderhoardStaging.ChooseFactions();
        }

        if (BlackquillStaging.IsBlackquillShot(shotId))
        {
            BlackquillStaging.ChooseFactions();
        }

        if (CombholdStaging.IsCombholdShot(shotId))
        {
            CombholdStaging.ChooseFactions();
        }

        if (MineralPlanetStaging.IsMineralPlanetShot(shotId))
        {
            MineralPlanetStaging.ChooseEnvironment();
        }

        if (HeroStaging.IsHeroShot(shotId))
        {
            HeroStaging.ChooseFaction(shotId);
        }

        if (shotId == ClaimsShot || NeighbourhoodStaging.IsNeighbourhoodShot(shotId))
        {
            SceneRoutes.UseMatchSettings(MatchSettings.Default.InMode(new DefinitionId("short_economy")));
        }

        NavSceneRoot navRoot = MarketStaging.IsMarketShot(shotId)
            ? MarketStaging.BuildMatch(parent, shotId)
            : BuyoutStaging.IsBuyoutShot(shotId) ? BuyoutStaging.BuildMatch(parent)
            : BuildMatch(parent, SharedGoodsStaging.RulesFor(shotId));
        ArenaBuildResult arena = navRoot.Arena!;
        MatchController match = arena.MatchController;
        SideState side = match.GetSide(SideId.Cyan);
        SelectionManager selection = arena.PlayerInput.Selection;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Vector3 focus = hq;
        if (!GorrakaiStaging.IsGorrakaiShot(shotId) && !MarketStaging.IsMarketShot(shotId) && !BuyoutStaging.IsBuyoutShot(shotId) && shotId != SharedGoodsStaging.ManyGoodsShot && shotId != ClaimsShot
            && !NeighbourhoodStaging.IsNeighbourhoodShot(shotId))
        {
            MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(140, 100, 20, 24, 24));
        }

        switch (shotId)
        {
            case "hud_selection_worker":
                selection.SelectSingleUnit(side.Units[0]);
                break;

            case "hud_selection_combat_group":
                {
                    List<Unit> group = new();
                    for (int i = 0; i < 3; i++)
                    {
                        group.Add(SpawnArmed(match, SideId.Cyan, hq + new Vector3(4.5f + i * 1.4f, 0f, 4.5f)));
                    }

                    selection.AddUnits(group);
                    focus = hq + new Vector3(3f, 0f, 3f);
                    break;
                }

            case "hud_selection_building":
                {
                    Building? station = PlaceCompleted(match, BuildingIds.WoodStation, hq + new Vector3(7f, 0f, 0.5f));
                    if (station != null)
                    {
                        selection.SelectSingleBuilding(station);
                    }

                    focus = hq + new Vector3(4f, 0f, 1f);
                    break;
                }

            case "hud_selection_enemy_target":
                StageAttackOnEnemy(arena);
                focus = hq + new Vector3(5.5f, 0f, 3f);
                break;

            case "hud_factory_queue":
                {
                    Building? factory = PlaceCompleted(match, BuildingIds.RobotFactory, hq + new Vector3(1.5f, 0f, 8.5f));
                    MatchStaging.SetGoods(match, side.Side, StagedGoods.Of(140, 100, 20, 24, 24));
                    if (factory?.ProductionBuilding == null)
                    {
                        break;
                    }

                    factory.ProductionBuilding.EnqueueUnit(UnitIds.Worker, match);
                    factory.ProductionBuilding.EnqueueUnit(UnitIds.CombatRobot, match);
                    factory.ProductionBuilding.EnqueueUnit(UnitIds.Worker, match);
                    selection.SelectSingleBuilding(factory);
                    focus = hq + new Vector3(2.5f, 0f, 4.5f);
                    break;
                }

            case "hud_build_bar_tooltip":
                break;

            case "hud_placement_valid":
            case "hud_placement_invalid":
                focus = hq + new Vector3(3f, 0f, 1.5f);
                break;

            case "hud_cursor_message":
                break;

            case "hud_health_bars":
                StageHealthBars(arena);
                focus = hq + new Vector3(3.5f, 0f, 3f);
                break;

            case "hud_debug_menu":
                navRoot.MatchFlow!.ToggleDebugMenu();
                break;

            case "hud_neutral_units":
                StageNeutrals(arena);
                focus = hq + new Vector3(5.5f, 0f, 3f);
                break;

            case "hud_minimap":
                StageMinimap(arena);
                break;

            case var _ when MarketStaging.IsMarketShot(shotId):
                focus = MarketStaging.Stage(arena, shotId);
                break;

            case var _ when BuyoutStaging.IsBuyoutShot(shotId):
                focus = BuyoutStaging.Stage(arena, shotId);
                break;

            case ClaimsShot:
                {
                    Building? sold = PlaceCompleted(match, new DefinitionId("warehouse"), hq + new Vector3(8f, 0f, 0f));
                    MatchStaging.SetGoods(match, side.Side, default);
                    LandStaging.Stake(match, side.Side, BuildingIds.RobotFactory, hq + new Vector3(2f, 0f, 9f));
                    if (sold != null)
                    {
                        match.Submit(MatchOrder.OfferBuilding(side.Side, sold.Id, 300));
                    }

                    selection.SelectSingleBuilding(arena.PlayerHq);
                    match.RunTicks(1);
                    focus = hq + new Vector3(6f, 0f, 1f);
                    break;
                }

            case NeighbourhoodStaging.PreviewShot:
            case NeighbourhoodStaging.FenceShot:
                focus = NeighbourhoodStaging.Stage(arena, shotId);
                break;

            case ElaranStaging.BaseShot:
            case ElaranStaging.BarracksShot:
            case ElaranStaging.CrewShot:
            case ElaranStaging.FightShot:
                focus = ElaranStaging.Stage(arena, shotId);
                break;

            case SnaggletoothStaging.BaseShot:
            case SnaggletoothStaging.FightShot:
                focus = SnaggletoothStaging.Stage(arena, shotId);
                break;

            case var _ when CinderhoardStaging.IsCinderhoardShot(shotId):
                focus = CinderhoardStaging.Stage(arena, shotId);
                break;

            case BlackquillStaging.BaseShot:
            case BlackquillStaging.RobberyShot:
                focus = BlackquillStaging.Stage(arena, shotId);
                break;

            case var _ when CombholdStaging.IsCombholdShot(shotId):
                focus = CombholdStaging.Stage(arena, shotId);
                break;

            case MineralPlanetStaging.BaseShot:
            case MineralPlanetStaging.PlaceShot:
            case MineralPlanetStaging.VentShot:
            case MineralPlanetStaging.RocksShot:
                focus = MineralPlanetStaging.Stage(arena, shotId);
                break;

            case "screen_pause":
                navRoot.MatchFlow!.PauseMatch();
                break;

            case "screen_victory":
                match.Surrender(match.EnemiesOf(match.LocalSide)[0]);
                break;

            case "screen_defeat":
                match.Surrender(match.LocalSide);
                break;
        }

        if (HeroStaging.IsHeroShot(shotId))
        {
            focus = HeroStaging.Stage(arena, shotId);
        }
        else if (GorrakaiStaging.IsGorrakaiShot(shotId))
        {
            focus = GorrakaiStaging.Stage(arena, shotId);
        }
        else if (GrizzikStaging.IsGrizzikShot(shotId))
        {
            focus = GrizzikStaging.Stage(arena, shotId);
        }
        else if (FizzStaging.IsFizzShot(shotId))
        {
            focus = FizzStaging.Stage(arena, shotId);
        }

        arena.CameraController.CenterOn(focus);
        arena.FogOfWar?.RefreshVisibility();
        navRoot.Hud?.RefreshBuildMenuVisuals();
        return navRoot;
    }

    public static void Settle(Node staged, string shotId)
    {
        if (staged is TitleSceneRoot title)
        {
            if (FactionPickerStaging.IsPickerShot(shotId) || shotId is MineralPlanetStaging.SetupShot or MineralPlanetStaging.LongSetupShot)
            {
                title.TitleController.MatchSetup.Preview.WaitForMap();
                if (shotId == MineralPlanetStaging.LongSetupShot)
                {
                    MineralPlanetStaging.SettleLongSetup(title.TitleController);
                }
            }
            else if (shotId is "screen_lan_host" or "screen_match_setup_four")
            {
                PinHostAddressText(title.TitleController);
                title.TitleController.MatchSetup.Preview.WaitForMap();
            }

            return;
        }

        if (staged is not NavSceneRoot navRoot)
        {
            return;
        }

        ArenaBuildResult arena = navRoot.Arena!;
        ArenaHudController hud = navRoot.Hud!;
        Camera3D cam = arena.MainCamera!;

        switch (shotId)
        {
            case "hud_build_bar_tooltip":
                {
                    BuildCard card = hud.BuildBar.CardFor(BuildingIds.WoodStation)!;
                    Vector2 pointer = card.Button.GetGlobalRect().GetCenter();
                    TooltipService tooltips = TooltipService.From(hud)!;
                    tooltips.BeginHover(card.Tooltip);
                    tooltips.Tick(TooltipService.ShowDelaySeconds + 0.05f, pointer);
                    tooltips.SetProcess(false);
                    break;
                }

            case var _ when MarketStaging.IsMarketShot(shotId):
                MarketStaging.Settle(navRoot, shotId);
                break;

            case "hud_notice_line":
                hud.ShowNotice("Unit cap reached");
                break;

            case "hud_placement_valid":
                StagePlacementGhost(arena, cam, FindFreeSpot(arena.MatchController, BuildingIds.WoodStation, arena.PlayerHq.GlobalPosition + new Vector3(7f, 0f, 1f)));
                break;

            case NeighbourhoodStaging.PreviewShot:
                StagePlacementGhost(arena, cam, arena.CameraController.FocusPoint, BuildingIds.MetalFactory);
                break;

            case MineralPlanetStaging.PlaceShot:
                MineralPlanetStaging.HoldOverVent(arena, cam);
                break;

            case "hud_placement_invalid":
                // Over the HQ: red ghost and the reason next to the cursor.
                StagePlacementGhost(arena, cam, arena.PlayerHq.GlobalPosition + new Vector3(0.5f, 0f, 0.5f));
                break;

            case "hud_cursor_message":
                hud.ShowCursorMessage("Destination unreachable", _cursorPoint);
                break;
        }
    }

    /// <summary>A neutral Unit of some kinds beside the same kinds of the local Side, with one neutral selected.</summary>
    private static void StageNeutrals(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        DefinitionId[] kinds = [UnitIds.Worker, UnitIds.CombatRobot];
        EntityId selected = EntityId.None;
        for (int i = 0; i < kinds.Length; i++)
        {
            Vector3 at = hq + new Vector3(4.5f + (i * 2f), 0f, 3f);
            MatchStaging.SpawnUnit(match, SideId.Cyan, kinds[i], at);
            selected = match.Simulation!.SpawnNeutral(kinds[i], match.OnGround(at + new Vector3(0f, 0f, 2f)).ToNumerics(), NeutralGoal.Wander(3f, 2f));
        }

        match.RunTicks(2);
        if (match.TryGetUnit(selected, out Unit? neutral) && neutral != null)
        {
            arena.PlayerInput.Selection.SelectSingleUnit(neutral);
        }
    }

    private static Node StageTitle(Node parent, string shotId)
    {
        var titleRoot = TitleSceneRoot.Instantiate();
        parent.AddChild(titleRoot);
        TitleScreenController title = titleRoot.TitleController;

        switch (shotId)
        {
            case "screen_lan_host":
                title.OpenMatchSetup();
                title.MatchSetup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
                PinHostAddressText(title);
                PinMapSeed(title);
                break;
            case "screen_match_setup_four":
                title.OpenMatchSetup();
                title.MatchSetup.ChooseFormat(MatchFormat.FreeForAllFour);
                title.MatchSetup.ChooseSeat(SideId.Orange, SeatOccupant.Guest);
                title.MatchSetup.ChooseFaction(SideId.Orange, ElaranStaging.Elarans);
                title.MatchSetup.ChooseFaction(SideId.Magenta, ElaranStaging.Elarans);
                PinHostAddressText(title);
                PinMapSeed(title);
                break;
            case FactionPickerStaging.PickerShot:
            case FactionPickerStaging.LargePickerShot:
            case FactionPickerStaging.SearchShot:
            case FactionPickerStaging.LargeSetupShot:
                FactionPickerStaging.Stage(title, shotId);
                PinMapSeed(title);
                break;
            case MineralPlanetStaging.SetupShot:
            case MineralPlanetStaging.LongSetupShot:
                MineralPlanetStaging.OpenSetup(title, shotId);
                PinMapSeed(title);
                break;
            case "screen_lan_join":
                title.OpenJoinMatch();
                break;
            case "screen_settings":
                title.OpenSettings();
                break;
            case "screen_controls":
                title.OpenControls();
                break;
            case "screen_field_guide":
                title.OpenFieldGuide();
                break;
            case "screen_field_guide_worlds":
                OpenFieldGuideAt(title, "Match modes");
                break;
            case "screen_field_guide_longer_modes":
                OpenFieldGuideAt(title, "What the longer modes");
                break;
            case "screen_field_guide_heroes":
                OpenFieldGuideAt(title, "Heroes");
                break;
            case "screen_field_guide_snaggletooths":
                OpenFieldGuideAt(title, "The Snaggletooths");
                break;
            case "screen_field_guide_gorrakai":
                OpenFieldGuideAt(title, "The Gorrakai");
                break;
            case "screen_field_guide_cinderhoard":
                OpenFieldGuideAt(title, "The Cinderhoard");
                break;
            case "screen_field_guide_blackquill":
                OpenFieldGuideAt(title, "The Blackquill");
                break;
            case "screen_field_guide_combhold":
                OpenFieldGuideAt(title, "The Combhold");
                break;
        }

        return titleRoot;
    }

    /// <summary>Opens the Field Guide at the page whose title starts with <paramref name="start"/>.</summary>
    private static void OpenFieldGuideAt(TitleScreenController title, string start)
    {
        title.OpenFieldGuide();
        FieldGuide guide = FieldGuide.Find(title)!;
        while (!guide.PageTitleLabel.Text.StartsWith(start) && guide.PageIndex < guide.PageCount - 1)
        {
            guide.NextButton.InvokeClick();
        }
    }

    // LAN Match setup shows this machine's LAN address; pin a sample one so the baseline is stable.
    private static void PinHostAddressText(TitleScreenController title)
    {
        if (title?.MatchSetup == null)
        {
            return;
        }

        UiKit.SetText(title.MatchSetup.HostAddressLabel, FixedHostAddress);
    }

    // Match setup draws a fresh Map seed each visit; type a fixed one so the Map preview is stable.
    private static void PinMapSeed(TitleScreenController title)
    {
        LineEdit seed = title.MatchSetup.SeedField.SeedEdit;
        seed.Text = FixedMapSeed;
        seed.EmitSignal(LineEdit.SignalName.TextChanged, FixedMapSeed);
    }

    private static void StagePlacementGhost(ArenaBuildResult arena, Camera3D cam, Vector3 groundPoint, DefinitionId? type = null)
    {
        BuildingPlacementController placement = arena.PlacementController;
        placement.BeginPlacement(type ?? BuildingIds.WoodStation);
        Vector2 screen = cam.UnprojectPosition(groundPoint);
        placement.UpdatePreviewAt(groundPoint, screen);
        // Freeze the ghost where it is staged instead of following the real mouse.
        placement.SetProcess(false);
    }

    private static void StageAttackOnEnemy(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        Unit attacker = SpawnArmed(match, SideId.Cyan, hq + new Vector3(5f, 0f, 2f));
        Unit enemy = SpawnArmed(match, SideId.Orange, hq + new Vector3(8.5f, 0f, 4f));
        arena.FogOfWar?.RefreshVisibility();
        arena.PlayerInput.Selection.SelectSingleUnit(attacker);
        arena.PlayerInput.IssueAttackOrderForLocalPlayer(new[] { attacker }, enemy, match);
    }

    private static void StageHealthBars(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        IReadOnlyList<Unit> workers = match.GetSide(SideId.Cyan).Units;

        MatchStaging.Damage(arena.PlayerHq, 240);
        Building? station = PlaceCompleted(match, BuildingIds.WoodStation, hq + new Vector3(7f, 0f, 0.5f));
        if (station != null)
        {
            MatchStaging.Damage(station, 40);
        }

        if (workers.Count > 1)
        {
            MatchStaging.Damage(workers[0], 20);
            MatchStaging.Damage(workers[1], 50);
        }

        Unit guard = SpawnArmed(match, SideId.Cyan, hq + new Vector3(5f, 0f, 5f));
        Unit enemy = match.SpawnUnit(SideId.Orange, UnitIds.Worker, hq + new Vector3(8f, 0f, 6f));
        MatchStaging.Damage(enemy, 30);
        arena.PlayerInput.Selection.SelectSingleUnit(guard);
    }

    private static void StageMinimap(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        Vector3 hq = arena.PlayerHq.GlobalPosition;
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(300, 220, 40, 60, 80));
        PlaceCompleted(match, BuildingIds.WoodStation, hq + new Vector3(7f, 0f, 0.5f));
        PlaceCompleted(match, BuildingIds.OreStation, hq + new Vector3(0.5f, 0f, 7.5f));
        PlaceCompleted(match, BuildingIds.RobotFactory, hq + new Vector3(9.5f, 0f, 8f));
        SpawnArmed(match, SideId.Cyan, new Vector3(-16f, 0f, -14f));
        match.SpawnUnit(SideId.Orange, UnitIds.Worker, new Vector3(-13f, 0f, -12f));
        arena.FogOfWar?.ExploreWholeMap();
        MatchStaging.SetGoods(match, SideId.Cyan, StagedGoods.Of(94, 72, 18, 22, 46));
    }

    // Combat robots leave the factory armed in a real match; spawned ones start empty.
    private static Unit SpawnArmed(MatchController match, SideId side, Vector3 position)
    {
        Unit unit = match.SpawnUnit(side, UnitIds.CombatRobot, position);
        MatchStaging.SetAmmo(unit, unit.MagazineCapacity);
        return unit;
    }

    // Deposits are rolled per match, so a preferred spot may be taken: spiral out to the nearest free one.
    private static Vector3 FindFreeSpot(MatchController match, DefinitionId type, Vector3 preferred)
    {
        for (int ring = 0; ring <= 8; ring++)
        {
            int steps = ring == 0 ? 1 : 12;
            for (int step = 0; step < steps; step++)
            {
                float angle = step * Mathf.Tau / steps;
                Vector3 candidate = preferred + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring;
                PlacementValidationResult check = BuildingPlacementService.ValidatePlacement(SideId.Cyan, type, candidate, match);
                if (check.IsValid)
                {
                    return check.PlacementPosition;
                }
            }
        }

        return preferred;
    }

    internal static Building? PlaceCompleted(MatchController match, DefinitionId type, Vector3 preferred)
    {
        if (StakePlacement.IsNeeded(match, SideId.Cyan, type, preferred, BuildRotation.Deg0))
        {
            Building? site = LandStaging.Stake(match, SideId.Cyan, type, preferred);
            if (site != null)
            {
                MatchStaging.FinishConstruction(site);
            }

            return site;
        }

        Vector3 position = FindFreeSpot(match, type, preferred);
        if (!match.TryPlaceBuilding(SideId.Cyan, type, position, out Building? placed, out PlacementValidationResult validation))
        {
            GD.PushError($"[ScreenshotCapture] Could not place {type} at {position}: {validation.Message}");
            return null;
        }

        MatchStaging.FinishConstruction(placed);
        return placed;
    }
}

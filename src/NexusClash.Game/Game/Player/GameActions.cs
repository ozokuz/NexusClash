using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>Something the player does with a key or button of their choice.</summary>
/// <param name="Id">Its name in settings.cfg, which never changes.</param>
/// <param name="Name">What the player reads.</param>
/// <param name="Section">The heading it stands under.</param>
/// <param name="Context">When it listens.</param>
/// <param name="IsHeld">It matters how long it is down, so a turn of the wheel can't do it.</param>
/// <param name="Defaults">What does it until the player changes that.</param>
public sealed record GameAction(string Id, string Name, string Section, InputContext Context, bool IsHeld, IReadOnlyList<Binding> Defaults)
{
    public bool Equals(GameAction? other) => ReferenceEquals(this, other);

    public override int GetHashCode() => Id.GetHashCode(StringComparison.Ordinal);
}

/// <summary>
/// The table of everything the player can do with a key or button, and the only place in the game that names one. Only these are fixed and
/// not in it: the left and right mouse button, Escape, and the arrows and Enter inside a dialog. <see cref="ControlBindings"/> holds what the player changed.
/// </summary>
public static class GameActions
{
    private const string Camera = "Camera";
    private const string Orders = "Orders";
    private const string Hero = "Hero";
    private const string Groups = "Command Groups";
    private const string Building = "Building";
    private const string Production = "Production building";
    private const string Market = "Market";
    private const string Research = "Research";
    private const string Panels = "Panels";
    private const string Other = "Other";

    private static readonly List<GameAction> _all = [];

    public static readonly GameAction PanUp = Hold("camera_pan_up", "Pan up", Camera, InputContext.Match, Key.Up);
    public static readonly GameAction PanLeft = Hold("camera_pan_left", "Pan left", Camera, InputContext.Match, Key.Left);
    public static readonly GameAction PanDown = Hold("camera_pan_down", "Pan down", Camera, InputContext.Match, Key.Down);
    public static readonly GameAction PanRight = Hold("camera_pan_right", "Pan right", Camera, InputContext.Match, Key.Right);
    public static readonly GameAction ZoomIn = Press("camera_zoom_in", "Zoom in", Camera, InputContext.Match, MouseButton.WheelUp);
    public static readonly GameAction ZoomOut = Press("camera_zoom_out", "Zoom out", Camera, InputContext.Match, MouseButton.WheelDown);

    /// <summary>Held: moving the mouse drags the view, and what zooms turns it instead.</summary>
    public static readonly GameAction DragCamera = Hold("camera_drag", "Drag the view, and rotate it by scrolling", Camera, InputContext.Match, MouseButton.Middle, Key.D);
    public static readonly GameAction RotateLeft = Hold("camera_rotate_left", "Rotate left", Camera, InputContext.Match, Key.Comma);
    public static readonly GameAction RotateRight = Hold("camera_rotate_right", "Rotate right", Camera, InputContext.Match, Key.Period);
    public static readonly GameAction ResetHeading = Press("camera_reset_heading", "Reset heading", Camera, InputContext.Match, Key.Home);

    /// <summary>Pressed, it centers once; as long as it is held, the view follows.</summary>
    public static readonly GameAction CenterCamera = Hold("camera_center_hq", "Center on selection (or HQ), hold to follow", Camera, InputContext.Match, Key.Space);

    /// <summary>Held: an order waits for the one before, a click adds to the selection, a building stays in hand, and a trade is of ten.</summary>
    public static readonly GameAction AddModifier = Hold("modifier_add", "Queue an order, or add to the selection", Orders, InputContext.Always, Key.Shift);

    /// <summary>Held: a move is an Attack-move, and a Command group is saved.</summary>
    public static readonly GameAction AttackMoveModifier = Hold("modifier_attack_move", "Attack-move, or save a Command group", Orders, InputContext.Always, Key.Ctrl);

    /// <summary>Held: a right-click on a building gives the other order it can stand for, such as Deliver Cargo or steal.</summary>
    public static readonly GameAction OtherOrderModifier = Hold("modifier_other_order", "The other order: deliver, carry or steal", Orders, InputContext.Always, Key.Alt);

    public static readonly GameAction SelectCombatUnits = Press("select_combat_units", "Select all Combat units", Orders, InputContext.Match, Key.A);
    public static readonly GameAction RearmCombatUnits = Press("rearm_combat_units", "Rearm selected Combat units", Orders, InputContext.EmptyHands, Key.R);
    public static readonly GameAction ToggleAutoRearm = Press("toggle_auto_rearm", "Toggle Auto-rearm on selected Combat units", Orders, InputContext.Match, Key.T);

    /// <summary>The selected Workers clear the piece clicked next, or the area dragged over.</summary>
    public static readonly GameAction ClearGround = Press("clear_ground", "Clear trees or rocks with selected Workers", Orders, InputContext.Units, Key.X);

    /// <summary>While something is to be cleared: paint it, or drag over an area.</summary>
    public static readonly GameAction SwitchBrush = Press("clear_brush", "Clear with a brush, or an area", Orders, InputContext.Units, Key.Backslash);
    public static readonly GameAction SmallerBrush = Press("clear_brush_smaller", "Smaller brush", Orders, InputContext.Units, Key.Bracketleft);
    public static readonly GameAction LargerBrush = Press("clear_brush_larger", "Larger brush", Orders, InputContext.Units, Key.Bracketright);
    public static readonly GameAction FindIdleUnits = Press("find_idle_units", "Next Idle Unit", Orders, InputContext.Match, Key.C);

    /// <summary>The key for what a right-click does with anything in hand, and then for the open page of the build bar.</summary>
    public static readonly GameAction PutBack = Press("put_back", "Put back what you place or aim", Orders, InputContext.Match, Key.Backspace);

    public static readonly GameAction SelectHero = Press("select_hero", "Select your Hero", Hero, InputContext.Match, Key.H);
    public static readonly GameAction HeroFirstCombat = Press("hero_first_combat", "First combat ability", Hero, InputContext.Hero, Key.Q);
    public static readonly GameAction HeroSecondCombat = Press("hero_second_combat", "Second combat ability", Hero, InputContext.Hero, Key.W);
    public static readonly GameAction HeroSupport = Press("hero_support", "Support ability", Hero, InputContext.Hero, Key.E);

    /// <summary>In combat mode, Command group i is on action i. While an ability asks for a choice, they make choices 1 to 9.</summary>
    public static readonly IReadOnlyList<GameAction> CommandGroups =
        [.. Digits(0, 9).Select((key, i) => Press($"command_group_{i}", $"Command group {i}", Groups, InputContext.Combat, key))];

    /// <summary>Switches between combat mode, where the keys below are Command groups, and building mode.</summary>
    public static readonly GameAction BuildingMode = Press("building_mode", "Combat or building mode", Building, InputContext.Match, Key.Tab);

    /// <summary>In building mode, the places of a page of the build bar in order, and, where it has pages, of its pages.</summary>
    public static readonly IReadOnlyList<GameAction> PickBuilding =
        [.. ((Binding[])[.. Digits(1, 9), Key.Key0, Key.Minus]).Select((key, i) => Press($"pick_building_{i + 1}", $"Building or group {i + 1}", Building, InputContext.Building, key))];

    public static readonly GameAction RotatePlacement = Press("rotate_placement", "Rotate building 90°", Building, InputContext.BuildingInHand, Key.R);

    public static readonly GameAction QueueWorker = Press("queue_worker", "Queue the first Unit", Production, InputContext.Factory, Key.Z);
    public static readonly GameAction QueueCombatUnit = Press("queue_combat_unit", "Queue the second Unit", Production, InputContext.Factory, Key.X);
    public static readonly GameAction ToggleProductionPause = Press("toggle_production_pause", "Pause / resume production", Production, InputContext.Factory, Key.P);

    /// <summary>Unit i that the selected factory makes is on action i, and later ones have none.</summary>
    public static readonly IReadOnlyList<GameAction> QueueUnit = [QueueWorker, QueueCombatUnit];

    public static readonly GameAction MarketKeyboard = Press("market_keyboard", "Trade by keyboard / stop", Market, InputContext.Market, Key.F4);
    public static readonly GameAction Bid = Press("bid", "Bid at the auction", Market, InputContext.Match, Key.G);

    public static readonly GameAction QueueTechnology = Press("research_queue", "Put it in the queue, or take it out", Research, InputContext.Research, Key.Space);
    public static readonly GameAction NextHall = Press("research_next_hall", "Next Study Hall", Research, InputContext.Research, Key.H);
    public static readonly GameAction NextResearchSide = Press("research_next_side", "Research of the next Side", Research, InputContext.Research, Key.Tab);

    public static readonly GameAction ToggleMarket = Press("toggle_market", "Market", Panels, InputContext.Market, Key.M);
    public static readonly GameAction ToggleSmallMarket = Press("toggle_small_market", "Small Market", Panels, InputContext.Market, Key.J);
    public static readonly GameAction ToggleRivals = Press("toggle_rivals", "Sides", Panels, InputContext.Match, Key.S);
    public static readonly GameAction ToggleDeals = Press("toggle_deals", "Contracts and auctions", Panels, InputContext.Match, Key.V);
    public static readonly GameAction ToggleSchemes = Press("toggle_schemes", "Back Market and Schemes", Panels, InputContext.Match, Key.B);
    public static readonly GameAction ToggleForecasts = Press("toggle_forecasts", "Forecasts", Panels, InputContext.Match, Key.Y);
    public static readonly GameAction ToggleEvents = Press("toggle_events", "Events", Panels, InputContext.Match, Key.N);
    public static readonly GameAction ToggleGlades = Press("toggle_glades", "Glades", Panels, InputContext.Match, Key.L);
    public static readonly GameAction ToggleTrade = Press("toggle_trade", "Trade and votes", Panels, InputContext.Match, Key.O);
    public static readonly GameAction ToggleEffects = Press("toggle_effects", "Effects on your buildings", Panels, InputContext.Match, Key.U);
    public static readonly GameAction ToggleMood = Press("toggle_mood", "Mood", Panels, InputContext.Match, Key.I);

    /// <summary>It is heard on the research screen too, which it closes.</summary>
    public static readonly GameAction ToggleResearch = Press("toggle_research", "Research", Panels, InputContext.Always, Key.K);
    public static readonly GameAction ToggleStock = Press("toggle_stock", "Stock and power", Panels, InputContext.Match, Key.F5);
    public static readonly GameAction ToggleWeather = Press("toggle_weather", "Weather", Panels, InputContext.Match, Key.F6);
    public static readonly GameAction TogglePeoples = Press("toggle_peoples", "Peoples", Panels, InputContext.Match, Key.F7);
    public static readonly GameAction ToggleStandstills = Press("toggle_standstills", "What stands still", Panels, InputContext.Match, Key.F8);
    public static readonly GameAction ToggleRuleStates = Press("toggle_rule_states", "Faction rules", Panels, InputContext.Match, Key.F9);

    /// <summary>Everything but urgent warnings, until it is pressed again.</summary>
    public static readonly GameAction HideAll = Press("hide_all", "Hide all, and bring it back", Panels, InputContext.Match, Key.F2);

    public static readonly GameAction ShowFlow = Hold("show_flow", "What flows on the roads (hold)", Other, InputContext.Match, Key.F);
    public static readonly GameAction ToggleControls = Press("toggle_controls", "Controls", Other, InputContext.Always, Key.F1);
    public static readonly GameAction ToggleDebugMenu = Press("toggle_debug_menu", "Debug menu", Other, InputContext.Always, Key.F3);

    /// <summary>Every action, section by section.</summary>
    public static IReadOnlyList<GameAction> All => _all;

    /// <summary>The action with the <paramref name="id"/>; none when there is no such one.</summary>
    public static GameAction? Find(string id) => _all.Find(action => action.Id == id);

    /// <summary>The action that uses the Hero's ability in <paramref name="slot"/>; none for a Passive one.</summary>
    public static GameAction? OfAbility(AbilitySlot slot) => slot switch
    {
        AbilitySlot.FirstCombat => HeroFirstCombat,
        AbilitySlot.SecondCombat => HeroSecondCombat,
        AbilitySlot.Support => HeroSupport,
        _ => null,
    };

    /// <summary>The action that makes choice <paramref name="number"/>, from 1, of an ability that asks for one; none past the last.</summary>
    public static GameAction? OfChoice(int number) => number > 0 && number < CommandGroups.Count ? CommandGroups[number] : null;

    /// <summary>The one of <paramref name="actions"/> in the place that <paramref name="type"/> has among <paramref name="choices"/>; none past the last.</summary>
    public static GameAction? For(DefinitionId type, IReadOnlyList<DefinitionId> choices, IReadOnlyList<GameAction> actions)
    {
        for (int i = 0; i < actions.Count && i < choices.Count; i++)
        {
            if (choices[i] == type)
            {
                return actions[i];
            }
        }

        return null;
    }

    private static IEnumerable<Binding> Digits(int first, int last) => Enumerable.Range(first, last - first + 1).Select(digit => (Binding)(Key.Key0 + digit));

    private static GameAction Press(string id, string name, string section, InputContext context, params Binding[] defaults) => Add(new(id, name, section, context, false, defaults));

    private static GameAction Hold(string id, string name, string section, InputContext context, params Binding[] defaults) => Add(new(id, name, section, context, true, defaults));

    private static GameAction Add(GameAction action)
    {
        _all.Add(action);
        return action;
    }
}

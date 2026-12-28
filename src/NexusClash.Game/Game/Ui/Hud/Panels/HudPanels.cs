using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Player;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>
/// The panel system of the HUD: the node that holds all panels. It makes a button for each in <see cref="HudPanelTable"/> (which also tells how to add one), hears their keys, Escape and "hide all",
/// and remembers their layout in <see cref="GameSettings"/>. The rules are those of <see cref="PanelDesk"/>.
/// </summary>
public sealed partial class HudPanels : Control
{
    private const float IconSize = 20f;

    /// <summary>A <see cref="UiButton"/> with a mark for attention.</summary>
    [Export] private PackedScene _buttonScene = null!;

    /// <summary>Where the buttons go, after what stands there.</summary>
    [Export] private Container _buttonRow = null!;

    /// <summary>What "hide all" hides besides the panels. Urgent warnings are in none of them.</summary>
    [Export] private Control[] _rest = [];

    /// <summary>What stands beside a panel and belongs to it (<see cref="PlaceBeside"/>), drawn over all of them.</summary>
    [Export] private Control _besidePanels = null!;

    private readonly PanelDesk _desk = new();
    private readonly Dictionary<HudPanelDefinition, (HudPanel View, DeskPanel Panel, UiButton? Button)> _panels = [];
    private readonly List<Control> _bars = [];
    private readonly HashSet<HudPanelDefinition> _keptButtons = [];
    private GameSettings? _settings;
    private string? _layout;
    private string? _mode;
    private bool _isWatching;

    /// <summary>Raised when a panel opened, closed, moved or got another size, for bars that keep clear of them.</summary>
    public event Action? LayoutChanged;

    /// <summary>Raised when the player opened a panel by its button or its key.</summary>
    public event Action<HudPanelDefinition>? OpenedByPlayer;

    /// <summary>Who tells what the keyboard is for now.</summary>
    public HumanPlayerInput? PlayerInput { get; set; }

    /// <summary>Whether all but urgent warnings are hidden.</summary>
    public bool IsAllHidden { get; private set; }

    public override void _Ready()
    {
        foreach (HudPanel view in GetChildren().OfType<HudPanel>())
        {
            DeskPanel panel = view.PutOn(_desk);
            _panels.Add(panel.Definition, (view, panel, panel.Definition.Action is GameAction action ? AddButton(panel.Definition, action) : null));
            view.Resized += () => LayoutChanged?.Invoke();
        }

        foreach (UiButton button in HudPanelTable.All.Where(_panels.ContainsKey).Select(definition => _panels[definition].Button).OfType<UiButton>())
        {
            _buttonRow.MoveChild(button, -1);
        }

        foreach (Control beside in _besidePanels.GetChildren().OfType<Control>())
        {
            beside.VisibilityChanged += () => LayoutChanged?.Invoke();
            beside.MinimumSizeChanged += () => LayoutChanged?.Invoke();
        }

        _desk.Changed += Redraw;
        _desk.StateChanged += Remember;
        Redraw();
    }

    public override void _EnterTree()
    {
        _settings = GameSettings.From(this);
        if (_settings != null)
        {
            _settings.PanelsReset += Restore;
        }
    }

    public override void _ExitTree()
    {
        if (_settings != null)
        {
            _settings.PanelsReset -= Restore;
            _settings = null;
        }
    }

    /// <summary>Bars move with each other's sizes, so this looks once a frame, when they have settled.</summary>
    public override void _Process(double delta) => _desk.Fit(Size, _bars.Where(bar => bar.Visible).Select(bar => bar.GetGlobalRect()));

    /// <summary>Has panels at home keep clear of these while they show.</summary>
    public void KeepClearOf(params Control[] bars) => _bars.AddRange(bars);

    /// <summary>Takes up the layout of a Match mode, for whoever plays or <paramref name="isWatching"/>.</summary>
    public void UseLayout(string mode, bool isWatching)
    {
        string layout = isWatching ? $"{mode}.watching" : mode;
        if (_layout != layout)
        {
            (_layout, _mode, _isWatching) = (layout, mode, isWatching);
            Restore();
        }
    }

    public HudPanel this[HudPanelDefinition definition] => _panels[definition].View;

    /// <summary>Its button in the row, which every panel with a key has.</summary>
    public UiButton ButtonOf(HudPanelDefinition definition) => _panels[definition].Button ?? throw new System.ArgumentException($"The panel {definition.Id} has no button.", nameof(definition));

    /// <summary>Whether its button stays, disabled, while the match hasn't got the panel: for one that comes and goes, so that the others keep their places.</summary>
    public void KeepButton(HudPanelDefinition definition, bool isKept)
    {
        if (isKept ? _keptButtons.Add(definition) : _keptButtons.Remove(definition))
        {
            Redraw();
        }
    }

    public bool IsOpen(HudPanelDefinition definition) => _panels[definition].Panel.IsOpen;

    public bool IsPinned(HudPanelDefinition definition) => _panels[definition].Panel.State.IsPinned;

    /// <summary>The panel that Escape would close now; null when there is none.</summary>
    public HudPanelDefinition? ClosedByEscape => IsAllHidden ? null : _desk.Last?.Definition;

    /// <summary>Opens a panel, unfolds it if it is minimised, and brings it to the front. False when this match hasn't got it.</summary>
    public bool Open(HudPanelDefinition definition)
    {
        (HudPanel view, DeskPanel panel, _) = _panels[definition];
        view.MoveToFront();
        return _desk.Open(panel);
    }

    public void Close(HudPanelDefinition definition) => _desk.Close(_panels[definition].Panel);

    /// <summary>What its button and its key do. Under "hide all" that brings everything back with this panel open.</summary>
    public bool Toggle(HudPanelDefinition definition)
    {
        DeskPanel panel = _panels[definition].Panel;
        if (!panel.IsAvailable)
        {
            return false;
        }

        if (IsAllHidden)
        {
            SetAllHidden(false);
            return OpenForPlayer(definition);
        }

        if (panel.IsOpen)
        {
            Close(definition);
            return true;
        }

        return OpenForPlayer(definition);
    }

    private bool OpenForPlayer(HudPanelDefinition definition)
    {
        bool isOpen = Open(definition);
        if (isOpen)
        {
            OpenedByPlayer?.Invoke(definition);
        }

        return isOpen;
    }

    public void SetAllHidden(bool isHidden)
    {
        IsAllHidden = isHidden;
        foreach (Control rest in _rest)
        {
            rest.Visible = !isHidden;
        }

        Redraw();
    }

    /// <summary><paramref name="place"/>, or lower where panels would lie over it.</summary>
    public Rect2 Below(Rect2 place)
    {
        foreach (Rect2 panel in ShownPlaces().OrderBy(panel => panel.Position.Y))
        {
            if (panel.Intersects(place))
            {
                place.Position = new Vector2(place.Position.X, panel.End.Y + PanelDesk.Gap);
            }
        }

        return place;
    }

    /// <summary>What the panels on the screen take of it, with what belongs to them.</summary>
    public IEnumerable<Rect2> ShownPlaces() => _desk.Taken.Concat(PlacesBeside());

    /// <summary>Puts <paramref name="side"/>, a child of the node for what stands beside panels, at the side of its panel. It keeps off the middle of the screen, unless it is a question that the player opened and that closes with the answer.</summary>
    public void PlaceBeside(Control side, HudPanelDefinition owner, bool isQuestion = false)
    {
        Vector2 corner = _desk.Beside(_panels[owner].Panel, side.GetCombinedMinimumSize(), isQuestion).Position;
        if (new Vector2(side.OffsetLeft, side.OffsetTop) != corner || side.OffsetRight != corner.X || side.OffsetBottom != corner.Y)
        {
            (side.OffsetLeft, side.OffsetTop, side.OffsetRight, side.OffsetBottom) = (corner.X, corner.Y, corner.X, corner.Y);
            LayoutChanged?.Invoke();
        }
    }

    /// <summary>Whether the player pinned <paramref name="part"/> of a panel to the screen on its own. It is remembered with the layout.</summary>
    public bool IsPartPinned(string part) => PartState(part) is { IsPinned: true };

    public void SetPartPinned(string part, bool isPinned) => RememberPart(part, isPinned ? new PanelState(true, false, true, null) : null);

    /// <summary>Whether the player minimised <paramref name="part"/> of the HUD, which is no panel but always there. It is remembered with the layout.</summary>
    public bool IsPartMinimised(string part) => PartState(part) is { IsMinimised: true };

    public void SetPartMinimised(string part, bool isMinimised) => RememberPart(part, isMinimised ? new PanelState(true, true, false, null) : null);

    private PanelState? PartState(string part) => _layout == null ? null : _settings?.PanelIn(_layout, part);

    private void RememberPart(string part, PanelState? state)
    {
        if (_layout != null)
        {
            _settings?.SetPanelIn(_layout, part, state);
            LayoutChanged?.Invoke();
        }
    }

    private IEnumerable<Rect2> PlacesBeside() =>
        _besidePanels.GetChildren().OfType<Control>().Where(beside => beside.Visible).Select(beside => new Rect2(beside.Position, beside.GetCombinedMinimumSize()));

    /// <summary>After every text field and every screen that takes the keyboard, and before what Escape and the keys do in the match.</summary>
    public override void _ShortcutInput(InputEvent @event) => Hear(@event);

    /// <summary>Buttons of the mouse are no shortcuts to Godot, and come here.</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton)
        {
            Hear(@event);
        }
    }

    private void Hear(InputEvent @event)
    {
        if (@event.IsPressed() && !@event.IsEcho() && !MatchFlowController.IsOverlayActiveIn(this) && MatchFlowController.Find(this)?.IsDebugMenuOpen != true
            && GetViewport().GuiGetFocusOwner() is not (LineEdit or TextEdit) && Does(@event))
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            GetViewport().SetInputAsHandled();
        }
    }

    private bool Does(InputEvent press)
    {
        if (press is InputEventKey { Keycode: Key.Escape })
        {
            return !IsAllHidden && _desk.CloseLast();
        }

        if (IsPress(GameActions.HideAll, press))
        {
            SetAllHidden(!IsAllHidden);
            return true;
        }

        return _panels.Keys.FirstOrDefault(definition => definition.Action is GameAction action && IsPress(action, press)) is HudPanelDefinition pressed && Toggle(pressed);
    }

    private bool IsPress(GameAction action, InputEvent press) => ControlBindings.Current.IsPress(action, press) && PlayerInput?.IsLive(action) != false;

    private UiButton AddButton(HudPanelDefinition definition, GameAction action)
    {
        UiButton button = _buttonScene.Instantiate<UiButton>();
        button.Name = $"{definition.Id.ToPascalCase()}PanelButton";
        _buttonRow.AddChild(button);
        if (definition.Icon is string icon)
        {
            button.ShowIcon(UiIcons.LoadTexture($"{UiIcons.IconFolder}/{icon}.png"), IconSize, UiTheme.TextLight);
        }
        else
        {
            button.Text = definition.Name;
        }

        button.Pressed += () =>
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            Toggle(definition);
        };
        UiTooltipTrigger tooltip = UiKit.AddTooltip(button, () => new TooltipContent
        {
            Title = definition.Name,
            Hotkey = ControlBindings.Current.Label(action),
            Body = button.Interactable ? definition.Description : $"{definition.Description} There is nothing in it now.",
        });
        // The picture alone is hard to guess.
        tooltip.IsQuick = true;
        tooltip.Under = _buttonRow;
        return button;
    }

    private void Redraw()
    {
        foreach ((HudPanelDefinition definition, (HudPanel view, DeskPanel panel, UiButton? button)) in _panels)
        {
            view.Show(IsAllHidden);
            if (button == null)
            {
                continue;
            }

            UiKit.SetActive(button, panel.IsAvailable || _keptButtons.Contains(definition));
            button.Interactable = panel.IsAvailable;
            UiKit.SetActive(button.GetNode<Control>("%AttentionMark"), panel.WantsAttention);
            string look = panel.IsShown ? UiStyles.PanelOpenButton : UiStyles.PanelButton;
            if (button.ThemeTypeVariation != look)
            {
                button.ThemeTypeVariation = look;
            }
        }

        LayoutChanged?.Invoke();
    }

    private void Restore() => _desk.Restore(definition => (_layout == null ? null : _settings?.PanelIn(_layout, definition.Id)) ?? definition.StartOf(_isWatching, _mode));

    /// <summary>A screen isn't remembered, so that no match begins with it.</summary>
    private void Remember(DeskPanel panel)
    {
        if (_layout != null && !panel.Definition.IsScreen)
        {
            _settings?.SetPanelIn(_layout, panel.Definition.Id, panel.State == panel.Definition.StartOf(_isWatching, _mode) ? null : panel.State);
        }
    }
}

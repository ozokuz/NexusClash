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
    /// <summary>A <see cref="UiButton"/> with a mark for attention.</summary>
    [Export] private PackedScene _buttonScene = null!;

    /// <summary>Where the buttons go, after what stands there.</summary>
    [Export] private Container _buttonRow = null!;

    /// <summary>What "hide all" hides besides the panels. Urgent warnings are in none of them.</summary>
    [Export] private Control[] _rest = [];

    private readonly PanelDesk _desk = new();
    private readonly Dictionary<HudPanelDefinition, (HudPanel View, DeskPanel Panel, UiButton Button)> _panels = [];
    private readonly List<Control> _bars = [];
    private GameSettings? _settings;
    private string? _layout;
    private bool _isWatching;

    /// <summary>Raised when a panel opened, closed, moved or got another size, for bars that keep clear of them.</summary>
    public event Action? LayoutChanged;

    /// <summary>Who tells what the keyboard is for now.</summary>
    public HumanPlayerInput? PlayerInput { get; set; }

    /// <summary>Whether all but urgent warnings are hidden.</summary>
    public bool IsAllHidden { get; private set; }

    public override void _Ready()
    {
        foreach (HudPanel view in GetChildren().OfType<HudPanel>())
        {
            DeskPanel panel = view.PutOn(_desk);
            _panels.Add(panel.Definition, (view, panel, AddButton(panel)));
            view.Resized += () => LayoutChanged?.Invoke();
        }

        foreach ((HudPanelDefinition definition, int place) in HudPanelTable.All.Where(_panels.ContainsKey).Select((definition, i) => (definition, i)))
        {
            _buttonRow.MoveChild(_panels[definition].Button, _buttonRow.GetChildCount() - _panels.Count + place);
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
            (_layout, _isWatching) = (layout, isWatching);
            Restore();
        }
    }

    public HudPanel this[HudPanelDefinition definition] => _panels[definition].View;

    public UiButton ButtonOf(HudPanelDefinition definition) => _panels[definition].Button;

    public bool IsOpen(HudPanelDefinition definition) => _panels[definition].Panel.IsOpen;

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
            return Open(definition);
        }

        if (panel.IsOpen)
        {
            Close(definition);
            return true;
        }

        return Open(definition);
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

    /// <summary>What the panels on the screen take of it.</summary>
    public IEnumerable<Rect2> ShownPlaces() => _panels.Values.Where(each => each.Panel.IsShown).Select(each => _desk.RectOf(each.Panel));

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

        return _panels.Keys.FirstOrDefault(definition => IsPress(definition.Action, press)) is HudPanelDefinition pressed && Toggle(pressed);
    }

    private bool IsPress(GameAction action, InputEvent press) => ControlBindings.Current.IsPress(action, press) && PlayerInput?.IsLive(action) != false;

    private UiButton AddButton(DeskPanel panel)
    {
        HudPanelDefinition definition = panel.Definition;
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
        UiKit.AddTooltip(button, () => new TooltipContent { Title = definition.Name, Hotkey = ControlBindings.Current.Label(definition.Action), Body = definition.Description });
        return button;
    }

    private const float IconSize = 20f;

    private void Redraw()
    {
        foreach ((HudPanel view, DeskPanel panel, UiButton button) in _panels.Values)
        {
            view.Show(IsAllHidden);
            UiKit.SetActive(button, panel.IsAvailable);
            UiKit.SetActive(button.GetNode<Control>("%AttentionMark"), panel.WantsAttention);
            string look = panel.IsShown ? UiStyles.PanelOpenButton : UiStyles.PanelButton;
            if (button.ThemeTypeVariation != look)
            {
                button.ThemeTypeVariation = look;
            }
        }

        LayoutChanged?.Invoke();
    }

    private void Restore() => _desk.Restore(definition => (_layout == null ? null : _settings?.PanelIn(_layout, definition.Id)) ?? definition.StartOf(_isWatching));

    private void Remember(DeskPanel panel)
    {
        if (_layout != null)
        {
            _settings?.SetPanelIn(_layout, panel.Definition.Id, panel.State == panel.Definition.StartOf(_isWatching) ? null : panel.State);
        }
    }
}

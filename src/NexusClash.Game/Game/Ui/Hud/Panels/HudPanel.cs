using Godot;
using NexusClash.App;
using NexusClash.Player;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Panels;

/// <summary>
/// The frame every panel of the HUD has, authored in hud_panel.tscn: a header with the name, minimise, pin and close, by which it is dragged, and below it the content of the scene that inherits it.
/// Its look is the theme variations that begin with "Panel". <see cref="HudPanelTable"/> tells how to put a panel into it.
/// </summary>
public sealed partial class HudPanel : PanelContainer
{
    /// <summary>The <see cref="HudPanelDefinition.Id"/> of this panel.</summary>
    [Export] private string _id = string.Empty;
    [Export] private Control _header = null!;
    [Export] private MarginContainer _body = null!;
    [Export] private Label _title = null!;
    [Export] private UiButton _minimiseButton = null!;
    [Export] private UiButton _pinButton = null!;
    [Export] private UiButton _closeButton = null!;

    /// <summary>The desk it lies on and what that knows of it; null before <see cref="PutOn"/>.</summary>
    private (PanelDesk Desk, DeskPanel Panel)? _place;
    private Vector2? _grabbedAt;
    private bool _isDragged;
    private float _authoredWidth;

    public string Id => _id;
    public Control Header => _header;
    public UiButton MinimiseButton => _minimiseButton;
    public UiButton PinButton => _pinButton;
    public UiButton CloseButton => _closeButton;

    /// <summary>Whether its content is open; it may be out of sight under "hide all".</summary>
    public bool IsOpen => _place?.Panel.IsOpen == true;

    /// <summary>What the frame takes of its height, around what is in it.</summary>
    public float FrameHeight => GetThemeStylebox("panel").GetMinimumSize().Y + _header.GetCombinedMinimumSize().Y + _body.GetThemeConstant("margin_top") + _body.GetThemeConstant("margin_bottom");

    /// <summary>Whether this match has it now. Without it there is no button, and an open panel is gone until it is there again.</summary>
    public bool IsAvailable
    {
        get => _place?.Panel.IsAvailable == true;
        set => _place?.Desk.SetAvailable(_place.Value.Panel, value);
    }

    /// <summary>Whether there is news in it: marks its button until it is opened. While it is open there is nothing to mark.</summary>
    public bool WantsAttention
    {
        get => _place?.Panel.WantsAttention == true;
        set => _place?.Desk.CallAttention(_place.Value.Panel, value);
    }

    /// <summary>Has the header say what it is about now, in place of its name.</summary>
    public void SetTitle(string title, Color colour)
    {
        UiKit.SetText(_title, title);
        _title.SelfModulate = colour;
    }

    public override void _Ready()
    {
        _authoredWidth = CustomMinimumSize.X;
        _header.GuiInput += OnHeaderInput;
        _minimiseButton.Pressed += () => Do((desk, panel) => desk.SetMinimised(panel, !panel.State.IsMinimised));
        _pinButton.Pressed += () => Do((desk, panel) => desk.SetPinned(panel, !panel.State.IsPinned));
        _closeButton.Pressed += () => Do((desk, panel) => desk.Close(panel));
        // Its content may have grown past the edge of the window.
        MinimumSizeChanged += () =>
        {
            KeepWidth();
            Place();
        };
        UiKit.AddTooltip(_minimiseButton, () => new TooltipContent { Title = _place?.Panel.State.IsMinimised == true ? "Show all of it" : "Minimise", Body = "Only this header stays." });
        UiKit.AddTooltip(_pinButton, () => new TooltipContent
        {
            Title = _place?.Panel.State.IsPinned == true ? "Pinned" : "Pin",
            Body = "A pinned panel stays open when another opens in its place, and Esc doesn't close it.",
        });
        UiKit.AddTooltip(_closeButton, () => new TooltipContent { Title = "Close", Hotkey = _place?.Panel.Definition.Action is GameAction action ? ControlBindings.Current.Label(action) : null });
    }

    /// <summary>Puts the panel on <paramref name="desk"/>, which decides about it from now on.</summary>
    public DeskPanel PutOn(PanelDesk desk)
    {
        DeskPanel panel = desk.Add(HudPanelTable.Find(_id), Measure);
        _place = (desk, panel);
        _title.Text = panel.Definition.Name;
        _minimiseButton.Visible = _pinButton.Visible = !panel.Definition.IsScreen;
        _header.MouseDefaultCursorShape = panel.Definition.IsScreen ? CursorShape.Arrow : _header.MouseDefaultCursorShape;
        return panel;
    }

    /// <summary>Shows it as the desk has it.</summary>
    public void Show(bool isAllHidden)
    {
        if (_place is not (_, DeskPanel panel))
        {
            return;
        }

        UiKit.SetActive(this, panel.IsShown && !isAllHidden);
        UiKit.SetActive(_body, !panel.State.IsMinimised);
        KeepWidth();
        _minimiseButton.Text = panel.State.IsMinimised ? "+" : "–";
        _pinButton.ThemeTypeVariation = UiStyles.PinButton(panel.State.IsPinned);
        Place();
    }

    /// <summary>While it is open it stays as wide as it ever was, so that its buttons don't move with the texts in it.</summary>
    private void KeepWidth()
    {
        float width = _place is (_, { IsOpen: true, Definition.IsScreen: false }) ? GetCombinedMinimumSize().X : _authoredWidth;
        if (CustomMinimumSize.X != width)
        {
            CustomMinimumSize = new Vector2(width, CustomMinimumSize.Y);
        }
    }

    private Vector2 Measure()
    {
        UiKit.SetActive(_body, _place?.Panel.State.IsMinimised != true);
        return GetCombinedMinimumSize();
    }

    /// <summary>Hangs the panel from the edge it is measured from, so that it grows away from there.</summary>
    private void Place()
    {
        if (_place is not (PanelDesk desk, { IsShown: true } panel))
        {
            return;
        }

        Rect2 place = desk.RectOf(panel);
        if (panel.Definition.IsScreen)
        {
            (Position, Size) = (place.Position, place.Size);
            return;
        }

        bool isRight = panel.IsAtRight;
        GrowHorizontal = isRight ? GrowDirection.Begin : GrowDirection.End;
        UiKit.MoveTo(this, new Vector2(isRight ? place.End.X : place.Position.X, place.Position.Y));
    }

    private void Do(System.Action<PanelDesk, DeskPanel> change)
    {
        if (_place is (PanelDesk desk, DeskPanel panel))
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            change(desk, panel);
        }
    }

    private void OnHeaderInput(InputEvent @event)
    {
        if (_place is not (PanelDesk desk, { Definition.IsScreen: false } panel))
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                _grabbedAt = press.GlobalPosition - GlobalPosition;
                _isDragged = false;
                MoveToFront();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }:
                _grabbedAt = null;
                if (_isDragged)
                {
                    _isDragged = false;
                    desk.Drop(panel);
                }

                break;
            case InputEventMouseMotion motion when _grabbedAt is Vector2 grabbedAt:
                _isDragged = true;
                desk.Drag(panel, motion.GlobalPosition - grabbedAt);
                break;
        }
    }
}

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
    [Export] private Control _body = null!;
    [Export] private Label _title = null!;
    [Export] private UiButton _minimiseButton = null!;
    [Export] private UiButton _pinButton = null!;
    [Export] private UiButton _closeButton = null!;

    private PanelDesk? _desk;
    private DeskPanel? _panel;
    private Vector2? _grabbedAt;
    private bool _isDragged;
    private bool _isUrgent;
    private bool _isAllHidden;
    private float _authoredWidth;

    public string Id => _id;
    public Control Header => _header;
    public UiButton MinimiseButton => _minimiseButton;
    public UiButton PinButton => _pinButton;
    public UiButton CloseButton => _closeButton;

    /// <summary>Whether its content is open; it may be out of sight under "hide all".</summary>
    public bool IsOpen => _panel?.IsOpen == true;

    /// <summary>Whether this match has it now. Without it there is no button, and an open panel is gone until it is there again.</summary>
    public bool IsAvailable
    {
        get => _panel?.IsAvailable == true;
        set
        {
            if (_panel != null)
            {
                _desk!.SetAvailable(_panel, value);
            }
        }
    }

    /// <summary>Whether there is news in it: marks its button until it is opened. While it is open there is nothing to mark.</summary>
    public bool WantsAttention
    {
        get => _panel?.WantsAttention == true;
        set
        {
            if (_panel != null)
            {
                _desk!.CallAttention(_panel, value);
            }
        }
    }

    /// <summary>Whether what it says now has to be seen even under "hide all".</summary>
    public bool IsUrgent
    {
        get => _isUrgent;
        set
        {
            _isUrgent = value;
            Show(_isAllHidden);
        }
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
        UiKit.AddTooltip(_minimiseButton, () => new TooltipContent { Title = _panel?.State.IsMinimised == true ? "Show all of it" : "Minimise", Body = "Only this header stays." });
        UiKit.AddTooltip(_pinButton, () => new TooltipContent
        {
            Title = _panel?.State.IsPinned == true ? "Pinned" : "Pin",
            Body = "A pinned panel stays open when another opens in its place, and Esc doesn't close it.",
        });
        UiKit.AddTooltip(_closeButton, () => new TooltipContent { Title = "Close", Hotkey = _panel?.Definition.Action is GameAction action ? ControlBindings.Current.Label(action) : null });
    }

    /// <summary>Puts the panel on <paramref name="desk"/>, which decides about it from now on.</summary>
    public DeskPanel PutOn(PanelDesk desk)
    {
        _desk = desk;
        _panel = desk.Add(HudPanelTable.Find(_id), Measure);
        _title.Text = _panel.Definition.Name;
        _minimiseButton.Visible = _pinButton.Visible = !_panel.Definition.IsScreen;
        _header.MouseDefaultCursorShape = _panel.Definition.IsScreen ? CursorShape.Arrow : _header.MouseDefaultCursorShape;
        return _panel;
    }

    /// <summary>Shows it as the desk has it.</summary>
    public void Show(bool isAllHidden)
    {
        _isAllHidden = isAllHidden;
        if (_panel == null)
        {
            return;
        }

        UiKit.SetActive(this, _panel.IsShown && (!isAllHidden || _isUrgent));
        UiKit.SetActive(_body, !_panel.State.IsMinimised);
        KeepWidth();
        _minimiseButton.Text = _panel.State.IsMinimised ? "+" : "–";
        _pinButton.ThemeTypeVariation = _panel.State.IsPinned ? UiStyles.PanelHeaderButtonOn : UiStyles.PanelHeaderButton;
        Place();
    }

    /// <summary>While it is open it stays as wide as it ever was, so that its buttons don't move with the texts in it.</summary>
    private void KeepWidth()
    {
        float width = IsOpen && !_panel!.Definition.IsScreen ? GetCombinedMinimumSize().X : _authoredWidth;
        if (CustomMinimumSize.X != width)
        {
            CustomMinimumSize = new Vector2(width, CustomMinimumSize.Y);
        }
    }

    private Vector2 Measure()
    {
        UiKit.SetActive(_body, !_panel!.State.IsMinimised);
        return GetCombinedMinimumSize();
    }

    /// <summary>Hangs the panel from the edge it is measured from, so that it grows away from there.</summary>
    private void Place()
    {
        if (_panel?.IsShown != true)
        {
            return;
        }

        Rect2 place = _desk!.RectOf(_panel);
        if (_panel.Definition.IsScreen)
        {
            (Position, Size) = (place.Position, place.Size);
            return;
        }

        bool isRight = _panel.IsAtRight;
        GrowHorizontal = isRight ? GrowDirection.Begin : GrowDirection.End;
        var corner = new Vector2(isRight ? place.End.X : place.Position.X, place.Position.Y);
        if (new Vector2(OffsetLeft, OffsetTop) != corner || OffsetRight != corner.X || OffsetBottom != corner.Y)
        {
            (OffsetLeft, OffsetTop, OffsetRight, OffsetBottom) = (corner.X, corner.Y, corner.X, corner.Y);
        }
    }

    private void Do(System.Action<PanelDesk, DeskPanel> change)
    {
        if (_panel != null)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            change(_desk!, _panel);
        }
    }

    private void OnHeaderInput(InputEvent @event)
    {
        if (_panel is null or { Definition.IsScreen: true })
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
                LetGo();
                break;
            case InputEventMouseMotion motion when _grabbedAt is Vector2 grabbedAt:
                _isDragged = true;
                _desk!.Drag(_panel, motion.GlobalPosition - grabbedAt);
                break;
        }
    }

    private void LetGo()
    {
        _grabbedAt = null;
        if (_isDragged)
        {
            _isDragged = false;
            _desk!.Drop(_panel!);
        }
    }
}
